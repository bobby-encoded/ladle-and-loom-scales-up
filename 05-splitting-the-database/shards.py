SHARDS = 4
CAPACITY = 1_200
SMALL_MAKERS, SMALL_SKUS = 2_999, 50
MILL, MILL_SKUS = "maker-0000", 64_000


def fnv1a(text):
    h = 0x811C9DC5
    for byte in text.encode():
        h = ((h ^ byte) * 0x01000193) & 0xFFFFFFFF
    return h


def makers():
    yield MILL, MILL_SKUS
    for i in range(1, SMALL_MAKERS + 1):
        yield f"maker-{i:04d}", SMALL_SKUS


def spread(strategy):
    load = {}
    for maker, skus in makers():
        if strategy == "maker":
            shard = fnv1a(maker) % SHARDS
            load[shard] = load.get(shard, 0) + skus
        elif strategy == "maker+sku":
            for sku in range(skus):
                shard = fnv1a(f"{maker}:{sku}") % SHARDS
                load[shard] = load.get(shard, 0) + 1
        else:
            shard = "mill" if maker == MILL else fnv1a(maker) % SHARDS
            load[shard] = load.get(shard, 0) + skus
    return {k: v / 60 for k, v in sorted(load.items(), key=lambda kv: str(kv[0]))}


def report(title, strategy, shards_for_one_maker):
    load = spread(strategy)
    busiest = max(load.values())
    average = sum(load.values()) / len(load)
    print(title)
    for shard, rate in load.items():
        flag = "   <- over capacity" if rate > CAPACITY else ""
        print(f"  shard {str(shard):<5}{rate:>9,.0f} writes/s{flag}")
    print(f"  busiest / average: {busiest / average:.2f}   shards for one maker's stock page: {shards_for_one_maker}\n")


if __name__ == "__main__":
    total = (MILL_SKUS + SMALL_MAKERS * SMALL_SKUS) / 60
    print(f"Ladle & Loom Market: {total:,.0f} writes/s in total; one shard handles {CAPACITY:,}\n")
    report("1. shard by maker", "maker", 1)
    report("2. shard by maker + product", "maker+sku", SHARDS)
    report("3. shard by maker, the mill on its own shard", "maker, mill alone", 1)
