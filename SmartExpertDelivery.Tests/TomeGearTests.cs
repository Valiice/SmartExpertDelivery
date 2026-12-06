using SmartExpertDelivery.Core;
using Xunit;

namespace SmartExpertDelivery.Tests;

public class TomeGearTests
{
    private const uint Poetics = 1;
    private const uint WolfMark = 25;
    private const uint Scrip = 2;
    private const byte ScripCost = 3;

    private const uint TomeHelm = 100;
    private const uint AugmentedHelm = 101;
    private const uint PvpGrimoire = 9183;
    private const uint Upgrade = 200;

    private static Trade Buy(uint item, params Cost[] costs) => new([item, 0], costs);

    [Fact]
    public void GearBoughtWithTomestonesIsTomeGear() =>
        Assert.Equal([TomeHelm], TomeGear.Find([Buy(TomeHelm, new Cost(Poetics, TomeGear.TomestoneCost))]));

    [Fact]
    public void GearBoughtWithWolfMarksIsNot() =>
        Assert.Empty(TomeGear.Find([Buy(PvpGrimoire, new Cost(WolfMark, TomeGear.ItemCost))]));

    [Fact]
    public void GearBoughtWithScripsIsNot() =>
        Assert.Empty(TomeGear.Find([Buy(TomeHelm, new Cost(Scrip, ScripCost))]));

    [Fact]
    public void GearTradedUpFromTomeGearIsTomeGear() =>
        Assert.Equal(
            [TomeHelm, AugmentedHelm],
            TomeGear.Find([
                Buy(AugmentedHelm, new Cost(TomeHelm, TomeGear.ItemCost), new Cost(Upgrade, TomeGear.ItemCost)),
                Buy(TomeHelm, new Cost(Poetics, TomeGear.TomestoneCost)),
            ]).Order());

    [Fact]
    public void OtherExchangedGearIsEverythingTradedForThatIsNotTomeGear()
    {
        Trade[] trades = [
            Buy(TomeHelm, new Cost(Poetics, TomeGear.TomestoneCost)),
            Buy(PvpGrimoire, new Cost(WolfMark, TomeGear.ItemCost)),
        ];
        Assert.Equal([PvpGrimoire], TomeGear.FindOtherExchanged(trades, TomeGear.Find(trades)));
    }

    // A scrip or tomestone cost holds a small currency index, which must not be read as the item with that id.
    [Fact]
    public void ACurrencyIndexIsNotMistakenForATomeItem() =>
        Assert.Equal(
            [Scrip],
            TomeGear.Find([
                Buy(Scrip, new Cost(Poetics, TomeGear.TomestoneCost)),
                Buy(PvpGrimoire, new Cost(Scrip, ScripCost)),
            ]));
}
