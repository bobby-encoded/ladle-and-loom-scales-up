STOCK = 150
CHECKOUTS = 190
DECLINE_EVERY = 31
RESTART_AT = 97
FIRST_ORDER = 6000
ARRIVE_EVERY = 2
COORDINATOR_DOWN = 90
GIVE_UP_AFTER = 30


def declined(n):
    return n % DECLINE_EVERY == 0


def row(label, value, note=""):
    print(f"  {label:<34}{value:>5}{note}")


def charge_then_reserve(refund_on_error):
    stock, confirmed, cards_declined, refunds, charged_for_nothing = STOCK, 0, 0, 0, 0
    first_sold_out = None
    for n in range(1, CHECKOUTS + 1):
        if declined(n):
            cards_declined += 1
            continue
        if n == RESTART_AT:
            charged_for_nothing += 1
            continue
        if stock > 0:
            stock -= 1
            confirmed += 1
        elif refund_on_error:
            refunds += 1
        else:
            charged_for_nothing += 1
            first_sold_out = first_sold_out or FIRST_ORDER + n
    row("orders confirmed", confirmed)
    row("cards declined", cards_declined)
    row("refunds issued", refunds)
    row("charged for nothing", charged_for_nothing, "   <- money taken, no mug" if charged_for_nothing else "")
    if not refund_on_error:
        row("first sold-out order charged", first_sold_out)


def two_phase_commit():
    stock, confirmed, waited, gave_up, longest = STOCK, 0, 0, 0, 0
    lock_released_at = None
    for n in range(1, CHECKOUTS + 1):
        now = n * ARRIVE_EVERY
        if lock_released_at is not None and now < lock_released_at:
            wait = lock_released_at - now
            if wait > GIVE_UP_AFTER:
                gave_up += 1
                continue
            waited += 1
            longest = max(longest, wait)
        votes_yes = stock > 0 and not declined(n)
        if not votes_yes:
            continue
        stock -= 1
        if n == RESTART_AT:
            lock_released_at = now + COORDINATOR_DOWN
        confirmed += 1
    row("orders confirmed", confirmed)
    row("charged for nothing", 0)
    row("mug stock row locked (seconds)", COORDINATOR_DOWN, "   <- in doubt, coordinator down")
    row("checkouts that waited", waited, f"   (longest {longest} s)")
    row("shoppers who gave up after 30 s", gave_up, "   <- stuck at the spinner")


STEPS = ["create order", "reserve stock", "authorize payment", "confirm order", "capture payment"]
UNDO = {"create order": "cancel order", "reserve stock": "release stock", "authorize payment": "void authorization"}
PIVOT = "confirm order"


class Shop:
    def __init__(self):
        self.stock = STOCK
        self.held = {}
        self.authorized = {}
        self.captured = set()
        self.status = {}

    def do(self, order, step, n):
        if step == "create order":
            self.status[order] = "pending"
        elif step == "reserve stock":
            if self.stock == 0:
                return "sold out"
            self.stock -= 1
            self.held[order] = 1
        elif step == "authorize payment":
            if declined(n):
                return "declined"
            self.authorized[order] = True
        elif step == "confirm order":
            self.status[order] = "confirmed"
        elif step == "capture payment":
            self.captured.add(order)
        return "ok"

    def undo(self, order, step):
        if step == "reserve stock":
            self.stock += self.held.pop(order)
        elif step == "authorize payment":
            self.authorized.pop(order)
        elif step == "create order":
            self.status[order] = "cancelled"


def run_saga(shop, log, n, start=0, trace=None, crash_after=None):
    order = FIRST_ORDER + n
    for i in range(start, len(STEPS)):
        step = STEPS[i]
        result = shop.do(order, step, n)
        log.append((order, step, result))
        if trace is not None:
            trace.append(f"    {step:<22}{result}")
        if result != "ok":
            for done in reversed(STEPS[:i]):
                shop.undo(order, done)
                log.append((order, "undo " + done, "ok"))
                if trace is not None:
                    trace.append(f"    undo: {UNDO[done]:<16}ok")
            log.append((order, "end", "compensated"))
            return "sold out" if result == "sold out" else "declined"
        if step == crash_after:
            if trace is not None:
                trace.append("    -- storefront restarts --")
            return "crashed"
    log.append((order, "end", "done"))
    return "confirmed"


def recover(shop, log, n, trace):
    order = FIRST_ORDER + n
    records = [r for r in log if r[0] == order]
    if records[-1][1] == "end":
        return 0
    last_done = max(STEPS.index(step) for _, step, result in records if step in STEPS and result == "ok")
    resume = STEPS[last_done + 1]
    forward = STEPS.index(resume) <= STEPS.index(PIVOT) and all(r[2] == "ok" for r in records)
    trace.append(f"    recovery reads the saga log: resume at \"{resume}\"" if forward else "    recovery: compensate")
    run_saga(shop, log, n, start=last_done + 1, trace=trace)
    return 1


def saga():
    shop, log = Shop(), []
    outcomes = {"confirmed": 0, "sold out": 0, "declined": 0}
    traces = {}
    first_sold_out, recovered = None, 0
    for n in range(1, CHECKOUTS + 1):
        trace = []
        outcome = run_saga(shop, log, n, trace=trace, crash_after="authorize payment" if n == RESTART_AT else None)
        if outcome == "crashed":
            recovered += recover(shop, log, n, trace)
            outcome = "confirmed"
        outcomes[outcome] += 1
        if outcome == "sold out" and first_sold_out is None:
            first_sold_out = n
            traces[n] = ("sold out", trace)
        if n == DECLINE_EVERY or n == RESTART_AT:
            traces[n] = ("card declined" if n == DECLINE_EVERY else "storefront restarts mid-saga", trace)
    charged_for_nothing = sum(1 for o in shop.captured if shop.status[o] != "confirmed")
    stock_leaked = sum(1 for o in shop.held if shop.status[o] != "confirmed")
    for n in sorted(traces):
        why, lines = traces[n]
        print(f"  trace, order {FIRST_ORDER + n} ({why}):")
        print("\n".join(lines))
    row("orders confirmed", outcomes["confirmed"])
    row("turned away sold out, not charged", outcomes["sold out"])
    row("declined, stock released", outcomes["declined"])
    row("sagas finished from the log", recovered)
    row("charged for nothing", charged_for_nothing)
    row("stock held with no order", stock_leaked)


if __name__ == "__main__":
    print(f"Mug pair restock: {STOCK} in stock, {CHECKOUTS} checkouts, every {DECLINE_EVERY}st card declined,")
    print(f"a storefront server restarts during checkout {RESTART_AT}\n")
    print("1. charge, then reserve (no undo)")
    charge_then_reserve(refund_on_error=False)
    print("\n2. charge, then reserve, refund in the same request")
    charge_then_reserve(refund_on_error=True)
    print("\n3. two-phase commit; the coordinator crashes after everyone votes yes")
    two_phase_commit()
    print("\n4. saga: create, reserve, authorize, confirm, capture; undo from a saga log")
    saga()
