ORDERS_TODAY = 40
SHIP_EVERY = 6
ROUND_TRIP_MS = 2
RESTORE_MINUTES = 45
PROMOTE_SECONDS = 30


class Follower:
    def __init__(self):
        self.log = []

    def apply(self, entries):
        self.log.extend(entries)


class Leader:
    def __init__(self, mode, follower):
        self.mode, self.follower = mode, follower
        self.log, self.unsent = [], []
        self.waited_ms = 0

    def write(self, order_id):
        self.log.append(order_id)
        if self.mode == "sync":
            self.follower.apply([order_id])
            self.waited_ms += ROUND_TRIP_MS
        else:
            self.unsent.append(order_id)
            if len(self.unsent) == SHIP_EVERY:
                self.follower.apply(self.unsent)
                self.unsent = []


def run(mode):
    follower = Follower()
    leader = Leader(mode, follower)
    for order_id in range(1, ORDERS_TODAY + 1):
        leader.write(order_id)
    return ORDERS_TODAY - len(follower.log), leader.waited_ms


def main():
    print(f"Ladle & Loom, Wednesday 2:14 pm: the database dies after {ORDERS_TODAY} orders today\n")
    print(f"{'recovery':<34}{'orders lost':>12}{'back in':>12}{'extra wait per write':>24}")
    print(f"{'A. restore last night backup':<34}{ORDERS_TODAY:>12}{f'{RESTORE_MINUTES} min':>12}{'0 ms':>24}")
    lost, _ = run("async")
    print(f"{'B. promote an async follower':<34}{lost:>12}{f'{PROMOTE_SECONDS} s':>12}{'0 ms':>24}")
    lost, waited = run("sync")
    print(f"{'C. promote a sync follower':<34}{lost:>12}{f'{PROMOTE_SECONDS} s':>12}{f'{waited // ORDERS_TODAY} ms':>24}")


if __name__ == "__main__":
    main()
