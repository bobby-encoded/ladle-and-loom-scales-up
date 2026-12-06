SECONDS = 60
PAGES_PER_TICK = 6
CHECKOUT_EVERY = 2
RENDER, PAYMENT = 1, 3
RECS_FAST, RECS_SLOW = 1, 50
SLOW_FROM, SLOW_UNTIL = 100, 400
GIVE_UP = 100
RECS_TIMEOUT = 10
TRIP_AFTER, OPEN_FOR = 5, 50


def recs_latency(tick):
    return RECS_SLOW if SLOW_FROM <= tick < SLOW_UNTIL else RECS_FAST


class Breaker:

    def __init__(self):
        self.state, self.failures, self.open_until, self.trial_out = "closed", 0, 0, False
        self.trips = 0

    def allow(self, tick):
        if self.state == "open" and tick >= self.open_until:
            self.state = "half-open"
        if self.state == "closed":
            return True
        if self.state == "half-open" and not self.trial_out:
            self.trial_out = True
            return True
        return False

    def record(self, ok, tick):
        if ok:
            self.state, self.failures, self.trial_out = "closed", 0, False
            return
        self.failures += 1
        if self.state == "half-open" or self.failures >= TRIP_AFTER:
            if self.state != "open":
                self.trips += 1
            self.state, self.open_until, self.trial_out = "open", tick + OPEN_FOR, False


def simulate(setup):
    bulkhead = setup >= 3
    timeout = RECS_TIMEOUT if setup >= 2 else None
    breaker = Breaker() if setup == 4 else None
    pools = {"pages": 30, "checkout": 10} if bulkhead else {"shared": 40}
    free = dict(pools)
    queues = {name: [] for name in pools}
    running = []
    outcomes = []
    stats = {kind: {"done": 0, "lost": 0, "slowest": 0} for kind in ("pages", "checkout")}
    recs_calls = no_widget = 0
    tick = 0
    while tick < SECONDS * 10 or running or any(queues.values()):
        for _, pool in [r for r in running if r[0] == tick]:
            free[pool] += 1
        running = [r for r in running if r[0] != tick]
        if breaker:
            for _, ok in [o for o in outcomes if o[0] == tick]:
                breaker.record(ok, tick)
            outcomes = [o for o in outcomes if o[0] != tick]

        if tick < SECONDS * 10:
            pool = "pages" if bulkhead else "shared"
            queues[pool] += [("pages", tick)] * PAGES_PER_TICK
            if tick % CHECKOUT_EVERY == 0:
                queues["checkout" if bulkhead else "shared"].append(("checkout", tick))

        for name, queue in queues.items():
            while queue and tick - queue[0][1] >= GIVE_UP:
                stats[queue.pop(0)[0]]["lost"] += 1
            while queue and free[name] > 0:
                kind, arrived = queue.pop(0)
                free[name] -= 1
                work = RENDER if kind == "pages" else PAYMENT
                if breaker is None or breaker.allow(tick):
                    recs_calls += 1
                    latency = recs_latency(tick)
                    wait = latency if timeout is None else min(latency, timeout)
                    outcomes.append((tick + wait, latency <= wait))
                    work += wait
                else:
                    no_widget += 1
                running.append((tick + work, name))
                stats[kind]["done"] += 1
                stats[kind]["slowest"] = max(stats[kind]["slowest"], tick + work - arrived)
        tick += 1
    trips = breaker.trips if breaker else 0
    return stats, recs_calls, no_widget, trips


TITLES = {
    1: "1. one pool of 40 workers, no timeout",
    2: "2. one pool of 40 workers, 1 s timeout",
    3: "3. bulkhead (30 pages + 10 checkout), 1 s timeout",
    4: "4. bulkhead + 1 s timeout + circuit breaker",
}

if __name__ == "__main__":
    print(f"One minute: {PAGES_PER_TICK * 10} product pages and {10 // CHECKOUT_EVERY} checkout steps a second; "
          f"recommendations take {RECS_SLOW / 10:.0f} s from {SLOW_FROM // 10} s to {SLOW_UNTIL // 10} s\n")
    for setup in (1, 2, 3, 4):
        stats, recs_calls, no_widget, trips = simulate(setup)
        print(TITLES[setup])
        for kind, label in (("checkout", "checkout"), ("pages", "pages   ")):
            s = stats[kind]
            print(f"  {label}  done {s['done']:>5,}   lost {s['lost']:>5,}   slowest {s['slowest'] / 10:>5.1f} s")
        print(f"  calls to recommendations {recs_calls:,}   shown without the widget {no_widget:,}"
              f"   breaker opened {trips}\n")
