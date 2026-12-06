MESSAGES = 400
LEO_MESSAGE, LEO_ORDER = 233, 2718
SEED = 2718


def lcg(seed):
    x = seed
    while True:
        x = (x * 6364136223846793005 + 1442695040888963407) & 0xFFFFFFFFFFFFFFFF
        yield x >> 33


def day():
    rng, kinds = lcg(SEED), []
    for n in range(1, MESSAGES + 1):
        r = next(rng) % 1000
        kind = "slow" if r < 15 else "lost ack" if r < 25 else "crash after" if r < 30 else "crash before" if r < 35 else "normal"
        kinds.append("slow" if n == LEO_MESSAGE else kind)
    return kinds


def order_of(n):
    return LEO_ORDER if n == LEO_MESSAGE else 8000 + n


class Provider:

    def __init__(self):
        self.charges = []
        self.by_key = {}

    def charge(self, order, key=None):
        if key is not None and key in self.by_key:
            return self.by_key[key]
        payment_id = f"pay_{len(self.charges) + 1}"
        self.charges.append((payment_id, order))
        if key is not None:
            self.by_key[key] = payment_id
        return payment_id


class Payments:

    def __init__(self):
        self.rows = []
        self.by_key = {}

    def has_order(self, order):
        return any(r["order"] == order for r in self.rows)

    def claim(self, key, order):
        if key not in self.by_key:
            row = {"order": order, "key": key, "status": "started", "payment_id": None}
            self.rows.append(row)
            self.by_key[key] = row
        return self.by_key[key]


def charge_every_time(order, db, provider):
    yield "before card call"
    payment_id = provider.charge(order)
    yield "after card call"
    db.rows.append({"order": order, "key": None, "status": "done", "payment_id": payment_id})


def check_then_charge(order, db, provider):
    if db.has_order(order):
        return
    yield "before card call"
    payment_id = provider.charge(order)
    yield "after card call"
    db.rows.append({"order": order, "key": None, "status": "done", "payment_id": payment_id})


def with_idempotency_key(order, db, provider):
    key = f"order-{order}-payment"
    row = db.claim(key, order)
    if row["status"] == "done":
        return
    yield "before card call"
    payment_id = provider.charge(order, key)
    yield "after card call"
    row["status"], row["payment_id"] = "done", payment_id


def advance(gen, to):
    for point in gen:
        if point == to:
            return True
    return False


def run(handler, ack_on_receipt):
    db, provider, deliveries = Payments(), Provider(), 0
    for n, kind in enumerate(day(), start=1):
        order = order_of(n)
        first = handler(order, db, provider)
        deliveries += 1
        redeliver = not ack_on_receipt
        if kind == "normal":
            advance(first, None)
        elif kind == "slow":
            advance(first, "before card call")
            if redeliver:
                deliveries += 1
                advance(handler(order, db, provider), None)
            advance(first, None)
        elif kind == "lost ack":
            advance(first, None)
            if redeliver:
                deliveries += 1
                advance(handler(order, db, provider), None)
        else:
            advance(first, "after card call" if kind == "crash after" else "before card call")
            if redeliver:
                deliveries += 1
                advance(handler(order, db, provider), None)
    return db, provider, deliveries


def report(title, handler, ack_on_receipt=False):
    db, provider, deliveries = run(handler, ack_on_receipt)
    charges = {}
    for _, order in provider.charges:
        charges[order] = charges.get(order, 0) + 1
    recorded = {r["order"] for r in db.rows if r["status"] == "done"}
    twice = sum(1 for c in charges.values() if c > 1)
    never = sum(1 for n in range(1, MESSAGES + 1) if order_of(n) not in charges)
    no_record = sum(1 for o in charges if o not in recorded)
    leo = charges.get(LEO_ORDER, 0)
    print(title)
    print(f"  {'deliveries':<34}{deliveries:>5}")
    print(f"  {'card charges taken':<34}{len(provider.charges):>5}")
    print(f"  {'customers charged twice':<34}{twice:>5}{'   <- rule 1 broken' if twice else ''}")
    print(f"  {'orders never charged':<34}{never:>5}{'   <- shipped for free' if never else ''}")
    print(f"  {'money taken, no payment record':<34}{no_record:>5}{'   <- nobody knows' if no_record else ''}")
    print(f"  {'charges on leo, order 2718':<34}{leo:>5}   (${leo * 119:.2f})\n")


if __name__ == "__main__":
    kinds = day()
    counts = {k: kinds.count(k) for k in ["slow", "lost ack", "crash after", "crash before"]}
    print(f"A normal autumn day: {MESSAGES} take-payment messages, delivered at least once")
    print("  " + ", ".join(f"{k}: {v}" for k, v in counts.items()) + "\n")
    report("1. charge on every delivery", charge_every_time)
    report("2. check for a payment row, then charge", check_then_charge)
    report("3. ack on receipt (at most once)", charge_every_time, ack_on_receipt=True)
    report("4. idempotency key: unique claim, same key to the provider", with_idempotency_key)
