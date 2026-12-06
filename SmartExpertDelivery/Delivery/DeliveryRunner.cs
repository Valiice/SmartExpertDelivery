using System.Text.Json;
using Dalamud.Game.ClientState.Conditions;
using SmartExpertDelivery.Core;

namespace SmartExpertDelivery.Delivery;

internal sealed record DeliveryItem(SupplyEntry Entry, string Name, uint Icon, KeepReason Reason, KeepReason[] RulesOff);

internal sealed class DeliveryRunner(Configuration config, GearCatalog catalog)
{
    private const int TickMilliseconds = 200;
    private const int MaxAttemptsPerItem = 10;

    private readonly List<SupplyEntry> entries = [];
    private readonly List<DeliveryItem> deliverable = [];
    private readonly List<DeliveryItem> kept = [];

    private long nextTick;
    private uint lastItem;
    private int lastCount;
    private int attempts;
    private readonly int[] ruleCounts = new int[Enum.GetValues<KeepReason>().Length];
    private (int Deliverable, int Kept) tracedCounts;

    public bool Running { get; private set; }

    public string Status { get; private set; } = string.Empty;

    public IReadOnlyList<DeliveryItem> Deliverable => this.deliverable;

    public IReadOnlyList<DeliveryItem> Kept => this.kept;

    public bool PreviewInventory { get; set; }

    public bool Live { get; private set; }

    public int ItemCount => this.deliverable.Count + this.kept.Count;

    // Includes the seal buffs active right now; the game may round a seal or two differently.
    public long SealTotal => this.deliverable.Sum(i => (long)(i.Entry.Seals * PlayerGear.SealMultiplier));

    // For a ticked rule the items it keeps, for an unticked one the delivered items it would keep.
    public int ItemsMatching(KeepReason rule) => this.ruleCounts[(int)rule];

    public int FitUnderCap { get; private set; }

    public bool ShowOverlay => this.Running || this.Live;

    public void Start()
    {
        this.Running = true;
        this.Status = string.Empty;
        this.attempts = 0;
        Trace.Event($"start: {this.deliverable.Count} to deliver for {this.SealTotal} seals, {this.kept.Count} kept, room for {PlayerGear.SealRoom}, multiplier {PlayerGear.SealMultiplier}");
        foreach (var item in this.kept)
            Trace.Event($"  kept [{item.Entry.Index}] {item.Name}: {item.Reason}");
    }

    public void Stop(string status)
    {
        if (this.Running)
            Trace.Event($"stop: \"{status}\", {this.deliverable.Count} still deliverable, room for {PlayerGear.SealRoom}");
        this.Running = false;
        this.Status = status;
    }

    public void Update()
    {
        if (Environment.TickCount64 < this.nextTick)
            return;
        this.nextTick = Environment.TickCount64 + TickMilliseconds;

        if (this.Running && (SupplyList.ConfirmReward() || SupplyList.ConfirmPrompt()))
            return;

        if (!SupplyList.IsOpen)
        {
            var listHiddenByRewardWindow = this.Running && Services.Condition[ConditionFlag.OccupiedInQuestEvent];
            if (listHiddenByRewardWindow)
                return;
            this.Stop(string.Empty);
            this.Preview();
            return;
        }

        if (!SupplyList.TryRead(this.entries))
        {
            if (!this.Running)
                this.Preview();
            return;
        }

        this.Live = true;
        this.Evaluate();
        if (this.Running)
            this.DeliverNext();
    }

    private void Preview()
    {
        this.Live = false;
        if (!this.PreviewInventory)
        {
            this.Clear();
            return;
        }

        this.entries.Clear();
        foreach (var item in PlayerGear.Carried())
        {
            if (catalog.Find(item.ItemId) is { Seals: > 0 } gear)
                this.entries.Add(new SupplyEntry(this.entries.Count, item, gear.Seals));
        }

        this.Evaluate();
    }

    private void Clear()
    {
        this.deliverable.Clear();
        this.kept.Clear();
        Array.Clear(this.ruleCounts);
    }

