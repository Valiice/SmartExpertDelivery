using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using SmartExpertDelivery.Core;
using SmartExpertDelivery.Delivery;

namespace SmartExpertDelivery.Windows;

internal sealed class SettingsWindow : Window
{
    private readonly Configuration config;
    private readonly DeliveryRunner runner;
    private readonly MainWindow main;
    private Vector2 size;

    public SettingsWindow(Configuration config, DeliveryRunner runner, MainWindow main)
        : base("Smart Expert Delivery rules###SmartExpertDeliverySettings", ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoMove)
    {
        this.config = config;
        this.runner = runner;
        this.main = main;
        this.PositionCondition = ImGuiCond.Always;
    }

    public override bool DrawConditions() => this.main.IsOpen;

    public override void PreDraw()
    {
        // Sits right of the main card and the delivery window, or left of both when that would run off screen.
        var gap = MainWindow.DockGap * ImGuiHelpers.GlobalScale;
        var card = this.main.DrawnPosition;
        var left = card.X;
        var right = card.X + this.main.DrawnSize.X;
        if (SupplyList.IsOpen)
        {
            var list = SupplyList.Position.X;
            left = Math.Min(left, list);
            right = Math.Max(right, list + SupplyList.Width);
        }

        var fits = right + gap + this.size.X <= ImGui.GetIO().DisplaySize.X;
        this.Position = new Vector2(fits ? right + gap : left - gap - this.size.X, card.Y);
        Theme.PushWindow();
    }

    public override void PostDraw() => Theme.PopWindow();

    public override void Draw()
    {
        this.size = ImGui.GetWindowSize();
        var keep = this.config.Keep;

        ImGui.TextColored(Theme.Muted, "KEEP RULES");
        var times = FontAwesomeIcon.Times.ToIconString();
        var style = ImGui.GetStyle();
        ImGui.PushFont(UiBuilder.IconFont);
        var width = ImGui.CalcTextSize(times).X + (style.FramePadding.X * 2);
        ImGui.PopFont();
        ImGui.SameLine(ImGui.GetWindowWidth() - style.WindowPadding.X - width);
        if (Theme.HeaderButton(times, "Close"))
            this.IsOpen = false;

        ImGui.TextColored(Theme.Muted, "Gear matching a ticked rule stays in your inventory.");
        ImGui.TextColored(Theme.Muted, "Click a count to show only those items.");

        ImGui.PushStyleColor(ImGuiCol.FrameBg, Theme.Track);
        ImGui.PushStyleColor(ImGuiCol.CheckMark, Theme.Amber);
        this.Toggle("Keep gear my lower level jobs can still use", keep.LowerJobs, v => keep.LowerJobs = v, "Kept while any unlocked job that can equip it is below its equip level.", KeepReason.LowerJob);
        ImGui.Indent();
        ImGui.BeginDisabled(!keep.LowerJobs);
        this.Toggle("Also keep gear at a job's current level", keep.SameLevel, v => keep.SameLevel = v, "Level 50 gear is kept while a job that can equip it is exactly level 50.");
        this.Toggle("Only the best piece per slot", keep.BestOnly, v => keep.BestOnly = v, "Gear is not kept for a job when you own a higher item level piece for the same slot and equip level that it can wear.");
        ImGui.EndDisabled();
        ImGui.Unindent();
        this.Toggle("Keep gear for jobs I have not unlocked", keep.LockedJobs, v => keep.LockedJobs = v, "Counted from the job's starting level. A locked Blue Mage keeps all caster gear.", KeepReason.LockedJob);
        this.Toggle("Keep tomestone gear", keep.TomeGear, v => keep.TomeGear = v, "Includes the augmented versions.", KeepReason.Tome);
        this.Toggle("Keep other exchange gear", keep.ExchangeGear, v => keep.ExchangeGear = v, "Gear traded for at an exchange vendor with anything but tomestones: PvP, primal, ultimate, raid token, hunt and scrip gear.", KeepReason.Exchange);
        this.Toggle("Keep gear with materia", keep.Materia, v => keep.Materia = v, "Checked per item: an unmelded copy of the same item is still delivered.", KeepReason.Materia);
        this.Toggle("Keep fully spiritbonded gear", keep.Spiritbond, v => keep.Spiritbond = v, "Gear at 100% spiritbond, so you can extract its materia first.", KeepReason.Spiritbond);
        this.Toggle("Keep gear that is part of a gear set", keep.Gearsets, v => keep.Gearsets = v, "High quality and normal quality count as different items. Spare identical copies are delivered.", KeepReason.Gearset);
        this.DrawAlwaysKept();

        ImGui.Dummy(new Vector2(0, 2 * ImGuiHelpers.GlobalScale));
        ImGui.Separator();
        ImGui.TextColored(Theme.Muted, "DISPLAY");
        this.Toggle("Show the Deliver button on the right", this.config.OverlayOnRight, v => this.config.OverlayOnRight = v, "Moves it to the right corner of the Expert Delivery window, out of the way of other plugins' buttons.");
        this.Toggle("Show which unticked rule would keep an item", this.config.ShowRulesOff, v => this.config.ShowRulesOff = v, "The tags like \"lower job off\" on items that will be delivered.");
        this.Toggle("Show Support and Discord buttons", this.config.ShowHeaderLinks, v => this.config.ShowHeaderLinks = v, "The Support and Discord buttons in the header of the main window.");
        ImGui.PopStyleColor(2);
    }

    private void DrawAlwaysKept()
    {
        var count = this.config.AlwaysKeep.Count;
        if (count == 0)
            return;

        ImGui.TextColored(Theme.Bright, $"{count} always kept by right-click");
        this.DrawCount(KeepReason.Pinned, true);
        ImGui.SameLine();
        if (!ImGui.SmallButton("Forget all"))
            return;

        Trace.Event($"forget all {count} always kept items");
        this.config.AlwaysKeep.Clear();
        this.config.Save();
    }

    private void Toggle(string label, bool value, Action<bool> set, string tooltip, KeepReason rule = KeepReason.None)
    {
        if (ImGui.Checkbox(label, ref value))
        {
            set(value);
            this.config.Save();
        }

        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(tooltip);
        if (rule != KeepReason.None)
            this.DrawCount(rule, value);
    }

    private void DrawCount(KeepReason rule, bool ticked)
    {
        var matching = this.runner.ItemsMatching(rule);
        if (matching == 0)
            return;

        ImGui.SameLine();
        ImGui.TextColored(MainWindow.RuleColor(rule), ticked ? $"keeps {matching}" : $"would keep {matching}");
        if (ImGui.IsItemHovered())
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            ImGui.SetTooltip("Click to show only these items. Click again to show everything.");
        }

        if (ImGui.IsItemClicked())
            this.main.ShowOnly(rule, ticked);
    }
}
