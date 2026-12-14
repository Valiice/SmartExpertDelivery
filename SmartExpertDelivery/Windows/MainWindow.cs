using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using SmartExpertDelivery.Core;
using SmartExpertDelivery.Delivery;

namespace SmartExpertDelivery.Windows;

internal sealed class MainWindow : Window
{
    public const float DockGap = 8;

    private const string SupportLink = "https://ko-fi.com/valiice";
    private const float MinWidth = 420;
    private const float CompactWidth = 360;
    private const float IconSize = 32;
    private const float MaxListHeight = 640;

    private static readonly Vector4 Purple = new(0.74f, 0.58f, 0.98f, 1f);
    private static readonly Vector4 Pink = new(0.96f, 0.55f, 0.76f, 1f);
    private static readonly Vector4 Yellow = new(0.95f, 0.88f, 0.45f, 1f);
    private static readonly Vector4 Coral = new(0.98f, 0.50f, 0.40f, 1f);
    private static readonly Vector4 Lime = new(0.72f, 0.86f, 0.36f, 1f);
    private static readonly Vector4 Support = new(1.0f, 0.35f, 0.35f, 0.9f);
    private static readonly Vector4 SupportActive = new(1.0f, 0.25f, 0.25f, 1.0f);
    private static readonly Vector4 SupportHovered = new(1.0f, 0.35f, 0.35f, 0.75f);

    private readonly Configuration config;
    private readonly DeliveryRunner runner;
    private float listHeight = float.MaxValue;
    private float supportWidth;
    private float discordWidth;
    private float headerWidth;
    private float widestRow;
    private bool showKept;
    private KeepReason only;
    private string onlyText = string.Empty;
    private CarriedItem? hovered;

    public MainWindow(Configuration config, DeliveryRunner runner)
        : base("Smart Expert Delivery###SmartExpertDeliveryMain", ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar)
    {
        this.config = config;
        this.runner = runner;
        this.Settings = new SettingsWindow(config, runner, this);
    }

    public SettingsWindow Settings { get; }

    public Vector2 DrawnPosition { get; private set; }

    public Vector2 DrawnSize { get; private set; }

    public static Vector4 RuleColor(KeepReason rule) => rule switch
    {
        KeepReason.Gearset => Theme.Blue,
        KeepReason.Materia => Purple,
        KeepReason.Spiritbond => Pink,
        KeepReason.Tome => Yellow,
        KeepReason.Exchange => Theme.Amber,
        KeepReason.LowerJob => Coral,
        KeepReason.LockedJob => Lime,
        KeepReason.Pinned => Theme.Bright,
        _ => Theme.Muted,
    };

    public void ShowOnly(KeepReason rule, bool kept)
    {
        if (this.only == rule)
        {
            this.only = KeepReason.None;
            return;
        }

        this.only = rule;
        this.onlyText = $"only: {ItemText.Describe(rule)}";
        this.showKept = kept;
    }

