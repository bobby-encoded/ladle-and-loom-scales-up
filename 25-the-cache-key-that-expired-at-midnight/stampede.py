import heapq

START, ARRIVALS_END = -1_000, 10_000
PAGES_PER_2MS = 5
QUERY_WORK = 200_000
CHECKOUT_WORK = 20_000
CHECKOUT_AT = 500
CORES = 8
TTL = 60_000
EARLY_WINDOW = 500


class Database:

    def __init__(self, connections):
        self.connections = connections
        self.served = 0
        self.running = []
        self.line = []
        self.queries = 0
        self.next_id = 0

    def submit(self, job):
        job["id"] = self.next_id
        self.next_id += 1
        self.queries += 1
        if len(self.running) < self.connections:
            self._start(job)
        else:
            self.line.append(job)

    def _start(self, job):
        heapq.heappush(self.running, (self.served + job["work"], job["id"], job))

    def tick(self):
        if not self.running:
            return []
        self.served += min(1_000, CORES * 1_000 // len(self.running))
        done = []
        while self.running and self.running[0][0] <= self.served:
            done.append(heapq.heappop(self.running)[2])
        line_pos = 0
        while line_pos < len(self.line) and len(self.running) < self.connections:
            self._start(self.line[line_pos])
            line_pos += 1
        del self.line[:line_pos]
        return done

    def busy(self):
        return bool(self.running or self.line)


def pages_at(t):
    n = t - START
    return (PAGES_PER_2MS * (n + 1)) // 2 - (PAGES_PER_2MS * n) // 2


def simulate(strategy, connections=80):
    db = Database(connections)
    cache = {"expires": 0, "stale_until": 0}
    if strategy == "stale-while-revalidate":
        cache["stale_until"] = 5 * 60_000
    rebuild = None
    stats = {"pages": 0, "stale": 0, "slowest": 0, "checkout": None, "busy_until": 0}

    t = START
    while t < ARRIVALS_END or db.busy():
        if t < ARRIVALS_END:
            for _ in range(pages_at(t)):
                stats["pages"] += 1
                if t < cache["expires"]:
                    if strategy == "early refresh" and t >= cache["expires"] - EARLY_WINDOW and rebuild is None:
                        rebuild = {"kind": "banner", "work": QUERY_WORK, "waiting": []}
                        db.submit(rebuild)
                    continue
                if t < cache["stale_until"]:
                    stats["stale"] += 1
                    if rebuild is None:
                        rebuild = {"kind": "banner", "work": QUERY_WORK, "waiting": []}
                        db.submit(rebuild)
                    continue
                if strategy.startswith("no protection"):
                    db.submit({"kind": "banner", "work": QUERY_WORK, "waiting": [t]})
                elif rebuild is not None:
                    rebuild["waiting"].append(t)
                else:
                    rebuild = {"kind": "banner", "work": QUERY_WORK, "waiting": [t]}
                    db.submit(rebuild)

        if t == CHECKOUT_AT:
            db.submit({"kind": "checkout", "work": CHECKOUT_WORK, "waiting": [t]})

        for job in db.tick():
            finished = t + 1
            stats["busy_until"] = finished
            for arrived in job["waiting"]:
                if job["kind"] == "checkout":
                    stats["checkout"] = finished - arrived
                else:
                    stats["slowest"] = max(stats["slowest"], finished - arrived)
            if job["kind"] == "banner":
                cache["expires"] = finished + TTL
                if strategy == "stale-while-revalidate":
                    cache["stale_until"] = cache["expires"] + 5 * 60_000
                if job is rebuild:
                    rebuild = None
        t += 1
    stats["queries"] = db.queries - 1
    return stats


def report(title, strategy, connections=80):
    s = simulate(strategy, connections)
    print(title)
    print(f"  pages rendered             {s['pages']:>9,}")
    print(f"  banner queries run         {s['queries']:>9,}")
    print(f"  pages given the old banner {s['stale']:>9,}")
    print(f"  slowest page waited        {s['slowest']:>9,} ms")
    print(f"  checkout query took        {s['checkout']:>9,} ms")
    print(f"  database busy until        {s['busy_until']:>9,} ms after midnight\n")


if __name__ == "__main__":
    print("Winter Market, midnight: the banner key expires; 2,500 pages a second; 80 connections, 8 cores\n")
    report("1. no protection (the incident)", "no protection")
    report("2. no protection, 400 connections (the first thing we tried)", "no protection, more connections", 400)
    report("3. single-flight", "single-flight")
    report("4. stale-while-revalidate", "stale-while-revalidate")
    report("5. early refresh", "early refresh")
