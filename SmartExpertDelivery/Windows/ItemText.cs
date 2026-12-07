using SmartExpertDelivery.Core;
using SmartExpertDelivery.Delivery;

namespace SmartExpertDelivery.Windows;

internal static class ItemText
{
    public static string Delivered(DeliveryItem item) => $"{item.Name}: {Seals(item)}";

    public static string DeliveredWithRulesOff(DeliveryItem item) =>
        item.RulesOff.Length == 0 ? Delivered(item) : $"{Delivered(item)}, {string.Join(", ", item.RulesOff.Select(RuleOff))}";

    public static string Kept(DeliveryItem item) => $"{item.Name}: {Reason(item)}";

    public static string Seals(DeliveryItem item) => $"{item.Entry.Seals} seals";

    public static string Reason(DeliveryItem item) => Describe(item.Reason);

    public static string RuleOff(KeepReason rule) => rule switch
    {
        KeepReason.Gearset => "gear set off",
        KeepReason.Materia => "materia off",
        KeepReason.Spiritbond => "spiritbonded off",
        KeepReason.Tome => "tomestone off",
        KeepReason.Exchange => "exchange off",
        KeepReason.LowerJob => "lower job off",
        KeepReason.LockedJob => "locked job off",
        _ => string.Empty,
    };

    public static string Describe(KeepReason reason) => reason switch
    {
        KeepReason.Gearset => "in a gear set",
        KeepReason.Materia => "has materia",
        KeepReason.Spiritbond => "fully spiritbonded",
        KeepReason.Tome => "tomestone gear",
        KeepReason.Exchange => "exchange gear",
        KeepReason.LowerJob => "a lower job can use it",
        KeepReason.LockedJob => "a locked job can use it",
        KeepReason.Pinned => "always keep",
        _ => string.Empty,
    };
}
