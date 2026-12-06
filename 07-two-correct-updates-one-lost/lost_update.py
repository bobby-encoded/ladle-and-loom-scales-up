START, DELIVERY, WRITE_OFF = 40, +30, -12
EXPECTED = START + DELIVERY + WRITE_OFF


class Stock:

    def __init__(self):
        self.qty, self.version = START, 7
        self.locked_by = None
        self.waiting = []


def sums(base, delta):
    return f"{base} {'+' if delta > 0 else '-'} {abs(delta)}"


def log(who, what):
    print(f"  {who:<8} {what}")


def finish(row, note_if_wrong):
    if row.qty == EXPECTED:
        print(f"  final: {row.qty}   expected: {EXPECTED}   ok\n")
    else:
        print(f"  final: {row.qty}   expected: {EXPECTED}   LOST UPDATE: {note_if_wrong}\n")


def read_modify_write():
    print("1. read, change in the app, write back (inside BEGIN ... COMMIT, READ COMMITTED)")
    row = Stock()
    owner_saw = row.qty;   log("owner", f"SELECT qty              -> {owner_saw}")
    support_saw = row.qty; log("support", f"SELECT qty              -> {support_saw}")
    row.qty = support_saw + WRITE_OFF; log("support", f"UPDATE SET qty = {row.qty}     ({sums(support_saw, WRITE_OFF)})   COMMIT")
    row.qty = owner_saw + DELIVERY;    log("owner", f"UPDATE SET qty = {row.qty}     ({sums(owner_saw, DELIVERY)})   COMMIT")
    finish(row, f"the write-off vanished; {row.qty - EXPECTED} throws that don't exist are for sale")


def atomic_update():
    print("2. atomic update: let the database do the arithmetic")
    row = Stock()
    row.locked_by = "owner"; row.qty += DELIVERY
    log("owner", f"UPDATE SET qty = qty + 30  -> {row.qty}   (row locked)")
    row.waiting.append("support"); log("support", "UPDATE SET qty = qty - 12  ... waits for the row lock")
    row.locked_by = None; log("owner", "COMMIT")
    row.locked_by = row.waiting.pop(0); row.qty += WRITE_OFF
    log("support", f"(lock granted) qty = {sums(row.qty - WRITE_OFF, WRITE_OFF)} -> {row.qty}   COMMIT")
    row.locked_by = None
    finish(row, "")


def select_for_update():
    print("3. SELECT ... FOR UPDATE: lock the row while you decide")
    row = Stock()
    row.locked_by = "owner"; owner_saw = row.qty
    log("owner", f"SELECT qty FOR UPDATE   -> {owner_saw}   (row locked)")
    row.waiting.append("support"); log("support", "SELECT qty FOR UPDATE   ... waits for the row lock")
    row.qty = owner_saw + DELIVERY; log("owner", f"UPDATE SET qty = {row.qty}     ({sums(owner_saw, DELIVERY)})   COMMIT")
    row.locked_by = None
    row.locked_by = row.waiting.pop(0); support_saw = row.qty
    log("support", f"(lock granted)          -> {support_saw}")
    row.qty = support_saw + WRITE_OFF; log("support", f"UPDATE SET qty = {row.qty}     ({sums(support_saw, WRITE_OFF)})   COMMIT")
    row.locked_by = None
    finish(row, "")


def version_column():
    print("4. version column: write only if nobody changed the row since you read it")
    row = Stock()

    def update_if_unchanged(who, read_qty, delta, read_version):
        new_qty, sum_text = read_qty + delta, sums(read_qty, delta)
        if row.version == read_version:
            row.qty, row.version = new_qty, row.version + 1
            log(who, f"UPDATE qty = {new_qty} WHERE version = {read_version}   ({sum_text})  -> 1 row, now version {row.version}")
            return True
        log(who, f"UPDATE qty = {new_qty} WHERE version = {read_version}   ({sum_text})  -> 0 rows: changed, read again")
        return False

    owner_qty, owner_version = row.qty, row.version
    log("owner", f"SELECT qty, version     -> {owner_qty}, v{owner_version}")
    support_qty, support_version = row.qty, row.version
    log("support", f"SELECT qty, version     -> {support_qty}, v{support_version}")
    update_if_unchanged("support", support_qty, WRITE_OFF, support_version)
    if not update_if_unchanged("owner", owner_qty, DELIVERY, owner_version):
        owner_qty, owner_version = row.qty, row.version
        log("owner", f"SELECT qty, version     -> {owner_qty}, v{owner_version}")
        update_if_unchanged("owner", owner_qty, DELIVERY, owner_version)
    finish(row, "")


def repeatable_read():
    print("5. Postgres REPEATABLE READ: the stale write is refused, and the app retries")
    row = Stock()
    owner_qty, owner_snapshot = row.qty, row.version
    log("owner", f"BEGIN ISOLATION LEVEL REPEATABLE READ; SELECT qty -> {owner_qty}")
    support_qty = row.qty
    log("support", f"BEGIN ISOLATION LEVEL REPEATABLE READ; SELECT qty -> {support_qty}")
    row.qty, row.version = support_qty + WRITE_OFF, row.version + 1
    log("support", f"UPDATE SET qty = {row.qty}     ({sums(support_qty, WRITE_OFF)})   COMMIT")
    if row.version != owner_snapshot:
        log("owner", f"UPDATE SET qty = {owner_qty + DELIVERY}     -> ERROR 40001, could not serialize; ROLLBACK")
        owner_qty = row.qty
        log("owner", f"retry: BEGIN ...; SELECT qty -> {owner_qty}")
    row.qty, row.version = owner_qty + DELIVERY, row.version + 1
    log("owner", f"UPDATE SET qty = {row.qty}     ({sums(owner_qty, DELIVERY)})   COMMIT")
    finish(row, "")


if __name__ == "__main__":
    print(f"LL-LINEN-THROW: {START} in stock. The owner adds {DELIVERY} (a delivery); "
          f"support writes off {-WRITE_OFF} (damaged).")
    print(f"Done one after the other, the answer is {EXPECTED}.\n")
    read_modify_write()
    atomic_update()
    select_for_update()
    version_column()
    repeatable_read()
