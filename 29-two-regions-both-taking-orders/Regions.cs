using static Shop;

var nearest = Shoppers();
var europeans = nearest.Count(home => home == Eu);
Console.WriteLine($"Ladle & Loom restock: {Throws} linen throws, {Attempts} people try to buy one, {europeans} of them in Europe.");
Console.WriteLine($"North America is unreachable for attempts {OutageFrom} to {OutageTo - 1}."
    + $" A change takes {ReplicationLag} attempts to reach the other region\n");
Show("1. both regions take orders against one shared count, each with its own order numbers",
    BothWriteOneSharedCount(nearest));
Show("2. only North America takes orders; Europe sends its checkouts there", OneRegionWrites(nearest));
Show($"3. each region owns a share ({Throws - EuAllocation} and {EuAllocation}) and sells only that",
    EachRegionOwnsAShare(nearest, rebalance: false));
Show("4. each region owns a share, and stock is moved to the region running low",
    EachRegionOwnsAShare(nearest, rebalance: true));

class Result
{
    public int Sold;
    public int RefusedInOutage;
    public int CrossedOcean;
    public int TurnedAwayWithStockElsewhere;
    public int OrderNumbersUsedTwice;
    public int Oversold => Math.Max(0, Sold - Shop.Throws);
}

static class Shop
{
    public const int Throws = 200;
    public const int Attempts = 600;
    public const ulong EuSharePer100 = 40;
    public const int ReplicationLag = 5;
    public const int OutageFrom = 100;
    public const int OutageTo = 160;
    public const int OceanRoundTripMs = 180;
    public const int EuAllocation = 80;
    public const int RebalanceEvery = 20;
    public const int RebalanceWhenBelow = 10;
    public const ulong Seed = 2906;
    public const string Na = "na";
    public const string Eu = "eu";

    static IEnumerable<ulong> Lcg(ulong seed)
    {
        var x = seed;
        while (true)
        {
            unchecked { x = x * 6364136223846793005UL + 1442695040888963407UL; }
            yield return x >> 33;
        }
    }

    public static List<string> Shoppers() =>
        Lcg(Seed).Take(Attempts).Select(n => n % 100 < EuSharePer100 ? Eu : Na).ToList();

    static bool NaIsDown(int tick) => tick >= OutageFrom && tick < OutageTo;

    static string Other(string region) => region == Eu ? Na : Eu;

    public static Result BothWriteOneSharedCount(List<string> nearest)
    {
        var result = new Result();
        var soldBy = new Dictionary<string, List<int>> { [Na] = [0], [Eu] = [0] };
        for (var tick = 0; tick < nearest.Count; tick++)
        {
            var region = NaIsDown(tick) ? Eu : nearest[tick];
            var seenFromOther = soldBy[Other(region)][Math.Max(0, tick - ReplicationLag)];
            var mine = soldBy[region][^1];
            var bought = Throws - mine - seenFromOther > 0;
            foreach (var r in new[] { Na, Eu })
                soldBy[r].Add(soldBy[r][^1] + (bought && r == region ? 1 : 0));
        }
        result.Sold = soldBy[Na][^1] + soldBy[Eu][^1];
        result.OrderNumbersUsedTwice = Math.Min(soldBy[Na][^1], soldBy[Eu][^1]);
        return result;
    }

    public static Result OneRegionWrites(List<string> nearest)
    {
        var result = new Result();
        for (var tick = 0; tick < nearest.Count; tick++)
        {
            if (NaIsDown(tick))
            {
                result.RefusedInOutage++;
            }
            else if (result.Sold < Throws)
            {
                result.Sold++;
                if (nearest[tick] == Eu) result.CrossedOcean++;
            }
        }
        return result;
    }

    public static Result EachRegionOwnsAShare(List<string> nearest, bool rebalance)
    {
        var result = new Result();
        var left = new Dictionary<string, int> { [Na] = Throws - EuAllocation, [Eu] = EuAllocation };
        for (var tick = 0; tick < nearest.Count; tick++)
        {
            if (rebalance && tick % RebalanceEvery == 0 && !NaIsDown(tick)) MoveStockToTheRegionRunningLow(left);
            var region = NaIsDown(tick) ? Eu : nearest[tick];
            if (left[region] > 0)
            {
                left[region]--;
                result.Sold++;
            }
            else if (left[Other(region)] > 0)
            {
                result.TurnedAwayWithStockElsewhere++;
            }
        }
        return result;
    }

    static void MoveStockToTheRegionRunningLow(Dictionary<string, int> left)
    {
        var low = left[Na] <= left[Eu] ? Na : Eu;
        var high = Other(low);
        if (left[low] < RebalanceWhenBelow && left[high] > left[low])
        {
            var moved = (left[high] - left[low]) / 2;
            left[high] -= moved;
            left[low] += moved;
        }
    }

    public static void Show(string label, Result r)
    {
        Console.WriteLine(label);
        Console.WriteLine($"  {"throws sold",-52}{r.Sold,4}   ({r.Oversold} more than exist)");
        Console.WriteLine($"  {"order numbers used twice",-52}{r.OrderNumbersUsedTwice,4}");
        Console.WriteLine($"  {"checkouts refused while North America was down",-52}{r.RefusedInOutage,4}");
        Console.WriteLine($"  {"European checkouts that crossed the ocean",-52}{r.CrossedOcean,4}   (+{OceanRoundTripMs} ms each)");
        Console.WriteLine($"  {"told sold out while the other region had stock",-52}{r.TurnedAwayWithStockElsewhere,4}\n");
    }
}
