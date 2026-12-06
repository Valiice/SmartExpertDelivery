namespace SmartExpertDelivery.Core;

public static class SealCap
{
    // Hand-ins go cheapest first, and one that would reach the cap is refused.
    public static int CountThatFit(IEnumerable<long> rewards, long room)
    {
        var count = 0;
        foreach (var reward in rewards.Order())
        {
            if (reward >= room)
                break;
            room -= reward;
            count++;
        }

        return count;
    }
}
