using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using LibVLCSharp.Shared;
using MS3DPRINT.Manager.Core.Printers;
using SkiaSharp;

namespace MS3DPRINT.Manager.Desktop.Printers;

/// <summary>
/// Live camera of one printer as JPEG images, for the web interface: A1/P1 already send JPEG; X1/H2/X2 stream RTSP that
/// LibVLC decodes into memory and that is encoded only when a page asks for an image. The page pulls <see cref="Url"/>
/// (see <see cref="WebResources"/>) with ?viewer=…, answered by <see cref="NextAsync"/>; with &amp;still=1 (the home page's
/// stills) it takes the last image without keeping the video awake.
/// </summary>
public sealed class CameraFeed : IDisposable
{
    private static LibVLC? _vlc;
    private static string? _vlcUnavailable;

    private readonly PrinterConnection _connection;
    private readonly CancellationTokenSource _cancel = new();
    private readonly object _gate = new(), _encode = new();
    private byte[]? _jpeg;
    // RTSP only: the last image taken from the player (stable until the next one is taken, both under _encode) and its
    // JPEG for a card or a home tile: these show it a few hundred pixels wide, and a smaller JPEG costs far less to
    // encode here and to decode in the page.
    private (byte[] Pixels, int Width, int Height)? _raw;
    private byte[]? _small;
    private const int SmallWidth = 640;
    private long _jpegAt;
    private long _frames, _served;
    // Each image element waits for an image it has not shown yet; its id comes from camera.js. Forgotten a minute after
    // its last request: a page opened again gets a new id, and the list would otherwise only grow.
    private readonly ConcurrentDictionary<string, (long Frames, long At)> _viewers = new();
    private static readonly TimeSpan ForgetViewer = TimeSpan.FromMinutes(1);
    // A still older than this wakes the video once: the home page shows an image a minute old at most.
    private static readonly TimeSpan StillAge = TimeSpan.FromMinutes(1);
    private TaskCompletionSource _arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
    // RTSP only: raw BGRA image waiting to be encoded.
    private VlcPlayer? _player;
    private BambuLink.RtspRelay? _relay;
    // Nobody asked for an image for a while (window minimised, page hidden): the video stops decoding until the next request.
    private static readonly TimeSpan IdleVideo = TimeSpan.FromSeconds(10);
    private long _lastRequest = Environment.TickCount64;
    private bool _videoIdle;
    private Timer? _idleCheck;

    public string Url { get; }
    /// <summary>Why no image is shown (connecting, unreachable…), or null while images arrive.</summary>
    public string? Note { get; private set; } = "Connexion à la caméra…";
    /// <summary>Images received from the printer, and images handed to the page: their rate is the displayed frame rate.</summary>
    public long Frames => Interlocked.Read(ref _frames);
    public long Served => Interlocked.Read(ref _served);

    public CameraFeed(string model, PrinterConnection connection)
    {
        _connection = connection;
        Url = WebResources.Add(async query =>
        {
            var parameters = System.Web.HttpUtility.ParseQueryString(query);
            var small = int.TryParse(parameters["w"], out var shown) && shown <= SmallWidth;
            return await NextAsync(parameters["viewer"] ?? "", parameters["still"] == "1", small) is { } jpeg ? new WebResource(jpeg, "image/jpeg") : null;
        });
        if (BambuLink.HasJpegCamera(model))
            _ = Task.Run(() => BambuLink.WatchJpegCameraAsync(connection, jpeg =>
            {
                lock (_gate) { _jpeg = jpeg; _jpegAt = Environment.TickCount64; }
                Arrived();
                Note = null;
            }, message => Note = message, _cancel.Token));
        else
        {
            StartVideo();
            _idleCheck = new Timer(_ => PauseWhenUnwatched(), null, IdleVideo, IdleVideo);
        }
    }

    private void PauseWhenUnwatched()
    {
        lock (_gate)
        {
            if (_videoIdle || _player is null || Environment.TickCount64 - Interlocked.Read(ref _lastRequest) < IdleVideo.TotalMilliseconds) return;
            _videoIdle = true;
        }
        StopVideo();
        Note = "Caméra en pause : elle reprend dès que la page est affichée.";
    }

    private void Arrived()
    {
        Interlocked.Increment(ref _frames);
        Interlocked.Exchange(ref _arrived, new(TaskCreationOptions.RunContinuationsAsynchronously)).TrySetResult();
    }

