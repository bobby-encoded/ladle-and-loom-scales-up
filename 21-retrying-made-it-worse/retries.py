TICKS = 600
NEW_PER_TICK = 4
CAPACITY = 10
FALLS_OVER_ABOVE = 20
RESTART_TICKS = 20
FREEZE_START = 50
BASE_TICKS = 20
BUDGET_EARN, BUDGET_MAX, RETRY_COST = 1, 500, 10


class Lcg:

    def __init__(self, seed):
        self.state = seed

    def below(self, n):
        self.state = (self.state * 1664525 + 1013904223) & 0xFFFFFFFF
        return (self.state >> 8) % n


def simulate(strategy, max_attempts, freeze_end):
    rng = Lcg(2718)
    due = {}
    hung = []
    down_until = -1
    tokens = BUDGET_MAX
    paid = given_up = calls = crashes = 0
    per_second = [0] * (TICKS // 10)
    marks = ["."] * (TICKS // 10)
    next_payment = 0

    def failed(payment, attempt, tick):
        nonlocal given_up, tokens
        if attempt + 1 >= max_attempts:
            given_up += 1
            return
        if strategy == "budget":
            if tokens < RETRY_COST:
                given_up += 1
                return
            tokens -= RETRY_COST
        if strategy == "now":
            wait = 1
        elif strategy == "backoff":
            wait = BASE_TICKS * 2 ** attempt
        else:
            wait = 1 + rng.below(BASE_TICKS * 2 ** attempt)
        due.setdefault(tick + wait, []).append((payment, attempt + 1))

    for tick in range(TICKS):
        calls_now = []
        for _ in range(NEW_PER_TICK):
            calls_now.append((next_payment, 0))
            next_payment += 1
        calls_now += due.pop(tick, [])
        calls += len(calls_now)
        per_second[tick // 10] += len(calls_now)

        if FREEZE_START <= tick < freeze_end:
            hung += calls_now
            marks[tick // 10] = "~"
            continue
        if tick == freeze_end:
            for payment, attempt in hung:
                failed(payment, attempt, tick)
            hung = []
        if tick <= down_until or len(calls_now) > FALLS_OVER_ABOVE:
            if tick > down_until:
                crashes += 1
                down_until = tick + RESTART_TICKS
            for payment, attempt in calls_now:
                failed(payment, attempt, tick)
            marks[tick // 10] = "X"
            continue
        for i, (payment, attempt) in enumerate(calls_now):
            if i < CAPACITY:
                paid += 1
                if attempt == 0:
                    tokens = min(BUDGET_MAX, tokens + BUDGET_EARN)
            else:
                failed(payment, attempt, tick)
                if marks[tick // 10] == ".":
                    marks[tick // 10] = "#"

    still_waiting = sum(len(v) for v in due.values())
    return calls, max(per_second), crashes, paid, given_up + still_waiting, "".join(marks)


def report(title, strategy, max_attempts, freeze_end):
    calls, peak, crashes, paid, not_paid, marks = simulate(strategy, max_attempts, freeze_end)
    print(title)
    print(f"  {marks}")
    print(f"  calls {calls:,}   busiest second {peak:,}   crashes {crashes}   paid {paid:,}   not paid {not_paid:,}\n")


if __name__ == "__main__":
    total = TICKS * NEW_PER_TICK
    print(f"{total:,} payments in one minute; the provider takes {CAPACITY * 10}/s and falls over above "
          f"{FALLS_OVER_ABOVE * 10}/s")
    print("Each character is one second:  . fine   # some calls turned away   ~ frozen   X down\n")
    for seconds in (3, 10):
        print(f"=== the provider freezes for {seconds} seconds ===\n")
        freeze_end = FREEZE_START + seconds * 10
        report("1. retry right away, at two layers (up to 16 calls a payment)", "now", 16, freeze_end)
        report("2. exponential backoff, no jitter (2 s, 4 s, 8 s)", "backoff", 4, freeze_end)
        report("3. exponential backoff + full jitter", "jitter", 4, freeze_end)
        report("4. backoff + jitter + retry budget (about 1 retry per 10 calls)", "budget", 4, freeze_end)
