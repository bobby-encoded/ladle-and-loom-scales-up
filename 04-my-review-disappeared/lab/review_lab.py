# /// script
# requires-python = ">=3.15"
# dependencies = ["psycopg[binary]"]
# ///

import time

import psycopg

LEADER = "postgresql://loom:local-lab-only@localhost:55433/shop"
REPLICA = "postgresql://loom:local-lab-only@localhost:55434/shop"
SQL_SEEN = "SELECT count(*) FROM reviews WHERE review_id = %s"


def post_review(leader):
    review_id = leader.execute("INSERT INTO reviews (customer, sku, body) VALUES ('maya', 'LL-POUR-SET', "
                               "'Arrived cracked, but support sent a new one in two days. Lovely pour.') "
                               "RETURNING review_id").fetchone()[0]
    return review_id, leader.execute("SELECT pg_current_wal_lsn()").fetchone()[0]


def main():
    with psycopg.connect(LEADER, autocommit=True) as leader, psycopg.connect(REPLICA, autocommit=True) as replica:
        print("THE ISSUE: every reload reads from the replica")
        review_id, _ = post_review(leader)
        for second in range(1, 7):
            time.sleep(1)
            seen = replica.execute(SQL_SEEN, (review_id,)).fetchone()[0] > 0
            print(f"  reload at {second} s: {'seen' if seen else 'missing'}")

        print("\nTHE FIX: read your own writes, by log position")
        review_id, written_at = post_review(leader)
        for second in range(1, 7):
            time.sleep(1)
            caught_up = replica.execute("SELECT pg_last_wal_replay_lsn() >= %s::pg_lsn", (written_at,)).fetchone()[0]
            source = replica if caught_up else leader
            seen = source.execute(SQL_SEEN, (review_id,)).fetchone()[0] > 0
            print(f"  reload at {second} s: {'seen' if seen else 'missing'} (from the {'replica' if caught_up else 'leader'})")


if __name__ == "__main__":
    main()
