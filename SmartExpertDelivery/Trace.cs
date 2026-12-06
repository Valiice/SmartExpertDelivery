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
        if (!Enabled)
            return;

        try
        {
            if (File.Exists(Path) && new FileInfo(Path).Length > MaxBytes)
                File.Move(Path, System.IO.Path.ChangeExtension(Path, ".old.log"), overwrite: true);
        }
        catch (IOException e)
        {
            Services.Log.Warning(e, "Could not rotate the Smart Expert Delivery trace");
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
