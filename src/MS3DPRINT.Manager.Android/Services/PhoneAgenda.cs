using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Database;
using Android.Provider;
using MS3DPRINT.Manager.Core.Mobile;

namespace MS3DPRINT.Manager.Companion.Services;

/// <summary>
/// The phone's agenda through Android's calendar provider: the Google Agenda of the account set up on the phone (Android
/// synchronises it both ways) and any local agenda. Recurring events are only read; one occurrence is changed in the Agenda app.
/// </summary>
public sealed class PhoneAgenda : IPhoneAgenda
{
    private const int RequestCode = 4201;
    private const int ContributorAccess = 500; // CalendarContract.Calendars.CAL_ACCESS_CONTRIBUTOR
    private static TaskCompletionSource<bool>? _asking;

    private static Context Context => Application.Context;
    private static ContentResolver Resolver => Context.ContentResolver ?? throw new IOException("L’agenda du téléphone est indisponible.");

    public bool Allowed =>
        Context.CheckSelfPermission(Manifest.Permission.ReadCalendar) == Permission.Granted
        && Context.CheckSelfPermission(Manifest.Permission.WriteCalendar) == Permission.Granted;

    public Task<bool> AskAsync()
    {
        if (Allowed) return Task.FromResult(true);
        if (MainActivity.Instance is not { } activity) return Task.FromResult(false);
        _asking?.TrySetResult(false);
        _asking = new TaskCompletionSource<bool>();
        activity.RequestPermissions([Manifest.Permission.ReadCalendar, Manifest.Permission.WriteCalendar], RequestCode);
        return _asking.Task;
    }

    /// <summary>Called by the activity with Android's answer.</summary>
    public static void OnPermission(int requestCode)
    {
        if (requestCode != RequestCode) return;
        var asking = _asking;
        _asking = null;
        asking?.TrySetResult(new PhoneAgenda().Allowed);
    }

    public IReadOnlyList<AgendaCalendar> Calendars() => Guard(() =>
    {
        var result = new List<AgendaCalendar>();
        using var cursor = Resolver.Query(CalendarContract.Calendars.ContentUri!,
            ["_id", "calendar_displayName", "account_name", "calendar_color", "calendar_access_level"], "visible = 1", null, "calendar_displayName");
        while (cursor?.MoveToNext() == true)
            result.Add(new(cursor.GetLong(0), cursor.GetString(1) ?? "Agenda", cursor.GetString(2) ?? "", cursor.GetInt(3), cursor.GetInt(4) >= ContributorAccess));
        return (IReadOnlyList<AgendaCalendar>)result;
    });

    public IReadOnlyList<AgendaEvent> Events(DateTime from, DateTime to) => Guard(() =>
    {
        var builder = CalendarContract.Instances.ContentUri!.BuildUpon()!;
        ContentUris.AppendId(builder, Millis(from.AddDays(-1), false));
        ContentUris.AppendId(builder, Millis(to.AddDays(1), false));
        var result = new List<AgendaEvent>();
        using var cursor = Resolver.Query(builder.Build()!,
            ["event_id", "begin", "end", "title", "allDay", "eventLocation", "description", "calendar_id", "displayColor", "rrule", "rdate", "original_id"],
            "visible = 1", null, "begin");
        while (cursor?.MoveToNext() == true)
        {
            var allDay = cursor.GetInt(4) != 0;
            var start = Time(cursor.GetLong(1), allDay);
            var end = Time(cursor.GetLong(2), allDay);
            if (end < from || start > to.AddDays(1)) continue;
            var recurring = !cursor.IsNull(9) || !cursor.IsNull(10) || !cursor.IsNull(11);
            result.Add(new(cursor.GetLong(0), cursor.GetLong(7), cursor.GetString(3) is { Length: > 0 } title ? title : "(Sans titre)",
                start, end <= start ? start.AddMinutes(allDay ? 1440 : 30) : end, allDay, Text(cursor, 5), Text(cursor, 6), recurring, cursor.GetInt(8)));
        }
        return (IReadOnlyList<AgendaEvent>)result;
    });

