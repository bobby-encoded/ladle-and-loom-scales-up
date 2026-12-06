PRICES_CENTS = (6450, 11900, 2400, 1800, 3200, 24900)
EVENTS = 1000
PRODUCER_DEPLOY_FROM, PRODUCER_DEPLOY_TO = 400, 450
READER_DEPLOYED_AT = {"email": 430, "shipping": 470, "reporting": 520}
REBUILD_AT = 600
OLD_FIELD_REMOVED_AT = 800
SEED = 3106
OLD, NEW = "total_cents", "amount_cents"


def lcg(seed):
    x = seed
    while True:
        x = (x * 6364136223846793005 + 1442695040888963407) & 0xFFFFFFFFFFFFFFFF
        yield x >> 33


def order_totals():
    numbers = lcg(SEED)
    return [PRICES_CENTS[next(numbers) % len(PRICES_CENTS)] * (1 + next(numbers) % 2) for _ in range(EVENTS)]


def money(cents):
    return f"${cents // 100:,}.{cents % 100:02d}"


def new_producer_wrote(tick):
    if tick < PRODUCER_DEPLOY_FROM:
        return False
    return tick >= PRODUCER_DEPLOY_TO or tick % 2 == 0


def renamed_in_one_step(tick, total):
    return {"order_id": 7001 + tick, NEW if new_producer_wrote(tick) else OLD: total}


def expand_then_contract(tick, total):
    event = {"order_id": 7001 + tick}
    if tick < OLD_FIELD_REMOVED_AT:
        event[OLD] = total
    if new_producer_wrote(tick):
        event[NEW] = total
    return event


def old_reader(event):
    return event.get(OLD)


def new_reader_strict(event):
    return event.get(NEW)


def new_reader_with_fallback(event):
    return event.get(NEW, event.get(OLD))


def live(events, new_reader):
    unreadable = {name: 0 for name in READER_DEPLOYED_AT}
    for tick, event in enumerate(events):
        for name, deployed_at in READER_DEPLOYED_AT.items():
            reader = new_reader if tick >= deployed_at else old_reader
            if reader(event) is None:
                unreadable[name] += 1
    return unreadable


def rebuild(events, new_reader, totals):
    replayed = events[:REBUILD_AT]
    seen = [new_reader(event) for event in replayed]
    missing = sum(total for total, amount in zip(totals, seen) if amount is None)
    return sum(1 for amount in seen if amount is None), missing


def run(title, shape, new_reader, totals):
    events = [shape(tick, total) for tick, total in enumerate(totals)]
    unreadable = live(events, new_reader)
    zeroes, missing = rebuild(events, new_reader, totals)
    print(title)
    print(f"  email: events it could not read (dead-lettered)        {unreadable['email']:>4}")
    print(f"  shipping: events it could not read (dead-lettered)     {unreadable['shipping']:>4}")
    print(f"  reporting: orders counted as $0.00, no error raised    {unreadable['reporting']:>4}")
    print(f"  reporting, rebuilt from the log at event {REBUILD_AT}: orders counted as $0.00  {zeroes:>4}"
          f"   ({money(missing)} missing)\n")


def compatibility(before, after, contracts):
    removed = sorted(before - after)
    broken = sorted(name for name, needs in contracts.items() if needs & set(removed))
    if broken:
        return f"BREAKING    removes {', '.join(removed)}, still read by {', '.join(broken)}"
    if removed:
        return f"compatible  removes {', '.join(removed)}, which no consumer reads any more"
    return f"compatible  adds {', '.join(sorted(after - before))}"


def the_check():
    v1 = {"order_id", OLD}
    both = {"order_id", OLD, NEW}
    v2 = {"order_id", NEW}
    reading_old = {name: {"order_id", OLD} for name in READER_DEPLOYED_AT}
    reading_new = {name: {"order_id", NEW} for name in READER_DEPLOYED_AT}
    print("The compatibility check, run in the build before anything is deployed")
    steps = (("rename in one step", v1, v2, reading_old),
             (f"step 1: add {NEW}", v1, both, reading_old),
             (f"step 3, too early: remove {OLD}", both, v2, reading_old),
             (f"step 3, after the readers have moved", both, v2, reading_new))
    for label, before, after, contracts in steps:
        print(f"  {label:<40}{compatibility(before, after, contracts)}")


if __name__ == "__main__":
    totals = order_totals()
    print(f"Ladle & Loom order events: {EVENTS} orders. The field {OLD} is being renamed to {NEW}.")
    print(f"The producer's deploy rolls out over events {PRODUCER_DEPLOY_FROM} to {PRODUCER_DEPLOY_TO - 1};"
          f" the three consumers deploy at events"
          f" {', '.join(str(t) for t in READER_DEPLOYED_AT.values())}\n")
    run("1. rename in one step, and deploy everything \"at the same time\"", renamed_in_one_step, new_reader_strict, totals)
    run(f"2. add the new field, move the readers, remove the old field at event {OLD_FIELD_REMOVED_AT}",
        expand_then_contract, new_reader_with_fallback, totals)
    the_check()
