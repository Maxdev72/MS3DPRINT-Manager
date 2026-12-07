namespace MS3DPRINT.Manager.Companion.Services;

/// <summary>Keeps the last failure in the app's private storage so Réglages can show it after a restart, even after a crash.</summary>
public static class LastError
{
    private static string File => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "derniere-erreur.txt");

    public static void Record(Exception exception)
    {
        // Messages and stack traces never carry the password: the sign-in sends it only in a header.
        var text = DateTime.Now.ToString("dd/MM/yyyy HH:mm") + " · " + exception.GetType().FullName + " : " + exception.Message
            + (exception.InnerException is { } inner ? "\n← " + inner.GetType().FullName + " : " + inner.Message : "")
            + "\n" + exception.StackTrace;
        try { System.IO.File.WriteAllText(File, text.Length > 4000 ? text[..4000] : text); }
        catch (Exception) { } // a failing log must never hide the original error
    }

    public static string? Read()
    {
        try { return System.IO.File.Exists(File) ? System.IO.File.ReadAllText(File) : null; }
        catch (IOException) { return null; }
    }
}
