LEASE = 15
PAUSE_FROM, PAUSE_TO = 1, 41
SHELF = 3
DEMAND = 9


def clock(t):
    return f"6:00:{t:02d}"


class LockService:

    def __init__(self):
        self.holder, self.expires, self.next_token = None, 0, 41

    def acquire(self, worker, now):
        if self.holder is not None and now < self.expires:
            return None
        self.holder, self.expires = worker, now + LEASE
        token = self.next_token
        self.next_token += 1
        return token

    def holds(self, worker, now):
        return self.holder == worker and now < self.expires


class StockTable:
    def __init__(self):
        self.qty = 14
        self.fence = 0

    def write(self, qty, token=None):
        if token is not None:
            if token < self.fence:
                return False
            self.fence = token
        self.qty = qty
        return True


def warehouse_feed(now):
    return 14 if now < 10 else 3


def run(title, check_before_write, use_token):
    print(title)
    locks, stock = LockService(), StockTable()

    token1 = locks.acquire("sync-1", 0)
    count1 = warehouse_feed(0)
    print(f"  {clock(0)}  sync-1 takes the lock (token {token1}), reads linen throws = {count1}")

    if check_before_write:
        print(f"  {clock(PAUSE_FROM)}  sync-1 checks: still the holder? {'yes' if locks.holds('sync-1', PAUSE_FROM) else 'no'}")

    print(f"  {clock(PAUSE_FROM)}  sync-1's machine is paused for {PAUSE_TO - PAUSE_FROM} s")
    print(f"  {clock(LEASE)}  the lease runs out; nobody tells sync-1")

    token2 = locks.acquire("sync-2", 17)
    count2 = warehouse_feed(17)
    stock.write(count2, token2 if use_token else None)
    print(f"  {clock(17)}  sync-2 takes the lock (token {token2}), reads {count2}, writes {count2}")

    accepted = stock.write(count1, token1 if use_token else None)
    if accepted:
        print(f"  {clock(PAUSE_TO)}  sync-1 wakes up, writes {count1}: accepted   <- an old count over a newer one")
    else:
        print(f"  {clock(PAUSE_TO)}  sync-1 wakes up, writes {count1} with token {token1}:"
              f" rejected (row has seen {stock.fence}), sync-1 stops")

    sold = min(DEMAND, stock.qty)
    oversold = max(0, sold - SHELF)
    print(f"  stock table says {stock.qty}; {SHELF} on the shelf; by 9:30 sold {sold},"
          f" told sold out {DEMAND - sold}, oversold {oversold}\n")


if __name__ == "__main__":
    print(f"Ladle & Loom stock sync: lease {LEASE} s, sync-1 paused {PAUSE_TO - PAUSE_FROM} s\n")
    run("1. lock with a lease only", check_before_write=False, use_token=False)
    run("2. lock with a lease + \"do I still hold it?\" before writing", check_before_write=True, use_token=False)
    run("3. lock with a lease + fencing token checked by the stock table", check_before_write=False, use_token=True)
