namespace SmartExpertDelivery;

internal static class Trace
{
    // Own file because dalamud.log stops at its size cap until the next game start.
    public static readonly string Path = System.IO.Path.Combine(Services.PluginInterface.ConfigDirectory.FullName, "trace.log");

    private const long MaxBytes = 5 * 1024 * 1024;

    // Only a dev build traces; an installed copy writes nothing.
    public static bool Enabled { get; private set; }

    public static void Start()
    {
        Enabled = Services.PluginInterface.IsDev;
        var rotated = System.IO.Path.ChangeExtension(Path, ".old.log");
        try
        {
            if (!Enabled)
            {
                // Versions up to 1.4.0 traced for everyone, so an installed copy clears what they left behind.
                File.Delete(Path);
                File.Delete(rotated);
            }
            else if (File.Exists(Path) && new FileInfo(Path).Length > MaxBytes)
            {
                File.Move(Path, rotated, overwrite: true);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Services.Log.Warning(e, "Could not tidy the Smart Expert Delivery trace");
        }
    }

    public static void Event(string what)
    {
        if (!Enabled)
            return;

        try
        {
            File.AppendAllText(Path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {what}{Environment.NewLine}");
        }
        catch (IOException e)
        {
            Services.Log.Warning(e, "Could not write the Smart Expert Delivery trace");
        }
    }
}
