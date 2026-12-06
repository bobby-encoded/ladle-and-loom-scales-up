from bisect import bisect_left

KEYS = [f"stock:maker-{m:04d}:{p}" for m in range(2_000) for p in range(50)]
LOOKUPS_PER_SECOND = 2_000
HIT_RATE = 0.95
DB_MISS_CAPACITY = 800
VIRTUAL_NODES = 160


def hash32(text):
    h = 0x811C9DC5
    for byte in text.encode():
        h = ((h ^ byte) * 0x01000193) & 0xFFFFFFFF
    h ^= h >> 16
    h = (h * 0x85EBCA6B) & 0xFFFFFFFF
    h ^= h >> 13
    h = (h * 0xC2B2AE35) & 0xFFFFFFFF
    h ^= h >> 16
    return h


def servers(n):
    return [f"cache-{i}" for i in range(1, n + 1)]


def mod_n(n):
    names = servers(n)
    return lambda key: names[hash32(key) % n]


def ring(n, points_per_server):
    points = sorted((hash32(f"{name}#{v}"), name) for name in servers(n) for v in range(points_per_server))
    hashes = [h for h, _ in points]

    def lookup(key):
        i = bisect_left(hashes, hash32(key)) % len(points)
        return points[i][1]

    return lookup


def report(title, before, after):
    moved, moved_to, per_server = 0, {}, {name: 0 for name in servers(4)}
    for key in KEYS:
        old, new = before(key), after(key)
        per_server[new] += 1
        if old != new:
            moved += 1
            moved_to[new] = moved_to.get(new, 0) + 1
    still_hit = HIT_RATE * (len(KEYS) - moved) / len(KEYS)
    db_reads = LOOKUPS_PER_SECOND * (1 - still_hit)
    average = len(KEYS) / len(per_server)
    print(title)
    print(f"  keys moved: {moved:,} of {len(KEYS):,} ({moved / len(KEYS):.1%})   moved to: "
          + ", ".join(sorted(moved_to)))
    print("  keys per server: " + "  ".join(f"{name} {count:,}" for name, count in per_server.items()))
    print(f"  busiest / average: {max(per_server.values()) / average:.2f}")
    flag = "   <- over capacity" if db_reads > DB_MISS_CAPACITY else ""
    print(f"  hit rate right after: {still_hit:.0%}   database reads: {db_reads:,.0f}/s{flag}\n")


if __name__ == "__main__":
    print(f"Ladle & Loom cache: {len(KEYS):,} keys, adding cache-4 to three servers")
    print(f"Before: {HIT_RATE:.0%} hit rate, {LOOKUPS_PER_SECOND * (1 - HIT_RATE):,.0f} database reads/s; "
          f"the database answers {DB_MISS_CAPACITY:,}/s\n")
    report("1. hash mod N", mod_n(3), mod_n(4))
    report("2. hash ring, 1 point per server", ring(3, 1), ring(4, 1))
    report(f"3. hash ring, {VIRTUAL_NODES} virtual nodes per server", ring(3, VIRTUAL_NODES), ring(4, VIRTUAL_NODES))
