PARTITIONS = 4
DAY = 24 * 3600
STALL_START, STALL_END = 21 * 3600 + 5 * 60, DAY + 15 * 3600 + 25 * 60
START, END = 18 * 3600, DAY + 18 * 3600
EMAIL_SECONDS = 1
LEO = "2718"
EVENTS = ["order-placed", "payment-captured", "order-shipped"]
EMAIL = {"order-placed": "placed", "payment-captured": "paid", "order-shipped": "shipped"}


def fnv1a(text):
    h = 0x811C9DC5
    for byte in text.encode():
        h = ((h ^ byte) * 0x01000193) & 0xFFFFFFFF
    return h


class Lcg:
    def __init__(self, seed):
        self.state = seed

    def between(self, low, high):
        self.state = (self.state * 1103515245 + 12345) % 2**31
        return low + self.state % (high - low + 1)


def ship_time(placed, rng):
    t = placed + rng.between(90, 240) * 60
    if not 8 * 3600 <= t % DAY < 17 * 3600:
        next_morning = (t // DAY + (1 if t % DAY >= 17 * 3600 else 0)) * DAY + 8 * 3600
        t = next_morning + rng.between(0, 180) * 60
    return t if t < END else None


def orders():
    rng, t, n, result = Lcg(14), START, 5001, []
    while t < DAY + 17 * 3600:
        result.append((str(n), t, t + 4, ship_time(t, rng)))
        quiet = t % DAY >= 23 * 3600 or t % DAY < 7 * 3600
        t += rng.between(900, 2400) if quiet else rng.between(60, 240)
        n += 1
    result.append((LEO, 21 * 3600 + 12 * 60, 21 * 3600 + 12 * 60 + 35, DAY + 14 * 3600 + 40 * 60))
    return sorted(result, key=lambda o: o[1])


def produce(order_id, event, payments_version):
    if event == "payment-captured" and payments_version == 2:
        key = f"pay-{order_id}"
    else:
        key = order_id
    return {"key": key, "order_id": order_id, "type": event}


def replay(payments_version, partitions):
    events = []
    for order_id, placed, paid, shipped in orders():
        for event, at in zip(EVENTS, (placed, paid, shipped)):
            if at is not None:
                events.append((at, produce(order_id, event, payments_version)))
    events.sort(key=lambda e: e[0])
    stuck = fnv1a(f"pay-{LEO}") % partitions
    free = [0] * partitions
    sent, held = [], 0
    for at, msg in events:
        p = fnv1a(msg["key"]) % partitions
        start = max(at, free[p])
        if p == stuck and STALL_START <= start < STALL_END:
            start = STALL_END
        if start - at > 3600:
            held += 1
        free[p] = start + EMAIL_SECONDS
        sent.append((free[p], len(sent), msg["order_id"], EMAIL[msg["type"]]))
    received = {}
    for at, _, order_id, email in sorted(sent):
        received.setdefault(order_id, []).append((at, email))
    wrong = sum(1 for got in received.values() if [e for _, e in got] != ["placed", "paid", "shipped"][:len(got)])
    return received, wrong, held, len(events)


def hhmm(seconds):
    day = "Mon" if seconds < DAY else "Tue"
    return f"{day} {seconds % DAY // 3600:02d}:{seconds % 3600 // 60:02d}"


def report(title, payments_version, partitions):
    received, wrong, held, total = replay(payments_version, partitions)
    leo = "  ".join(f"{hhmm(at)} {email}" for at, email in received[LEO])
    flag = "   <- out of order" if [e for _, e in received[LEO]] != ["placed", "paid", "shipped"] else ""
    print(title)
    print(f"  leo, order 2718: {leo}{flag}")
    print(f"  orders with emails out of order: {wrong} of {len(received)}")
    print(f"  emails more than an hour late:   {held} of {total}\n")


def contract_check(producer, event, payments_version):
    msg = produce("9001", event, payments_version)
    problems = []
    if msg["key"] != msg["order_id"]:
        problems.append("key must be the order ID")
    if msg["type"] not in EVENTS:
        problems.append("unknown event type")
    result = "ok" if not problems else "FAIL: " + ", ".join(problems)
    print(f"  {producer:<13}{event:<18}key={msg['key']:<10}{result}")


if __name__ == "__main__":
    print(f"The email service, Monday 18:00 to Tuesday 18:00: {PARTITIONS} partitions; one consumer stuck from "
          f"{hhmm(STALL_START)} to {hhmm(STALL_END)}\n")
    report("1. payments keys by payment ID (as deployed)", 2, PARTITIONS)
    report("2. one partition for everything", 2, 1)
    report("3. every event keyed by order ID", 3, PARTITIONS)
    print("Contract check: every order event is keyed by its order ID")
    contract_check("orders", "order-placed", 3)
    contract_check("payments v2", "payment-captured", 2)
    contract_check("payments v3", "payment-captured", 3)
    contract_check("orders", "order-shipped", 3)