    public override void PreDraw()
    {
        // Sticks to the delivery window while it is open: on its left, or on its right when that would run off screen.
        this.Position = null;
        if (SupplyList.IsOpen)
        {
            var gap = DockGap * ImGuiHelpers.GlobalScale;
            var list = SupplyList.Position;
            var left = list.X - gap - this.DrawnSize.X;
            this.Position = new Vector2(left >= 0 ? left : list.X + SupplyList.Width + gap, list.Y);
            this.PositionCondition = ImGuiCond.Always;
        }

        // Dalamud scales the constraints itself, so the measured row goes back to unscaled pixels.
        var width = Math.Max(this.config.ShowRulesOff ? MinWidth : CompactWidth, Math.Max(this.widestRow, this.headerWidth) / ImGuiHelpers.GlobalScale);
        this.SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(width, 0), MaximumSize = new Vector2(width, float.MaxValue) };
        Theme.PushWindow();
    }

    public override void PostDraw() => Theme.PopWindow();

    // Runs before each draw, so the game tooltip goes away the frame after the hover does.
    public override void Update()
    {
        ItemTooltip.Show(this.hovered);
        ItemTooltip.PlaceBeside(this.DrawnPosition, this.DrawnSize);
        this.hovered = null;
    }

    public override void OnClose() => ItemTooltip.Show(null);

    public override void Draw()
    {
        this.DrawnPosition = ImGui.GetWindowPos();
        this.DrawnSize = ImGui.GetWindowSize();
        this.DrawHeader();

        if (!this.config.DiscordNoticeDismissed)
        {
            DiscordNotice.Draw(
                this.config,
                "We now have a Discord!",
                "Help, ideas and release news for all of Vali's plugins.",
                "Join",
                ImGui.GetContentRegionAvail().X,
                markNew: false);
        }

        if (this.runner.ItemCount == 0)
        {
            ImGui.TextColored(Theme.Muted, "No gear for expert delivery found.");
            return;
        }

        this.DrawSealSummary();
        this.DrawTabs();
        var scale = ImGuiHelpers.GlobalScale;
        if (ImGui.BeginChild("items", new Vector2(ImGui.GetContentRegionAvail().X, Math.Min(this.listHeight, MaxListHeight * scale))))
        {
            this.ItemList(this.showKept ? this.runner.Kept : this.runner.Deliverable);
            this.listHeight = ImGui.GetCursorPosY();
        }

        ImGui.EndChild();
        ImGui.TextColored(Theme.Muted, "Right-click an item to always keep it, or to stop.");
    }

    private void DrawHeader()
    {
        ImGui.TextColored(Theme.Muted, "SMART EXPERT DELIVERY");
        ImGui.SameLine();
        ImGui.TextColored(this.runner.Live ? Theme.Green : Theme.Amber, this.runner.Live ? "live" : "estimate");
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(this.runner.Live ? "Read from the Expert Delivery window." : "Estimated from your inventory and armoury chest. The Expert Delivery window has the exact list.");

        // No title bar, so the header buttons are ours.
        var style = ImGui.GetStyle();
        var cog = FontAwesomeIcon.Cog.ToIconString();
        var times = FontAwesomeIcon.Times.ToIconString();
        ImGui.PushFont(UiBuilder.IconFont);
        var width = ImGui.CalcTextSize(cog).X + ImGui.CalcTextSize(times).X + (style.FramePadding.X * 4) + style.ItemSpacing.X;
        ImGui.PopFont();
        var links = this.config.ShowHeaderLinks;
        if (links && this.supportWidth > 0)
            width += this.supportWidth + this.discordWidth + (style.ItemSpacing.X * 2);

        ImGui.SameLine();
        // The window widens to fit the header when the title and buttons would overlap.
        this.headerWidth = ImGui.GetCursorPosX() + width + style.WindowPadding.X;
        ImGui.SameLine(Math.Max(ImGui.GetCursorPosX(), ImGui.GetWindowWidth() - style.WindowPadding.X - width));
        if (links)
            this.DrawLinks();
        if (Theme.HeaderButton(cog, "Keep rules"))
            this.Settings.Toggle();
        ImGui.SameLine();
        if (Theme.HeaderButton(times, "Hide. /sed brings it back."))
            this.IsOpen = false;
    }

    private void DrawLinks()
    {
        if (ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Coffee, "Support", Support, SupportActive, SupportHovered))
            Dalamud.Utility.Util.OpenLink(SupportLink);
        this.supportWidth = ImGui.GetItemRectSize().X;
        ImGui.SameLine();
        if (Theme.DiscordButton("Discord"))
            Dalamud.Utility.Util.OpenLink(Theme.DiscordLink);
        this.discordWidth = ImGui.GetItemRectSize().X;
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(Theme.DiscordHint);
        ImGui.SameLine();
    }

    private void DrawSealSummary()
    {
        var count = this.runner.Deliverable.Count;
        if (count == 0)
            return;

        var total = this.runner.SealTotal;
        if (this.runner.FitUnderCap < count)
            ImGui.TextColored(Theme.Amber, $"{total:N0} seals, {this.runner.FitUnderCap} of {count} items fit under your cap");
        else
            ImGui.TextColored(Theme.Muted, $"{total:N0} seals");
    }

    private void DrawTabs()
    {
        this.Tab($"WILL BE DELIVERED ({this.runner.Deliverable.Count})", false);
        ImGui.SameLine(0, 16 * ImGuiHelpers.GlobalScale);
        this.Tab($"KEPT ({this.runner.Kept.Count})", true);
        if (this.only == KeepReason.None)
            return;

        Theme.Pill(this.onlyText, RuleColor(this.only));
        if (ImGui.IsItemHovered())
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            ImGui.SetTooltip("Click to show everything again.");
        }

        if (ImGui.IsItemClicked())
            this.only = KeepReason.None;
    }

    private void Tab(string label, bool kept)
    {
        var active = this.showKept == kept;
        ImGui.TextColored(active ? Theme.Bright : Theme.Muted, label);
        if (active)
            ImGui.GetWindowDrawList().AddLine(ImGui.GetItemRectMin() with { Y = ImGui.GetItemRectMax().Y }, ImGui.GetItemRectMax(), ImGui.GetColorU32(Theme.Bright));
        if (ImGui.IsItemHovered())
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        if (ImGui.IsItemClicked())
            this.showKept = kept;
    }

    private bool Shows(DeliveryItem item) =>
        this.only == KeepReason.None || item.Reason == this.only || Array.IndexOf(item.RulesOff, this.only) >= 0;

    private void ItemList(IReadOnlyList<DeliveryItem> items)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var shown = 0;
        var style = ImGui.GetStyle();
        var chrome = style.ScrollbarSize + (2 * style.WindowPadding.X) - ImGui.GetWindowPos().X;
        foreach (var item in items)
        {
            if (!this.Shows(item))
                continue;

            shown++;
            var icon = Services.TextureProvider.GetFromGameIcon(new GameIconLookup(item.Icon, itemHq: item.Entry.Item.Hq)).GetWrapOrEmpty();
            ImGui.BeginGroup();
            ImGui.Image(icon.Handle, new Vector2(IconSize * scale));
            ImGui.SameLine();
            ImGui.BeginGroup();
            ImGui.TextColored(Theme.Bright, item.Name);
            this.widestRow = Math.Max(this.widestRow, ImGui.GetItemRectMax().X + chrome);
            if (item.Reason == KeepReason.None)
                Theme.Pill(ItemText.Seals(item), Theme.Green);
            else
                Theme.Pill(ItemText.Reason(item), RuleColor(item.Reason));
            foreach (var rule in this.config.ShowRulesOff ? item.RulesOff : [])
            {
                var text = ItemText.RuleOff(rule);
                ImGui.SameLine();
                if (ImGui.GetCursorPosX() + Theme.PillWidth(text) > ImGui.GetContentRegionMax().X)
                    ImGui.NewLine();
                Theme.Pill(text, RuleColor(rule));
            }

            ImGui.EndGroup();
            ImGui.EndGroup();
            if (ImGui.IsItemHovered())
            {
                this.hovered = item.Entry.Item;
                if (ImGui.IsMouseClicked(ImGuiMouseButton.Right))
                    this.ToggleAlwaysKeep(item);
            }

            ImGui.Dummy(new Vector2(0, 2 * scale));
        }

        if (shown == 0)
            ImGui.TextColored(Theme.Muted, this.only == KeepReason.None ? "Nothing here." : "Nothing here matches that rule.");
    }

    private void ToggleAlwaysKeep(DeliveryItem item)
    {
        var id = item.Entry.Item.ItemId;
        var pinned = this.config.AlwaysKeep.Add(id);
        if (!pinned)
            this.config.AlwaysKeep.Remove(id);
        this.config.Save();
        Trace.Event($"{(pinned ? "always keep" : "stop always keeping")} {item.Name} id={id}");
    }
}
