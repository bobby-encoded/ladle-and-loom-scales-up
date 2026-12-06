from dataclasses import dataclass

PRICES_CENTS = (6450, 11900, 2400, 1800, 3200, 24900)
POPULARITY = (3, 1, 6, 5, 4, 1)
ORDERS = 2800
REFUNDS_PER_100 = 3
CALL_MS = 40
GATEWAY_TIMEOUT_S = 30
CALL_FAILS_PER_1000 = 1
BATCH = 500
DUPLICATES_PER_100 = 1
REFUND_FIRST_PER_100 = 25
NOT_YET_APPLIED = 12
SEED = 1408
CALL_SEED = 6157
DELIVERY_SEED = 3141


@dataclass(frozen=True)
class Order:
    order_id: int
    total_cents: int
    refunded: bool


@dataclass(frozen=True)
class PaymentEvent:
    order_id: int
    status: str
    amount_cents: int
    version: int


def lcg(seed):
    x = seed
    while True:
        x = (x * 6364136223846793005 + 1442695040888963407) & 0xFFFFFFFFFFFFFFFF
        yield x >> 33


def shelf():
    return [price for price, share in zip(PRICES_CENTS, POPULARITY) for _ in range(share)]


def the_week():
    numbers, prices = lcg(SEED), shelf()
    orders = []
    for i in range(ORDERS):
        price = prices[next(numbers) % len(prices)]
        qty = 1 + next(numbers) % 2
        refunded = next(numbers) % 100 < REFUNDS_PER_100
        orders.append(Order(5001 + i, price * qty, refunded))
    return orders


def money(cents):
    return f"${cents // 100:,}.{cents % 100:02d}"


def net_revenue(orders):
    return sum(o.total_cents for o in orders if not o.refunded)


def failed_calls(calls, numbers):
    return sum(1 for _ in range(calls) if next(numbers) % 1000 < CALL_FAILS_PER_1000)


def seconds(calls):
    return calls * CALL_MS / 1000


def order_page():
    print("The order page: one order, looked up by its ID")
    print(f"  ask ordering, payments and stock, then stitch     2 network calls, {2 * CALL_MS} ms")
    print("  if payments is down                               the page shows the order, without payment status\n")


def one_call_per_order(orders, numbers):
    calls = len(orders) + len(PRICES_CENTS)
    failed = failed_calls(calls, numbers)
    print("1. ask the services, one call per order")
    print(f"  network calls                    {calls:>6}")
    print(f"  time, one after another          {seconds(calls):>6.1f} s   (the gateway gives up at {GATEWAY_TIMEOUT_S} s)")
    print(f"  calls that failed                {failed:>6}   (one is enough to lose the report)")
    print("  if payments is down                         no report\n")


def in_batches(orders, numbers):
    pages = -(-len(orders) // BATCH)
    calls = pages + 1
    failed = failed_calls(calls, numbers)
    print(f"2. ask the services, {BATCH} orders per call")
    print(f"  network calls                    {calls:>6}")
    print(f"  time, one after another          {seconds(calls):>6.1f} s")
    print(f"  calls that failed                {failed:>6}")
    print("  if payments is down                         no report\n")


def payment_events(orders):
    events = []
    for o in orders:
        events.append(PaymentEvent(o.order_id, "captured", o.total_cents, 1))
        if o.refunded:
            events.append(PaymentEvent(o.order_id, "refunded", o.total_cents, 2))
    return events


def as_delivered(events):
    numbers = lcg(DELIVERY_SEED)
    delivered, held, duplicates, refund_first = [], {}, 0, 0
    refunded_ids = {e.order_id for e in events if e.status == "refunded"}
    for event in events:
        if event.status == "captured" and event.order_id in refunded_ids and next(numbers) % 100 < REFUND_FIRST_PER_100:
            held[event.order_id] = event
            refund_first += 1
            continue
        delivered.append(event)
        if event.order_id in held:
            delivered.append(held.pop(event.order_id))
        if next(numbers) % 100 < DUPLICATES_PER_100:
            delivered.append(event)
            duplicates += 1
    return delivered, duplicates, refund_first


def add_up_deltas(delivered):
    return sum(e.amount_cents if e.status == "captured" else -e.amount_cents for e in delivered)


def last_one_wins(delivered):
    latest = {}
    for e in delivered:
        latest[e.order_id] = e
    return sum(e.amount_cents for e in latest.values() if e.status == "captured")


def highest_version_wins(delivered):
    latest = {}
    for e in delivered:
        if e.order_id not in latest or e.version > latest[e.order_id].version:
            latest[e.order_id] = e
    return sum(e.amount_cents for e in latest.values() if e.status == "captured")


def read_model(delivered, truth):
    applied = delivered[:-NOT_YET_APPLIED]
    behind = truth - highest_version_wins(applied)
    print("3. a read model: the report's own table, kept up to date by payment events")
    print(f"  network calls when the report runs {0:>4}")
    print("  time                                        one query on one table")
    print(f"  events not yet applied at 9:00   {NOT_YET_APPLIED:>6}   (the report is {money(abs(behind))} behind, and says so)")
    print("  if payments is down                         the report still answers, as of the last event applied\n")


def feeding(delivered, duplicates, refund_first, truth):
    print(f"Feeding the read model: {len(delivered)} events arrive, {duplicates} of them twice,"
          f" {refund_first} refunds ahead of their payment")
    ways = (("a. delta events, added up as they arrive", add_up_deltas),
            ("b. state events, the last to arrive wins", last_one_wins),
            ("c. state events with a version, highest wins", highest_version_wins))
    for label, total in ways:
        revenue = total(delivered)
        print(f"  {label:<46}{money(revenue):>12}   off by {money(abs(revenue - truth))}")
    print(f"  {'the payments service itself':<46}{money(truth):>12}")


if __name__ == "__main__":
    week = the_week()
    truth = net_revenue(week)
    refunds = sum(1 for o in week if o.refunded)
    calls = lcg(CALL_SEED)
    print(f"Ladle & Loom, one week: {ORDERS} orders, {refunds} refunded."
          f" A network call takes {CALL_MS} ms and fails {CALL_FAILS_PER_1000} time in 1,000\n")
    order_page()
    print("The weekly sales report: every order, with what was paid")
    one_call_per_order(week, calls)
    in_batches(week, calls)
    delivered, duplicates, refund_first = as_delivered(payment_events(week))
    read_model(delivered, truth)
    feeding(delivered, duplicates, refund_first, truth)