    private void Evaluate()
    {
        this.Clear();
        var levels = PlayerGear.JobLevels(catalog.Jobs);
        var owned = PlayerGear.Owned();
        var ownedGear = config.Keep.BestOnly ? owned.Select(i => catalog.Find(i.ItemId)).OfType<GearEntry>().ToList() : [];
        var gearsetEntries = this.EntriesGearsetsNeed(owned);

        foreach (var entry in this.entries)
        {
            var gear = catalog.Find(entry.Item.ItemId);
            if (gear == null)
                continue;
            var facts = new Gear(
                gear.EquipLevel,
                Array.ConvertAll(gear.JobIndexes, i => levels[i]),
                gear.IsTome,
                gear.Meldable && entry.Item.Melded,
                gearsetEntries.Contains(entry.Index),
                ownedGear.Count(gear.OutclassedBy) >= gear.Wearable,
                entry.Item.Spiritbonded,
                gear.IsExchange);
            var reason = config.AlwaysKeep.Contains(entry.Item.ItemId) ? KeepReason.Pinned : KeepRules.Check(facts, config.Keep);
            KeepReason[] rulesOff = reason == KeepReason.None ? [.. KeepRules.RulesOffThatWouldKeep(facts, config.Keep)] : [];
            this.ruleCounts[(int)reason]++;
            foreach (var rule in rulesOff)
                this.ruleCounts[(int)rule]++;
            (reason == KeepReason.None ? this.deliverable : this.kept).Add(new DeliveryItem(entry, gear.Name, gear.Icon, reason, rulesOff));
        }

        var multiplier = PlayerGear.SealMultiplier;
        this.FitUnderCap = SealCap.CountThatFit(this.deliverable.Select(i => (long)(i.Entry.Seals * multiplier)), PlayerGear.SealRoom);
        this.TraceListsOnChange();
    }

    private void TraceListsOnChange()
    {
        var counts = (this.deliverable.Count, this.kept.Count);
        if (!Trace.Enabled || this.Running || counts == this.tracedCounts)
            return;
        this.tracedCounts = counts;

        var lines = this.deliverable.Concat(this.kept).Select(this.TraceLine);
        Trace.Event($"lists: {counts.Item1} to deliver, {counts.Item2} kept, live {this.Live}, {this.FitUnderCap} fit in room for {PlayerGear.SealRoom}, rules {JsonSerializer.Serialize(config.Keep)}, jobs {this.JobLevelsText()}{string.Concat(lines)}");
    }

    private string JobLevelsText()
    {
        var levels = PlayerGear.JobLevels(catalog.Jobs);
        return string.Join(' ', catalog.Jobs.Select((job, i) => $"{job.Abbreviation.ExtractText()}{levels[i].Level}"));
    }

    private string TraceLine(DeliveryItem item)
    {
        var carried = item.Entry.Item;
        var gear = catalog.Find(carried.ItemId)!;
        return $"{Environment.NewLine}  [{item.Entry.Index}] {item.Name} id={carried.ItemId} hq={carried.Hq} melded={carried.Melded} bonded={carried.Spiritbonded} tome={gear.IsTome} exchange={gear.IsExchange} ilvl={gear.ItemLevel} equip={gear.EquipLevel} slot={gear.Slot} kept={item.Reason} rulesOff=\"{string.Join(", ", item.RulesOff)}\"";
    }

    private HashSet<int> EntriesGearsetsNeed(List<CarriedItem> owned)
    {
        var meldedFirst = this.entries.OrderByDescending(e => e.Item.Melded).ToList();
        var needed = KeepRules.ListedCopiesGearsetsNeed(
            PlayerGear.MostCopiesWornByAnyGearset(),
            owned.ConvertAll(i => i.RawId),
            meldedFirst.ConvertAll(e => e.Item.RawId));
        return [.. needed.Select(i => meldedFirst[i].Index)];
    }

    private void DeliverNext()
    {
        var room = PlayerGear.SealRoom;
        var multiplier = PlayerGear.SealMultiplier;
        var next = this.deliverable.Where(i => i.Entry.Seals * multiplier < room).MinBy(i => i.Entry.Seals);
        if (next == null)
        {
            this.Stop(this.deliverable.Count == 0 ? "Done." : "Seal cap reached, spend some seals first.");
            return;
        }

        var sameAttempt = next.Entry.Item.ItemId == this.lastItem && this.entries.Count == this.lastCount;
        this.attempts = sameAttempt ? this.attempts + 1 : 0;
        this.lastItem = next.Entry.Item.ItemId;
        this.lastCount = this.entries.Count;
        if (this.attempts >= MaxAttemptsPerItem)
        {
            this.Stop($"Stopped: {next.Name} would not hand in.");
            return;
        }

        if (Trace.Enabled)
            Trace.Event($"hand in [{next.Entry.Index}] {next.Name} ({next.Entry.Item.Container} slot {next.Entry.Item.Slot}) for {next.Entry.Seals}, attempt {this.attempts + 1}, {this.entries.Count} listed, room for {room}");
        SupplyList.HandIn(next.Entry.Index);
    }
}
