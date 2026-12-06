using SmartExpertDelivery.Core;
using Xunit;

namespace SmartExpertDelivery.Tests;

public class KeepRulesTests
{
    private const uint NormalId = 5;
    private const uint HqId = 1_000_005;

    private static readonly Dictionary<uint, int> OneHqCopy = new() { [HqId] = 1 };

    private static readonly KeepOptions Off = new() { LowerJobs = false, Materia = false, Spiritbond = false, Gearsets = false };

    private static Gear Make(int equipLevel, params JobLevel[] jobs) => new(equipLevel, jobs, false, false, false);

    [Fact]
    public void DeliversGearEveryJobHasOutgrown() =>
        Assert.Equal(KeepReason.None, KeepRules.Check(Make(47, new(51, 1), new(56, 1)), new KeepOptions()));

    [Fact]
    public void KeepsGearALowerJobCanGrowInto() =>
        Assert.Equal(KeepReason.LowerJob, KeepRules.Check(Make(50, new(100, 1), new(49, 1)), new KeepOptions()));

    [Theory]
    [InlineData(false, KeepReason.None)]
    [InlineData(true, KeepReason.LowerJob)]
    public void SameLevelGearFollowsTheOption(bool sameLevel, KeepReason expected) =>
        Assert.Equal(expected, KeepRules.Check(Make(100, new JobLevel(100, 1)), new KeepOptions { SameLevel = sameLevel }));

    [Fact]
    public void LockedJobsAreIgnoredByDefault() =>
        Assert.Equal(KeepReason.None, KeepRules.Check(Make(47, new(51, 1), new(0, 1)), new KeepOptions()));

    [Theory]
    [InlineData(50, KeepReason.None)]
    [InlineData(60, KeepReason.LockedJob)]
    public void LockedJobsCountFromTheirStartingLevel(int equipLevel, KeepReason expected) =>
        Assert.Equal(expected, KeepRules.Check(Make(equipLevel, new JobLevel(0, 60)), new KeepOptions { LockedJobs = true }));

    [Fact]
    public void TomeMateriaAndGearsetEachKeepOnTheirOwn()
    {
        var jobs = new[] { new JobLevel(100, 1) };
        Assert.Equal(KeepReason.Tome, KeepRules.Check(new Gear(50, jobs, true, false, false), new KeepOptions { TomeGear = true }));
        Assert.Equal(KeepReason.Materia, KeepRules.Check(new Gear(50, jobs, false, true, false), new KeepOptions()));
        Assert.Equal(KeepReason.Gearset, KeepRules.Check(new Gear(50, jobs, false, false, true), new KeepOptions()));
    }

    [Theory]
    [InlineData(true, KeepReason.None)]
    [InlineData(false, KeepReason.LowerJob)]
    public void OutclassedGearIsOnlyKeptForJobsWhenBestOnlyIsOff(bool bestOnly, KeepReason expected)
    {
        var jobs = new[] { new JobLevel(49, 1) };
        Assert.Equal(expected, KeepRules.Check(new Gear(100, jobs, false, false, false, Outclassed: true), new KeepOptions { BestOnly = bestOnly }));
        Assert.Equal(KeepReason.Gearset, KeepRules.Check(new Gear(100, jobs, false, false, true, Outclassed: true), new KeepOptions()));
    }

    [Fact]
    public void SpiritbondedGearIsKeptUntilTheOptionIsOff()
    {
        var gear = new Gear(50, [new JobLevel(100, 1)], false, false, false, Spiritbonded: true);
        Assert.Equal(KeepReason.Spiritbond, KeepRules.Check(gear, new KeepOptions()));
        Assert.Equal(KeepReason.None, KeepRules.Check(gear, new KeepOptions { Spiritbond = false }));
    }

    [Theory]
    [InlineData(false, KeepReason.None)]
    [InlineData(true, KeepReason.Exchange)]
    public void ExchangeGearFollowsTheOption(bool exchangeGear, KeepReason expected) =>
        Assert.Equal(expected, KeepRules.Check(new Gear(50, [new JobLevel(100, 1)], false, false, false, IsExchange: true), new KeepOptions { ExchangeGear = exchangeGear }));

    [Theory]
    [InlineData(1000, 3)]
    [InlineData(600, 2)]
    [InlineData(100, 0)]
    public void HandInsFitCheapestFirstAndNeverReachTheCap(long room, int expected) =>
        Assert.Equal(expected, SealCap.CountThatFit([300, 100, 200], room));

    [Fact]
    public void OnlyRulesThatAreOffAndMatchAreNamed() =>
        Assert.Equal(
            [KeepReason.Exchange],
            KeepRules.RulesOffThatWouldKeep(new Gear(50, [new JobLevel(100, 1)], true, true, false, IsExchange: true), new KeepOptions { TomeGear = true }));

    [Fact]
    public void EveryMatchingRuleIsNamedWithEveryOptionOff() =>
        Assert.Equal(
            [KeepReason.Gearset, KeepReason.Materia, KeepReason.Tome, KeepReason.LowerJob, KeepReason.LockedJob],
            KeepRules.RulesOffThatWouldKeep(new Gear(50, [new(1, 1), new(0, 1)], true, true, true), Off));

    [Fact]
    public void GearsetKeepsOneMatchingQualityCopyAndNoneOfTheOtherQuality() =>
        Assert.Equal([1], KeepRules.ListedCopiesGearsetsNeed(OneHqCopy, [NormalId, HqId, HqId], [NormalId, HqId, HqId]));

    [Fact]
    public void GearsetKeepsNoListedCopyWhenAnEquippedOneCoversIt() =>
        Assert.Empty(KeepRules.ListedCopiesGearsetsNeed(OneHqCopy, [HqId, HqId], [HqId]));

    [Fact]
    public void GearsetWearingTwoOfARingKeepsBothCopies() =>
        Assert.Equal([0, 1], KeepRules.ListedCopiesGearsetsNeed(new Dictionary<uint, int> { [NormalId] = 2 }, [NormalId, NormalId, NormalId], [NormalId, NormalId, NormalId]));

    [Fact]
    public void NothingIsKeptWithEveryOptionOff() =>
        Assert.Equal(KeepReason.None, KeepRules.Check(new Gear(50, [new(1, 1), new(0, 1)], true, true, true), Off));
}
