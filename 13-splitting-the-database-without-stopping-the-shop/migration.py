from dataclasses import dataclass

SKUS = ("LL-POUR-SET", "LL-LINEN-THROW", "LL-OAK-LADLE", "LL-TEA-TOWELS", "LL-MUG-PAIR", "LL-LINEN-DUVET-Q")
OPENING_QTY = 500
WRITES = 1200
MOVE_STARTS = 300
COPY_TAKES = 40
SWITCH_AT = 900
COMPARE_EVERY = 20
FIX_TAKES = 60
FLIP_PAUSE = 2
SEED = 1307
NETWORK_SEED = 4471
NETWORK_FAILS_PER_100 = 2


@dataclass(frozen=True)
class Write:
    tick: int
    sku: str
    kind: str
    units: int


def lcg(seed):
    x = seed
    while True:
        x = (x * 6364136223846793005 + 1442695040888963407) & 0xFFFFFFFFFFFFFFFF
        yield x >> 33


def the_day():
    numbers = lcg(SEED)
    writes = []
    for tick in range(WRITES):
        sku = SKUS[next(numbers) % len(SKUS)]
        roll, size = next(numbers) % 100, next(numbers)
        if roll < 80:
            writes.append(Write(tick, sku, "reserve", 1))
        elif roll < 95:
            writes.append(Write(tick, sku, "restock", 5 + size % 20))
        else:
            writes.append(Write(tick, sku, "write_off", 1 + size % 3))
    return writes


def network_drops():
    numbers = lcg(NETWORK_SEED)
    return [next(numbers) % 100 < NETWORK_FAILS_PER_100 for _ in range(WRITES)]


def opening_stock():
    return {sku: OPENING_QTY for sku in SKUS}


def old_code(stock, write):
    stock[write.sku] += write.units if write.kind == "restock" else -write.units


def new_service_v1(stock, write):
    stock[write.sku] += -write.units if write.kind == "reserve" else write.units


new_service_v2 = old_code


def wrong_skus(stock, truth):
    return [sku for sku in SKUS if stock[sku] != truth[sku]]


def units_off(stock, truth):
    return sum(abs(stock[sku] - truth[sku]) for sku in SKUS)


def big_bang(writes):
    old, new, truth = opening_stock(), None, opening_stock()
    refused = only_in_new = 0
    for write in writes[:SWITCH_AT]:
        if write.tick < MOVE_STARTS:
            old_code(old, write)
            old_code(truth, write)
        elif write.tick < MOVE_STARTS + COPY_TAKES:
            refused += 1
        else:
            new = new or dict(old)
            new_service_v1(new, write)
            old_code(truth, write)
            only_in_new += 1
    print("1. big bang: close the shop, copy the table, open on the new service")
    print(f"  writes refused while the shop was closed        {refused:>4}")
    print(f"  mismatches found before customers were on it    {0:>4}")
    print(f"  SKUs with a wrong count when someone noticed    {len(wrong_skus(new, truth)):>4}   ({units_off(new, truth)} units off)")
    print(f"  writes a rollback would lose                    {only_in_new:>4}\n")


def dual_write(writes, drops):
    old, new = opening_stock(), None
    dropped = 0
    for write in writes[:SWITCH_AT]:
        old_code(old, write)
        if write.tick < MOVE_STARTS:
            continue
        new = new or dict(old)
        if drops[write.tick]:
            dropped += 1
        else:
            new_service_v1(new, write)
    print("2. dual write: the app writes to the old table, then to the new service")
    print(f"  writes refused while the shop was closed        {0:>4}")
    print(f"  second writes that never arrived                {dropped:>4}")
    print(f"  mismatches found before customers were on it    {0:>4}   (nobody compared)")
    print(f"  SKUs with a wrong count at the switch           {len(wrong_skus(new, old)):>4}   ({units_off(new, old)} units off)")
    print(f"  writes a rollback would lose                    {0:>4}   (until the old table stops being written)\n")


def parallel_run_then_flip(writes, drops):
    old, new = opening_stock(), None
    service, fix_due, found_at, retried, delayed = new_service_v1, None, [], 0, 0
    for write in writes:
        if write.tick == MOVE_STARTS:
            new = dict(old)
        if fix_due == write.tick:
            service = new_service_v2
            new = dict(old)
        if SWITCH_AT <= write.tick < SWITCH_AT + FLIP_PAUSE:
            delayed += 1
        old_code(old, write)
        if new is None:
            continue
        retried += drops[write.tick]
        service(new, write)
        if write.tick < SWITCH_AT and write.tick % COMPARE_EVERY == 0 and wrong_skus(new, old):
            found_at.append(write.tick)
            fix_due = fix_due or write.tick + FIX_TAKES
    clean_for = SWITCH_AT - 1 - found_at[-1]
    print("3. parallel run: the new service replays every write from a log; compare, fix, then flip")
    print(f"  writes refused while the shop was closed        {0:>4}")
    print(f"  writes the replay had to retry                  {retried:>4}   (all applied, in order)")
    print(f"  mismatches found before customers were on it    {len(found_at):>4}   (first at write {found_at[0]},"
          f" fixed by write {found_at[0] + FIX_TAKES})")
    print(f"  clean compares in a row before the flip         {clean_for // COMPARE_EVERY:>4}")
    print(f"  writes held during the flip, then applied       {delayed:>4}")
    print(f"  SKUs with a wrong count at the end              {len(wrong_skus(new, old)):>4}")
    print(f"  writes a rollback would lose                    {0:>4}   (the old table is kept in step for a week)")


if __name__ == "__main__":
    day, drops = the_day(), network_drops()
    write_offs = sum(1 for w in day if w.kind == "write_off")
    print(f"Ladle & Loom stock table: {len(SKUS)} SKUs, {WRITES} writes, the move starts at write {MOVE_STARTS}")
    print(f"The new stock service has a bug nobody knows about: it adds write-offs instead of subtracting them"
          f" ({write_offs} that day)\n")
    big_bang(day)
    dual_write(day, drops)
    parallel_run_then_flip(day, drops)
