namespace SmartExpertDelivery.Core;

public readonly record struct Cost(uint Id, byte Type);

public sealed record Trade(IReadOnlyList<uint> Receives, IReadOnlyList<Cost> Costs);

public static class TomeGear
{
    public const byte ItemCost = 0;
    public const byte TomestoneCost = 2;

    // What a shop charges is marked on each cost: Wolf Mark and primal shops share a currency type with tomestone ones.
    public static HashSet<uint> Find(IReadOnlyCollection<Trade> trades)
    {
        var tome = trades.Where(t => t.Costs.Any(c => c.Type == TomestoneCost))
            .SelectMany(t => t.Receives)
            .ToHashSet();

        var augmentedFromTome = trades
            .Where(t => t.Costs.Any(c => c.Type == ItemCost && c.Id != 0 && tome.Contains(c.Id)))
            .SelectMany(t => t.Receives)
            .ToList();

        tome.UnionWith(augmentedFromTome);
        tome.Remove(0);
        return tome;
    }

    public static HashSet<uint> FindOtherExchanged(IReadOnlyCollection<Trade> trades, IReadOnlySet<uint> tome) =>
        [.. trades.SelectMany(t => t.Receives).Where(id => id != 0 && !tome.Contains(id))];
}
