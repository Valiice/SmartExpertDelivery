using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using SmartExpertDelivery.Core;
using SmartExpertDelivery.Delivery;
using SmartExpertDelivery.Windows;

namespace SmartExpertDelivery;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/sed";

    private readonly WindowSystem windowSystem = new("SmartExpertDelivery");
    private readonly MainWindow mainWindow;
    private readonly ChangelogWindow changelogWindow;
    private readonly DeliveryRunner runner;
    private bool wasLive;
    private bool openedByList;
    private DevBridge? devBridge;

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        pluginInterface.Create<Services>();
        var config = Configuration.Load(pluginInterface);
        Trace.Start();
        this.runner = new DeliveryRunner(config, new GearCatalog());

        var current = typeof(Plugin).Assembly.GetName().Version ?? new Version();
        var all = LoadChangelog();
        // Dev builds keep the csproj version, so notes for the next release would otherwise be hidden.
        var releases = pluginInterface.IsDev ? all : Changelog.Shipped(all, current);
        var seenUpTo = releases.Select(r => r.Version).Append(current).Max()!;
        this.changelogWindow = new ChangelogWindow(releases, config, () => MarkSeen(config, seenUpTo));
        this.mainWindow = new MainWindow(config, this.runner);
        this.windowSystem.AddWindow(this.mainWindow);
        this.windowSystem.AddWindow(this.mainWindow.Settings);
        this.windowSystem.AddWindow(new DeliveryOverlay(config, this.runner));
        this.windowSystem.AddWindow(this.changelogWindow);

        var unseen = Changelog.Unseen(releases, config.LastSeenVersion, freshInstall: pluginInterface.Reason == PluginLoadReason.Installer);
        Trace.Event($"changelog: last seen {config.LastSeenVersion ?? "none"}, running {current}, {releases.Count} releases, {unseen.Count} unseen, load reason {pluginInterface.Reason}");
        if (unseen.Count > 0)
            this.changelogWindow.Show(unseen);
        else
            MarkSeen(config, seenUpTo);

        try
        {
            pluginInterface.UiBuilder.Draw += this.windowSystem.Draw;
            pluginInterface.UiBuilder.OpenMainUi += this.OpenMain;
            pluginInterface.UiBuilder.OpenConfigUi += this.OpenSettings;
            Services.Framework.Update += this.OnUpdate;
            Services.CommandManager.AddHandler(CommandName, new CommandInfo((_, _) => this.mainWindow.Toggle())
            {
                HelpMessage = "Open the Smart Expert Delivery settings.",
            });
            this.devBridge = new DevBridge(
                "SmartExpertDelivery",
                () => new
                {
                    windowOpen = this.mainWindow.IsOpen,
                    settingsOpen = this.mainWindow.Settings.IsOpen,
                    changelogOpen = this.changelogWindow.IsOpen,
                    lastSeen = config.LastSeenVersion,
                    discordDismissed = config.DiscordNoticeDismissed,
                    showHeaderLinks = config.ShowHeaderLinks,
                    this.runner.Live,
                    this.runner.Running,
                    this.runner.Status,
                    this.runner.SealTotal,
                    this.runner.FitUnderCap,
                    deliverable = this.runner.Deliverable.Select(i => new { i.Entry.Index, i.Name, i.Entry.Seals }),
                    kept = this.runner.Kept.Select(i => new { i.Entry.Index, i.Name, reason = i.Reason.ToString() }),
                    config.Keep,
                    alwaysKeep = config.AlwaysKeep.Count,
                },
                new Dictionary<string, Action>
                {
                    ["open"] = this.OpenMain,
                    ["close"] = () => this.mainWindow.IsOpen = false,
                    ["settings"] = this.OpenSettings,
                    ["stop"] = () => this.runner.Stop("Stopped."),
                    ["changelog"] = () => this.changelogWindow.Show([]),
                    ["close-changelog"] = () => this.changelogWindow.IsOpen = false,
                    ["discord-reset"] = () => config.DiscordNoticeDismissed = false,
                });
        }
        catch
        {
            this.Teardown();
            throw;
        }
    }

    public void Dispose() => this.Teardown();

    private void Teardown()
    {
        this.devBridge?.Dispose();
        Services.CommandManager.RemoveHandler(CommandName);
        Services.Framework.Update -= this.OnUpdate;
        Services.PluginInterface.UiBuilder.OpenConfigUi -= this.OpenSettings;
        Services.PluginInterface.UiBuilder.OpenMainUi -= this.OpenMain;
        Services.PluginInterface.UiBuilder.Draw -= this.windowSystem.Draw;
        this.windowSystem.RemoveAllWindows();
    }

    private static IReadOnlyList<Release> LoadChangelog()
    {
        using var stream = typeof(Plugin).Assembly.GetManifestResourceStream("CHANGELOG.md");
        if (stream is null)
            return [];

        using var reader = new StreamReader(stream);
        return Changelog.Parse(reader.ReadToEnd());
    }

    private static void MarkSeen(Configuration config, Version seen)
    {
        var version = seen.ToString();
        if (config.LastSeenVersion == version)
            return;

        config.LastSeenVersion = version;
        config.Save();
        Trace.Event($"changelog seen up to {version}");
    }

    private void OpenMain() => this.mainWindow.IsOpen = true;

    private void OpenSettings() => this.mainWindow.IsOpen = this.mainWindow.Settings.IsOpen = true;

    private void OnUpdate(IFramework framework)
    {
        this.runner.PreviewInventory = this.mainWindow.IsOpen;
        this.runner.Update();

        // The window comes and goes with the Expert Delivery list, unless the player opened it themselves.
        if (this.runner.Live != this.wasLive)
        {
            if (this.runner.Live && !this.mainWindow.IsOpen)
                this.mainWindow.IsOpen = this.openedByList = true;
            else if (!this.runner.Live && this.openedByList)
                this.mainWindow.IsOpen = this.openedByList = false;
            this.wasLive = this.runner.Live;
        }
    }
}
