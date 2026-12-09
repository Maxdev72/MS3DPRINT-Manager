using Android.App;
using Android.Content;

namespace MS3DPRINT.Manager.Companion.Services;

/// <summary>Android's calendar and clock dialogs in French and in the app's light or dark look.</summary>
public static class NativeDialogs
{
    public static void Install()
    {
        // The dialog's header formats the date with Java's default locale: the app speaks French throughout.
        Java.Util.Locale.Default = Java.Util.Locale.France!;
        Ui.NativePickers.Date = PickDate;
        Ui.NativePickers.Time = PickTime;
    }

    private static Context? Themed()
    {
        if (MainActivity.Instance is not { } activity) return null;
        // Wraps the activity itself (a dialog needs its window), with French and the app's light or dark look on top.
        var configuration = new Android.Content.Res.Configuration();
        configuration.SetLocale(Java.Util.Locale.France);
        var theme = Ui.Pal.Dark ? Android.Resource.Style.ThemeDeviceDefaultDialog : Android.Resource.Style.ThemeDeviceDefaultLightDialog;
        var wrapper = new Android.Views.ContextThemeWrapper(activity, theme);
        wrapper.ApplyOverrideConfiguration(configuration);
        return wrapper;
    }

    private static Task<DateTime?> PickDate(DateTime initial)
    {
        var done = new TaskCompletionSource<DateTime?>();
        if (Themed() is not { } context) { done.SetResult(null); return done.Task; }
        var dialog = new DatePickerDialog(context, (_, e) => done.TrySetResult(new DateTime(e.Year, e.Month + 1, e.DayOfMonth)), initial.Year, initial.Month - 1, initial.Day);
        dialog.DatePicker.FirstDayOfWeek = Java.Util.Calendar.Monday;
        dialog.DismissEvent += (_, _) => done.TrySetResult(null);
        dialog.Show();
        return done.Task;
    }

    private static Task<TimeSpan?> PickTime(TimeSpan initial)
    {
        var done = new TaskCompletionSource<TimeSpan?>();
        if (Themed() is not { } context) { done.SetResult(null); return done.Task; }
        var dialog = new TimePickerDialog(context, (_, e) => done.TrySetResult(new TimeSpan(e.HourOfDay, e.Minute, 0)), initial.Hours, initial.Minutes, true);
        dialog.DismissEvent += (_, _) => done.TrySetResult(null);
        dialog.Show();
        return done.Task;
    }
}