    /// <summary>
    /// The first image this viewer has not shown yet, waiting up to 3 s for it; then the newest one anyway, or null when
    /// the camera has sent none.
    /// </summary>
    public async Task<byte[]?> NextAsync(string viewer, bool still = false, bool small = false)
    {
        var now = Environment.TickCount64;
        // A still: the newest image as it is (encoded if the video, kept awake by another page, brought a new one),
        // without keeping the video awake. Only a missing or old image wakes it, as an ordinary request does.
        if (still && await Task.Run(() => Latest(small)) is { } last && now - Interlocked.Read(ref _jpegAt) < StillAge.TotalMilliseconds) return last;
        Interlocked.Exchange(ref _lastRequest, now);
        bool resume;
        lock (_gate) { resume = _videoIdle; _videoIdle = false; }
        if (resume) { Note = "Connexion à la caméra…"; StartVideo(); }
        var seen = _viewers.GetValueOrDefault(viewer).Frames;
        var wait = Task.Delay(TimeSpan.FromSeconds(3), _cancel.Token);
        while (Frames <= seen && !wait.IsCompleted)
        {
            var arrived = Volatile.Read(ref _arrived).Task;
            if (Frames > seen) break;
            await Task.WhenAny(arrived, wait);
        }
        _viewers[viewer] = (Frames, now);
        foreach (var (id, entry) in _viewers)
            if (now - entry.At > ForgetViewer.TotalMilliseconds) _viewers.TryRemove(id, out _);
        return await Task.Run(() => Latest(small));
    }

    /// <summary>
    /// The newest image, or null before the first one: full size, or <see cref="SmallWidth"/> wide when <paramref name="small"/>.
    /// An RTSP image is encoded at the size asked for, once per image and size.
    /// </summary>
    private byte[]? Latest(bool small)
    {
        // One encode at a time: the image taken from the player stays untouched until the next one is taken.
        lock (_encode)
        {
            if (_player?.TakeFrame() is { } raw)
            {
                _raw = raw;
                lock (_gate) { _jpeg = null; _small = null; _jpegAt = Environment.TickCount64; }
            }
            if (_raw is { } frame && (small ? Volatile.Read(ref _small) : Volatile.Read(ref _jpeg)) is null)
            {
                var jpeg = Encode(frame.Pixels, frame.Width, frame.Height, small ? SmallWidth : frame.Width);
                lock (_gate) { if (small) _small = jpeg; else _jpeg = jpeg; }
            }
        }
        byte[]? latest;
        lock (_gate) latest = small ? _small ?? _jpeg : _jpeg ?? _small;
        if (latest is not null) Interlocked.Increment(ref _served);
        return latest;
    }

