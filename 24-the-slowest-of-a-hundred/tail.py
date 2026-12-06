PAGES = 10_000
SLOW_PAGE_MS = 300
HEDGE_AFTER_MS = 50


class Lcg:
    def __init__(self, seed):
        self.state = seed

    def next(self):
        self.state = (self.state * 1664525 + 1013904223) & 0xFFFFFFFF
        return self.state >> 8


def call_latency(rng):
    if rng.next() % 100 == 0:
        return 400 + rng.next() % 601
    return 10 + rng.next() % 21


def hedged_latency(rng):
    first = call_latency(rng)
    if first <= HEDGE_AFTER_MS:
        return first, 0
    second = HEDGE_AFTER_MS + call_latency(rng)
    return min(first, second), 1


def percentile(sorted_values, per_mille):
    rank = (per_mille * len(sorted_values) + 999) // 1000
    return sorted_values[rank - 1]


def pages(calls, hedge):
    rng = Lcg(2718)
    times, extra = [], 0
    for _ in range(PAGES):
        slowest = 0
        for _ in range(calls):
            if hedge:
                latency, sent = hedged_latency(rng)
                extra += sent
            else:
                latency = call_latency(rng)
            slowest = max(slowest, latency)
        times.append(slowest)
    times.sort()
    slow = sum(1 for t in times if t > SLOW_PAGE_MS)
    return times, slow, extra


def row(label, calls, hedge):
    times, slow, extra = pages(calls, hedge)
    expected = f"{100 * (1 - 0.99 ** calls):.1f}%" if not hedge else "-"
    print(f"  {label:<22}{calls:>5}{100 * slow / PAGES:>10.1f}%{expected:>10}"
          f"{percentile(times, 500):>8} ms{percentile(times, 900):>8} ms{percentile(times, 990):>8} ms"
          + (f"   +{100 * extra / (PAGES * calls):.1f}% calls" if hedge else ""))


if __name__ == "__main__":
    rng = Lcg(3141)
    single = sorted(call_latency(rng) for _ in range(100_000))
    average = sum(single) / len(single)
    print("One call, as each service's dashboard shows it (100,000 calls):")
    print(f"  average {average:.0f} ms   p50 {percentile(single, 500)} ms   p95 {percentile(single, 950)} ms"
          f"   p99 {percentile(single, 990)} ms   p99.9 {percentile(single, 999)} ms\n")

    print(f"The page waits for its slowest call ({PAGES:,} page loads; slow = over {SLOW_PAGE_MS} ms):")
    print(f"  {'':<22}{'calls':>5}{'slow pages':>11}{'1-0.99^n':>10}{'p50':>11}{'p90':>11}{'p99':>11}")
    for calls in (1, 10, 40, 100):
        row("waits for all", calls, hedge=False)
    row("hedged after 50 ms", 40, hedge=True)