    public long Add(AgendaEvent value)
    {
        AgendaEvent.Validate(value);
        return Guard(() =>
        {
            var values = Values(value);
            values.Put("calendar_id", value.CalendarId);
            var uri = Resolver.Insert(CalendarContract.Events.ContentUri!, values) ?? throw new IOException("L’agenda a refusé l’événement.");
            return ContentUris.ParseId(uri);
        });
    }

    public void Update(AgendaEvent value)
    {
        AgendaEvent.Validate(value);
        if (value.Recurring) throw new InvalidOperationException("Un événement répété se modifie dans l’application Agenda.");
        Guard(() =>
        {
            var values = Values(value);
            values.Put("calendar_id", value.CalendarId);
            if (Resolver.Update(ContentUris.WithAppendedId(CalendarContract.Events.ContentUri!, value.Id), values, null, null) != 1)
                throw new IOException("Cet événement n’existe plus dans l’agenda.");
            return 0;
        });
    }

    public void Delete(long eventId) => Guard(() =>
    {
        if (Resolver.Delete(ContentUris.WithAppendedId(CalendarContract.Events.ContentUri!, eventId), null, null) != 1)
            throw new IOException("Cet événement n’existe plus dans l’agenda.");
        return 0;
    });

    public void Open(long eventId) => Guard(() =>
    {
        var intent = new Intent(Intent.ActionView, ContentUris.WithAppendedId(CalendarContract.Events.ContentUri!, eventId));
        intent.AddFlags(ActivityFlags.NewTask);
        Context.StartActivity(intent);
        return 0;
    });

    private static ContentValues Values(AgendaEvent value)
    {
        var values = new ContentValues();
        values.Put("title", value.Title.Trim());
        values.Put("description", value.Notes ?? "");
        values.Put("eventLocation", value.Location ?? "");
        values.Put("allDay", value.AllDay ? 1 : 0);
        values.Put("dtstart", Millis(value.Start, value.AllDay));
        values.Put("dtend", Millis(value.End, value.AllDay));
        // Android stores an all-day event in UTC; a timed one in the phone's zone (an Olson name such as Europe/Paris).
        values.Put("eventTimezone", value.AllDay ? "UTC" : Java.Util.TimeZone.Default!.ID);
        return values;
    }

    private static long Millis(DateTime time, bool allDay) => allDay
        ? new DateTimeOffset(DateTime.SpecifyKind(time.Date, DateTimeKind.Utc)).ToUnixTimeMilliseconds()
        : new DateTimeOffset(DateTime.SpecifyKind(time, DateTimeKind.Local)).ToUnixTimeMilliseconds();

    private static DateTime Time(long millis, bool allDay) => allDay
        ? DateTime.SpecifyKind(DateTimeOffset.FromUnixTimeMilliseconds(millis).UtcDateTime, DateTimeKind.Unspecified)
        : DateTime.SpecifyKind(DateTimeOffset.FromUnixTimeMilliseconds(millis).LocalDateTime, DateTimeKind.Unspecified);

    private static string? Text(ICursor cursor, int column) => cursor.IsNull(column) || cursor.GetString(column) is not { Length: > 0 } text ? null : text;

    /// <summary>Android's errors are technical and in English: the detail goes to the log, the user gets a French sentence.</summary>
    private static T Guard<T>(Func<T> action)
    {
        try { return action(); }
        catch (Java.Lang.Exception exception)
        {
            Android.Util.Log.Warn("MS3DPRINT", "Agenda : " + exception);
            throw new IOException(exception is Java.Lang.SecurityException
                ? "L’accès à l’agenda n’est pas autorisé. Autorisez-le dans les réglages Android du Compagnon."
                : "L’agenda du téléphone n’a pas pu être lu ou modifié. Réessayez.", exception);
        }
    }
}
