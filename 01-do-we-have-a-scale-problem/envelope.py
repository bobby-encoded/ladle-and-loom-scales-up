import math

SECONDS_PER_DAY = 86_400
ONE_BOX_RPS = 300
HEADROOM = 0.7
AVG_RESPONSE_KB = 60
ORDER_ROW_KB = 2


def estimate(name, visitors, requests_per_visit, peak_factor, static_share, orders):
    per_day = visitors * requests_per_visit
    avg_rps = per_day / SECONDS_PER_DAY

    peak_rps = avg_rps * peak_factor

    app_peak_rps = peak_rps * (1 - static_share)

    usable = ONE_BOX_RPS * HEADROOM
    boxes_with_cdn = math.ceil(app_peak_rps / usable)
    boxes_without_cdn = math.ceil(peak_rps / usable)

    peak_orders_per_sec = orders / SECONDS_PER_DAY * peak_factor
    peak_mbit = peak_rps * AVG_RESPONSE_KB * 8 / 1000

    print(f"== {name}")
    print(f"   requests/day          {per_day:>12,}")
    print(f"   average per second    {avg_rps:>12,.1f}")
    print(f"   peak per second       {peak_rps:>12,.1f}   (x{peak_factor} in the busiest hour)")
    print(f"   peak reaching the app {app_peak_rps:>12,.1f}   (CDN serves {static_share:.0%})")
    print(f"   app servers needed    {boxes_with_cdn:>12}   ({boxes_without_cdn} without a CDN)")
    print(f"   orders/sec at peak    {peak_orders_per_sec:>12,.2f}   (database writes are tiny)")
    print(f"   bandwidth at peak     {peak_mbit:>12,.1f}   Mbit/s")
    print()


def storage_per_year(orders_per_day):
    mb = orders_per_day * ORDER_ROW_KB * 365 / 1000
    print(f"== Order storage for a year at {orders_per_day:,} orders/day: {mb:,.1f} MB")


if __name__ == "__main__":
    print(f"Rule of thumb: 1,000,000 requests/day = {1_000_000 / SECONDS_PER_DAY:.1f} per second\n")
    estimate("Normal day",          40_000,    25, 3, 0.80,    400)
    estimate("Viral video day",     600_000,   25, 8, 0.80,  6_000)
    estimate("Winter Market sale", 1_200_000,  30, 6, 0.80, 30_000)
    storage_per_year(400)
