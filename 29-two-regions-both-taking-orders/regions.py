from dataclasses import dataclass

THROWS = 200
ATTEMPTS = 600
EU_SHARE_PER_100 = 40
REPLICATION_LAG = 5
OUTAGE_FROM, OUTAGE_TO = 100, 160
OCEAN_ROUND_TRIP_MS = 180
EU_ALLOCATION = 80
REBALANCE_EVERY = 20
REBALANCE_WHEN_BELOW = 10
FIRST_ORDER_NUMBER = 9001
SEED = 2906
NA, EU = "na", "eu"


@dataclass
class Result:
    sold: int = 0
    refused_in_outage: int = 0
    crossed_ocean: int = 0
    turned_away_with_stock_elsewhere: int = 0
    order_numbers_used_twice: int = 0

    @property
    def oversold(self):
        return max(0, self.sold - THROWS)


def lcg(seed):
    x = seed
    while True:
        x = (x * 6364136223846793005 + 1442695040888963407) & 0xFFFFFFFFFFFFFFFF
        yield x >> 33


def shoppers():
    numbers = lcg(SEED)
    return [EU if next(numbers) % 100 < EU_SHARE_PER_100 else NA for _ in range(ATTEMPTS)]


def na_is_down(tick):
    return OUTAGE_FROM <= tick < OUTAGE_TO


def both_write_one_shared_count(nearest):
    result = Result()
    sold_by = {NA: [0], EU: [0]}
    for tick, home in enumerate(nearest):
        region = EU if na_is_down(tick) else home
        other = NA if region == EU else EU
        seen_from_other = sold_by[other][max(0, tick - REPLICATION_LAG)]
        mine = sold_by[region][-1]
        bought = THROWS - mine - seen_from_other > 0
        for r in (NA, EU):
            sold_by[r].append(sold_by[r][-1] + (1 if bought and r == region else 0))
    result.sold = sold_by[NA][-1] + sold_by[EU][-1]
    result.order_numbers_used_twice = min(sold_by[NA][-1], sold_by[EU][-1])
    return result


def one_region_writes(nearest):
    result = Result()
    for tick, home in enumerate(nearest):
        if na_is_down(tick):
            result.refused_in_outage += 1
        elif result.sold < THROWS:
            result.sold += 1
            result.crossed_ocean += home == EU
    return result


def each_region_owns_a_share(nearest, rebalance):
    result = Result()
    left = {NA: THROWS - EU_ALLOCATION, EU: EU_ALLOCATION}
    for tick, home in enumerate(nearest):
        if rebalance and tick % REBALANCE_EVERY == 0 and not na_is_down(tick):
            move_stock_to_the_region_running_low(left)
        region = EU if na_is_down(tick) else home
        other = NA if region == EU else EU
        if left[region] > 0:
            left[region] -= 1
            result.sold += 1
        elif left[other] > 0:
            result.turned_away_with_stock_elsewhere += 1
    return result


def move_stock_to_the_region_running_low(left):
    low, high = sorted((NA, EU), key=lambda r: left[r])
    if left[low] < REBALANCE_WHEN_BELOW and left[high] > left[low]:
        moved = (left[high] - left[low]) // 2
        left[high] -= moved
        left[low] += moved


def show(label, r):
    print(label)
    print(f"  {'throws sold':<52}{r.sold:>4}   ({r.oversold} more than exist)")
    print(f"  {'order numbers used twice':<52}{r.order_numbers_used_twice:>4}")
    print(f"  {'checkouts refused while North America was down':<52}{r.refused_in_outage:>4}")
    print(f"  {'European checkouts that crossed the ocean':<52}{r.crossed_ocean:>4}   (+{OCEAN_ROUND_TRIP_MS} ms each)")
    print(f"  {'told sold out while the other region had stock':<52}{r.turned_away_with_stock_elsewhere:>4}\n")


if __name__ == "__main__":
    nearest = shoppers()
    europeans = sum(1 for home in nearest if home == EU)
    print(f"Ladle & Loom restock: {THROWS} linen throws, {ATTEMPTS} people try to buy one, {europeans} of them in Europe.")
    print(f"North America is unreachable for attempts {OUTAGE_FROM} to {OUTAGE_TO - 1}."
          f" A change takes {REPLICATION_LAG} attempts to reach the other region\n")
    show("1. both regions take orders against one shared count, each with its own order numbers",
         both_write_one_shared_count(nearest))
    show("2. only North America takes orders; Europe sends its checkouts there", one_region_writes(nearest))
    show(f"3. each region owns a share ({THROWS - EU_ALLOCATION} and {EU_ALLOCATION}) and sells only that",
         each_region_owns_a_share(nearest, rebalance=False))
    show("4. each region owns a share, and stock is moved to the region running low",
         each_region_owns_a_share(nearest, rebalance=True))
