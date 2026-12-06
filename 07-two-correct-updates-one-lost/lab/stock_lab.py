# /// script
# requires-python = ">=3.15"
# dependencies = ["psycopg[binary]"]
# ///

import threading
import time

import psycopg
from psycopg import errors

DB = "postgresql://loom:local-lab-only@localhost:55607/shop"
START, DELIVERY, WRITE_OFF = 40, 30, -12
EXPECTED = START + DELIVERY + WRITE_OFF


def reset(admin):
    admin.execute("DROP TABLE IF EXISTS stock")
    admin.execute("CREATE TABLE stock (sku text PRIMARY KEY, qty int NOT NULL, version int NOT NULL)")
    admin.execute("INSERT INTO stock VALUES ('LL-LINEN-THROW', %s, 7)", (START,))


def qty(conn):
    return conn.execute("SELECT qty FROM stock WHERE sku = 'LL-LINEN-THROW'").fetchone()[0]


def finish(admin):
    final = qty(admin)
    verdict = "ok" if final == EXPECTED else "LOST UPDATE"
    print(f"  final: {final}   expected: {EXPECTED}   {verdict}\n")


def wait_behind_lock(work):
    thread = threading.Thread(target=work)
    thread.start()
    thread.join(timeout=1.0)
    print(f"  support  ... still waiting after 1 s: {thread.is_alive()}")
    return thread


def read_modify_write(owner, support, admin):
    print("1. read, change in the app, write back (BEGIN ... COMMIT, READ COMMITTED)")
    owner.execute("BEGIN"); support.execute("BEGIN")
    owner_saw, support_saw = qty(owner), qty(support)
    print(f"  owner    SELECT qty -> {owner_saw}\n  support  SELECT qty -> {support_saw}")
    support.execute("UPDATE stock SET qty = %s WHERE sku = 'LL-LINEN-THROW'", (support_saw + WRITE_OFF,))
    support.execute("COMMIT"); print(f"  support  UPDATE SET qty = {support_saw + WRITE_OFF}; COMMIT")
    owner.execute("UPDATE stock SET qty = %s WHERE sku = 'LL-LINEN-THROW'", (owner_saw + DELIVERY,))
    owner.execute("COMMIT"); print(f"  owner    UPDATE SET qty = {owner_saw + DELIVERY}; COMMIT")
    finish(admin)


def atomic_update(owner, support, admin):
    print("2. atomic update: SET qty = qty + delta")
    owner.execute("BEGIN")
    owner.execute("UPDATE stock SET qty = qty + %s WHERE sku = 'LL-LINEN-THROW'", (DELIVERY,))
    print(f"  owner    UPDATE SET qty = qty + {DELIVERY} (not committed yet)")

    def support_work():
        support.execute("UPDATE stock SET qty = qty + %s WHERE sku = 'LL-LINEN-THROW'", (WRITE_OFF,))

    print(f"  support  UPDATE SET qty = qty - {-WRITE_OFF}")
    thread = wait_behind_lock(support_work)
    owner.execute("COMMIT"); print("  owner    COMMIT")
    thread.join(); print("  support  (lock granted) runs on the new value; COMMIT")
    finish(admin)


def select_for_update(owner, support, admin):
    print("3. SELECT ... FOR UPDATE")
    owner.execute("BEGIN"); support.execute("BEGIN")
    owner_saw = owner.execute("SELECT qty FROM stock WHERE sku = 'LL-LINEN-THROW' FOR UPDATE").fetchone()[0]
    print(f"  owner    SELECT qty FOR UPDATE -> {owner_saw}")
    seen = {}

    def support_work():
        seen["qty"] = support.execute("SELECT qty FROM stock WHERE sku = 'LL-LINEN-THROW' FOR UPDATE").fetchone()[0]

    print("  support  SELECT qty FOR UPDATE")
    thread = wait_behind_lock(support_work)
    owner.execute("UPDATE stock SET qty = %s WHERE sku = 'LL-LINEN-THROW'", (owner_saw + DELIVERY,))
    owner.execute("COMMIT"); print(f"  owner    UPDATE SET qty = {owner_saw + DELIVERY}; COMMIT")
    thread.join(); print(f"  support  (lock granted) -> {seen['qty']}")
    support.execute("UPDATE stock SET qty = %s WHERE sku = 'LL-LINEN-THROW'", (seen["qty"] + WRITE_OFF,))
    support.execute("COMMIT"); print(f"  support  UPDATE SET qty = {seen['qty'] + WRITE_OFF}; COMMIT")
    finish(admin)


