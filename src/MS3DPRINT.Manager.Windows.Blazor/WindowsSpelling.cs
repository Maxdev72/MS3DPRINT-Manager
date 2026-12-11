using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace MS3DPRINT.Manager.Windows.Blazor;

/// <summary>
/// The Windows spell checker (the one WebView2 underlines with): suggestions for a word and the user's dictionary.
/// WebView2 leaves the labels of its spelling items empty in a menu drawn by the application, so they are asked here.
/// </summary>
internal static class WindowsSpelling
{
    private static readonly Lazy<ISpellChecker?> French = new(() =>
    {
        try
        {
            var factory = (ISpellCheckerFactory)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("7AB36653-1796-484B-BDFA-E74F1DB7C1DC"))!)!;
            factory.IsSupported("fr-FR", out var supported);
            if (supported == 0) return null;
            factory.CreateSpellChecker("fr-FR", out var checker);
            return checker;
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or ArgumentException) { return null; }
    });

    /// <summary>At most <paramref name="max"/> corrections for one word; none for a word known or several words.</summary>
    public static IReadOnlyList<string> Suggest(string word, int max = 6)
    {
        word = word.Trim();
        if (word.Length == 0 || word.Any(char.IsWhiteSpace) || French.Value is not { } checker) return [];
        try
        {
            checker.Suggest(word, out var found);
            var list = new List<string>();
            var one = new string[1];
            while (list.Count < max && found.Next(1, one, IntPtr.Zero) == 0) list.Add(one[0]);
            // A word spelled right comes back alone, as it is.
            return list is [var same] && same == word ? [] : list;
        }
        catch (COMException) { return []; }
    }

    /// <summary>The word kept in the user's Windows dictionary: no longer underlined, here or in other programs.</summary>
    public static void Add(string word)
    {
        try { French.Value?.Add(word.Trim()); }
        catch (COMException) { }
    }

    [ComImport, Guid("8E018A9D-2415-4677-BF08-794EA61F94BB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISpellCheckerFactory
    {
        void GetSupportedLanguages(out IEnumString languages);
        void IsSupported([MarshalAs(UnmanagedType.LPWStr)] string language, out int supported);
        void CreateSpellChecker([MarshalAs(UnmanagedType.LPWStr)] string language, out ISpellChecker checker);
    }

    // Only the first methods are declared: their order is the one of spellcheck.h.
    [ComImport, Guid("B6FD0B71-E2BC-4653-8D05-F197E412770B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISpellChecker
    {
        void GetLanguageTag([MarshalAs(UnmanagedType.LPWStr)] out string tag);
        void Check([MarshalAs(UnmanagedType.LPWStr)] string text, [MarshalAs(UnmanagedType.IUnknown)] out object errors);
        void Suggest([MarshalAs(UnmanagedType.LPWStr)] string word, out IEnumString suggestions);
        void Add([MarshalAs(UnmanagedType.LPWStr)] string word);
    }
}
