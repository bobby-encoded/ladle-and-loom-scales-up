import heapq
from collections import deque

STOCK = 200
DURATION = 120_000
BOT_ACCOUNTS, BOT_EVERY = 20, 50
PEOPLE, DOUBLE_CLICK_PCT = 1_000, 30
RETRY_AFTER, TRIES = 3_000, 3
LIMIT, WINDOW = 5, 10_000
BURST, REFILL_MS = 2, 2_000

_state = 2_718
def rand(n):
    global _state
    _state = (_state * 6364136223846793005 + 1442695040888963407) & 0xFFFFFFFFFFFFFFFF
    return (_state >> 33) % n


def make_traffic():
    global _state
    _state = 2_718
    events, seq = [], 0
    for b in range(BOT_ACCOUNTS):
        for t in range(b * 2, DURATION, BOT_EVERY):
            events.append((t, seq, f"bot-{b:02d}", "bot", 1)); seq += 1
    for p in range(PEOPLE):
        t = rand(DURATION)
        events.append((t, seq, f"person-{p:04d}", "person", 1)); seq += 1
        if rand(100) < DOUBLE_CLICK_PCT:
            events.append((t + 200, seq, f"person-{p:04d}", "person", 1)); seq += 1
    heapq.heapify(events)
    return events, seq


class FixedWindow:
    def __init__(self):
        self.counts = {}
    def allow(self, key, t):
        k = (key, t // WINDOW)
        self.counts[k] = self.counts.get(k, 0) + 1
        return self.counts[k] <= LIMIT


class SlidingWindow:
    def __init__(self):
        self.log = {}
    def allow(self, key, t):
        q = self.log.setdefault(key, deque())
        while q and q[0] <= t - WINDOW:
            q.popleft()
        if len(q) < LIMIT:
            q.append(t)
            return True
        return False


class TokenBucket:
    def __init__(self):
        self.buckets = {}
    def allow(self, key, t):
        units, last = self.buckets.get(key, (BURST * REFILL_MS, t))
        units = min(BURST * REFILL_MS, units + (t - last))
        if units >= REFILL_MS:
            self.buckets[key] = (units - REFILL_MS, t)
            return True
        self.buckets[key] = (units, t)
        return False


class NoLimit:
    def allow(self, key, t):
        return True


def most_in_one_second(times):
    best, left = 0, 0
    for right in range(len(times)):
        while times[right] - times[left] >= 1_000:
            left += 1
        best = max(best, right - left + 1)
    return best


def simulate(limiter, one_per_customer=False):
    events, seq = make_traffic()
    stock, bought = STOCK, {}
    stats = {"bot": 0, "person": 0, "refused": 0, "sold_out": None}
    let_through = {}
    while events:
        t, _, who, kind, attempt = heapq.heappop(events)
        if not limiter.allow(who, t):
            if kind == "person":
                stats["refused"] += 1
                if attempt < TRIES:
                    heapq.heappush(events, (t + RETRY_AFTER, seq, who, kind, attempt + 1)); seq += 1
            continue
        let_through.setdefault(who, []).append(t)
        if stock == 0:
            continue
        if kind == "person" and bought.get(who):
            continue
        if one_per_customer and bought.get(who):
            continue
        stock -= 1
        bought[who] = bought.get(who, 0) + 1
        stats[kind] += 1
        if stock == 0:
            stats["sold_out"] = t
    stats["burst"] = max(most_in_one_second(v) for k, v in let_through.items() if k.startswith("bot"))
    return stats


def edge_burst(limiter):
    return sum(limiter.allow("edge", t) for t in range(9_900, 10_100, 20))


def report(title, limiter, one_per_customer=False):
    s = simulate(limiter, one_per_customer)
    sold_out = f"{s['sold_out']:>7,} ms" if s["sold_out"] is not None else "    not sold out"
    print(title)
    print(f"  {f'throws to the bot ({BOT_ACCOUNTS} accounts)':<40}{s['bot']:>7,}")
    print(f"  throws to people                        {s['person']:>7,}")
    print(f"  people's requests refused by the limit  {s['refused']:>7,}")
    print(f"  most one bot account got through in 1 s {s['burst']:>7,}")
    print(f"  sold out after                       {sold_out}\n")


if __name__ == "__main__":
    print("A burst at the window edge: 10 requests from one account between 9,900 and 10,080 ms")
    print(f"  let through: fixed window {edge_burst(FixedWindow())}, sliding window {edge_burst(SlidingWindow())}, "
          f"token bucket {edge_burst(TokenBucket())}\n")
    print("Winter Market, 12:11 am: 200 linen throws; a bot on 20 accounts (400 requests/s) and 1,000 people\n")
    report("1. no limits (the incident)", NoLimit())
    report("2. fixed window: 5 per 10-second window, per account", FixedWindow())
    report("3. sliding window: 5 in any 10 seconds, per account", SlidingWindow())
    report("4. token bucket: burst 2, then 1 every 2 s, per account", TokenBucket())
    report("5. token bucket + one throw per customer (the fix)", TokenBucket(), one_per_customer=True)