def version_column(owner, support, admin):
    print("4. version column (no locks held between read and write)")
    read = "SELECT qty, version FROM stock WHERE sku = 'LL-LINEN-THROW'"
    write = "UPDATE stock SET qty = %s, version = version + 1 WHERE sku = 'LL-LINEN-THROW' AND version = %s"
    o_qty, o_ver = owner.execute(read).fetchone()
    s_qty, s_ver = support.execute(read).fetchone()
    print(f"  owner    read {o_qty}, v{o_ver}\n  support  read {s_qty}, v{s_ver}")
    rows = support.execute(write, (s_qty + WRITE_OFF, s_ver)).rowcount
    print(f"  support  UPDATE qty = {s_qty + WRITE_OFF} WHERE version = {s_ver} -> {rows} row")
    rows = owner.execute(write, (o_qty + DELIVERY, o_ver)).rowcount
    print(f"  owner    UPDATE qty = {o_qty + DELIVERY} WHERE version = {o_ver} -> {rows} rows")
    while rows == 0:
        o_qty, o_ver = owner.execute(read).fetchone()
        rows = owner.execute(write, (o_qty + DELIVERY, o_ver)).rowcount
        print(f"  owner    read again {o_qty}, v{o_ver}; UPDATE qty = {o_qty + DELIVERY} WHERE version = {o_ver} -> {rows} row")
    finish(admin)


def repeatable_read(owner, support, admin):
    print("5. REPEATABLE READ: Postgres refuses the stale write")
    owner.execute("BEGIN ISOLATION LEVEL REPEATABLE READ"); support.execute("BEGIN ISOLATION LEVEL REPEATABLE READ")
    owner_saw, support_saw = qty(owner), qty(support)
    print(f"  owner    SELECT qty -> {owner_saw}\n  support  SELECT qty -> {support_saw}")
    support.execute("UPDATE stock SET qty = %s WHERE sku = 'LL-LINEN-THROW'", (support_saw + WRITE_OFF,))
    support.execute("COMMIT"); print(f"  support  UPDATE SET qty = {support_saw + WRITE_OFF}; COMMIT")
    try:
        owner.execute("UPDATE stock SET qty = %s WHERE sku = 'LL-LINEN-THROW'", (owner_saw + DELIVERY,))
    except errors.SerializationFailure as e:
        owner.execute("ROLLBACK")
        print(f"  owner    UPDATE SET qty = {owner_saw + DELIVERY} -> {e.sqlstate}: {str(e).strip()}")
        owner.execute("BEGIN ISOLATION LEVEL REPEATABLE READ")
        owner_saw = qty(owner)
        owner.execute("UPDATE stock SET qty = %s WHERE sku = 'LL-LINEN-THROW'", (owner_saw + DELIVERY,))
        print(f"  owner    retry: SELECT qty -> {owner_saw}; UPDATE SET qty = {owner_saw + DELIVERY}")
    owner.execute("COMMIT"); print("  owner    COMMIT")
    finish(admin)


def main():
    with psycopg.connect(DB, autocommit=True) as admin, \
         psycopg.connect(DB, autocommit=True) as owner, \
         psycopg.connect(DB, autocommit=True) as support:
        print(f"LL-LINEN-THROW: {START} in stock; the owner adds {DELIVERY}, support writes off {-WRITE_OFF}.\n")
        for scenario in (read_modify_write, atomic_update, select_for_update, version_column, repeatable_read):
            reset(admin)
            scenario(owner, support, admin)


if __name__ == "__main__":
    main()
