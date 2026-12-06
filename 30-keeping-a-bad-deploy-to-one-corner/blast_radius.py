CHECKOUTS_PER_MINUTE = 400
PERSON_NOTICES_AFTER = 22
CHECK_NEEDS_FAILURES = 5
EVERYONE = 10000
CELLS = 4
ONE_CELL = EVERYONE // CELLS
BAKE_MINUTES = 10
A_DAY = 1440
STAGES = (5, 25, 50, 100)

SERVERS = 12
RESTART_SECONDS = 60
SECONDS = 120
SEED = 3007


def lcg(seed):
    x = seed
    while True:
        x = (x * 6364136223846793005 + 1442695040888963407) & 0xFFFFFFFFFFFFFFFF
        yield x >> 33


def everywhere_at_once():
    return [(EVERYONE, A_DAY)]


def in_stages(reach):
    return [(reach * percent // 100, A_DAY if percent == 100 else BAKE_MINUTES) for percent in STAGES]


def one_cell_a_day():
    return [(ONE_CELL * (cell + 1), A_DAY) for cell in range(CELLS)]


def exposed_at(minute, plan):
    for share, lasts in plan:
        if minute < lasts:
            return share
        minute -= lasts
    return plan[-1][0]


def percent(share):
    whole, rest = divmod(share, 100)
    return f"{whole}%" if rest == 0 else f"{whole}.{rest // 10}%"


def roll_out(plan, check_works):
    failed = most = 0
    for minute in range(PERSON_NOTICES_AFTER):
        share = exposed_at(minute, plan)
        most = max(most, share)
        failed += CHECKOUTS_PER_MINUTE * share // EVERYONE
        if check_works and failed >= CHECK_NEEDS_FAILURES:
            return failed, minute + 1, most
    return failed, PERSON_NOTICES_AFTER, most


def bad_change():
    print(f"A change that breaks every checkout it reaches. {CHECKOUTS_PER_MINUTE} checkouts a minute")
    print("                                           the check catches it      the check misses it; a person"
          f" notices after {PERSON_NOTICES_AFTER} min")
    print("  how the change goes out                  failed   stopped after    failed   most customers it reached")
    plans = (("everywhere at once", everywhere_at_once()),
             ("in stages: 5%, 25%, 50%, 100%", in_stages(EVERYONE)),
             ("one cell of four, then wait a day", one_cell_a_day()),
             ("one cell, in stages inside the cell", in_stages(ONE_CELL)))
    for label, plan in plans:
        caught, minutes, _ = roll_out(plan, check_works=True)
        missed, _, most = roll_out(plan, check_works=False)
        print(f"  {label:<38}{caught:>9}   {minutes:>4} min    {missed:>9}   {percent(most):>8}")
    print()


def poison_customer(servers_it_can_reach):
    numbers = lcg(SEED)
    down_until = [0] * SERVERS
    seconds_all_down = 0
    for second in range(SECONDS):
        up = [s for s in range(servers_it_can_reach) if down_until[s] <= second]
        if up:
            down_until[up[next(numbers) % len(up)]] = second + RESTART_SECONDS
        else:
            seconds_all_down += 1
    untouched = SERVERS - servers_it_can_reach
    return seconds_all_down, untouched * 100 // SERVERS


def bad_customer():
    print(f"One customer whose requests crash the server that handles them. {SERVERS} servers,"
          f" a crashed one takes {RESTART_SECONDS} s to come back")
    print("                                           seconds all its servers were down   customers never affected")
    for label, reach in (("one pool: any server takes any customer", SERVERS),
                         ("four cells of three servers", SERVERS // CELLS)):
        all_down, untouched = poison_customer(reach)
        print(f"  {label:<38}{all_down:>22} of {SECONDS}{untouched:>24}%")


if __name__ == "__main__":
    bad_change()
    bad_customer()