    private static byte[] Encode(byte[] bgra, int width, int height, int target)
    {
        var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque);
        var handle = GCHandle.Alloc(bgra, GCHandleType.Pinned);
        try
        {
            using var pixels = new SKPixmap(info, handle.AddrOfPinnedObject(), width * 4);
            if (target >= width) return Jpeg(pixels);
            using var scaled = new SKBitmap(info.WithSize(target, Math.Max(1, height * target / width)));
            using var into = scaled.PeekPixels();
            pixels.ScalePixels(into, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None));
            return Jpeg(into);
        }
        finally { handle.Free(); }
    }

    private static byte[] Jpeg(SKPixmap pixels)
    {
        using var data = pixels.Encode(SKEncodedImageFormat.Jpeg, 80) ?? throw new InvalidOperationException("Image caméra non encodable.");
        return data.ToArray();
    }

    private void StartVideo()
    {
        if (_cancel.IsCancellationRequested) return;
        StopVideo();
        if (Vlc() is not { } vlc) { Note = _vlcUnavailable; return; }
        try
        {
            _relay = new BambuLink.RtspRelay(_connection);
            _player = new VlcPlayer(vlc, _relay.Url, Arrived, () =>
            {
                Note = "Caméra injoignable, nouvelle tentative…" + Environment.NewLine + "Vérifiez que « LAN Mode Liveview » est activé sur l’imprimante.";
                StopVideo();
                _ = Task.Delay(TimeSpan.FromSeconds(10), _cancel.Token).ContinueWith(_ => StartVideo(), TaskContinuationOptions.OnlyOnRanToCompletion);
            });
            _player.FirstFrame += () => Note = null;
        }
        catch (Exception exception) when (exception is VLCException or UriFormatException or System.Net.Sockets.SocketException)
        { Note = "Caméra indisponible : " + exception.Message; }
    }

    private void StopVideo()
    {
        lock (_encode) _raw = null;
        _player?.Dispose(); _player = null;
        _relay?.Dispose(); _relay = null;
    }

    private static LibVLC? Vlc()
    {
        if (_vlc is not null || _vlcUnavailable is not null) return _vlc;
        try { LibVLCSharp.Shared.Core.Initialize(); _vlc = new LibVLC("--no-audio", "--no-osd", "--quiet"); }
        catch (Exception exception) when (exception is VLCException or DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        { _vlcUnavailable = "Lecteur vidéo indisponible : " + exception.Message; }
        return _vlc;
    }

    public void Dispose()
    {
        WebResources.Remove(Url);
        _cancel.Cancel();
        _idleCheck?.Dispose();
        _arrived.TrySetResult();
        StopVideo();
    }

    /// <summary>
    /// LibVLC decoding into memory, without any interface toolkit.
    /// shortcut: same logic as Desktop's VlcCamera (Avalonia); that copy goes when the Avalonia app is removed.
    /// </summary>
    private sealed class VlcPlayer : IDisposable
    {
        private const long StallMs = 15_000;
        private readonly MediaPlayer _player;
        private readonly object _gate = new();
        // VLC keeps raw pointers to these callbacks: the fields keep them alive.
        private readonly MediaPlayer.LibVLCVideoFormatCb _format;
        private readonly MediaPlayer.LibVLCVideoCleanupCb _cleanup;
        private readonly MediaPlayer.LibVLCVideoLockCb _lock;
        private readonly MediaPlayer.LibVLCVideoDisplayCb _display;
        private readonly Action _frame;
        private readonly EventHandler<EventArgs> _ended;
        private readonly Timer _watchdog;
        private IntPtr _buffer;
        private int _width, _height, _length;
        // Display writes the back image, TakeFrame swaps it to the front for encoding: no allocation per frame.
        private byte[] _back = [], _front = [];
        private bool _dirty;
        private long _lastFrame;
        private bool _seen, _disposed;

        public event Action? FirstFrame;

        public VlcPlayer(LibVLC vlc, string url, Action frame, Action stopped)
        {
            _frame = frame;
            _format = Format; _cleanup = Cleanup; _lock = Lock; _display = Display;
            _player = new MediaPlayer(vlc);
            _player.SetVideoFormatCallbacks(_format, _cleanup);
            _player.SetVideoCallbacks(_lock, null, _display);
            var once = 0;
            void Stop() { if (!_disposed && Interlocked.Exchange(ref once, 1) == 0) stopped(); }
            _ended = (_, _) => Task.Run(Stop);
            _player.EncounteredError += _ended;
            _player.EndReached += _ended;
            // A stalled stream keeps its connection open and raises no error: restart it after 15 s without images.
            _lastFrame = Environment.TickCount64;
            _watchdog = new Timer(_ => { if (Environment.TickCount64 - Interlocked.Read(ref _lastFrame) >= StallMs) Stop(); }, null, 5000, 5000);
            using var media = new Media(vlc, new Uri(url), ":network-caching=800", ":rtsp-tcp");
            _player.Play(media);
        }

        /// <summary>The image decoded since the last call, or null when none is new.</summary>
        public (byte[] Pixels, int Width, int Height)? TakeFrame()
        {
            lock (_gate)
            {
                if (!_dirty) return null;
                (_front, _back) = (_back, _front);
                _dirty = false;
                return (_front, _width, _height);
            }
        }

        private const uint MaxWidth = 1280;

        private uint Format(ref IntPtr opaque, IntPtr chroma, ref uint width, ref uint height, ref uint pitches, ref uint lines)
        {
            Marshal.Copy("RV32"u8.ToArray(), 0, chroma, 4);
            // VLC scales the picture down itself: every image is then encoded in JPEG for the page, and a card shows
            // it about 420 px wide; 1280 px stays sharp in full screen and costs a quarter of a 1080p image or less.
            if (width > MaxWidth)
            {
                height = (uint)(height * MaxWidth / width) & ~1u;
                width = MaxWidth;
            }
            lock (_gate)
            {
                if (_buffer != IntPtr.Zero) Marshal.FreeHGlobal(_buffer);
                _width = (int)width; _height = (int)height; _length = _width * _height * 4;
                _buffer = Marshal.AllocHGlobal(_length);
                _dirty = false;
            }
            pitches = width * 4;
            lines = height;
            return 1;
        }

        private void Cleanup(ref IntPtr opaque)
        {
            lock (_gate) { if (_buffer != IntPtr.Zero) Marshal.FreeHGlobal(_buffer); _buffer = IntPtr.Zero; }
        }

        private IntPtr Lock(IntPtr opaque, IntPtr planes)
        {
            Marshal.WriteIntPtr(planes, _buffer);
            return IntPtr.Zero;
        }

        private void Display(IntPtr opaque, IntPtr picture)
        {
            Interlocked.Exchange(ref _lastFrame, Environment.TickCount64);
            lock (_gate)
            {
                if (_buffer == IntPtr.Zero || _disposed) return;
                if (_back.Length != _length) _back = new byte[_length];
                Marshal.Copy(_buffer, _back, 0, _length);
                _dirty = true;
            }
            _frame();
            if (!_seen) { _seen = true; FirstFrame?.Invoke(); }
        }

        public void Dispose()
        {
            _disposed = true;
            _watchdog.Dispose();
            // LibVLC holds its event handlers by a strong handle until they are removed: left in place, every stopped
            // player stayed in memory with its two images (≈ 535 Mo after a few visits, measured 18 December 2026).
            _player.EncounteredError -= _ended;
            _player.EndReached -= _ended;
            lock (_gate) { _back = []; _front = []; _dirty = false; }
            var player = _player;
            // Stop waits for VLC's threads: never on the interface thread.
            _ = Task.Run(() => { player.Stop(); player.Dispose(); });
        }
    }
}
