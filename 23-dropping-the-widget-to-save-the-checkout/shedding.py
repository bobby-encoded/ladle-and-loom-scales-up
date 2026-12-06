from collections import deque

STEP_MS = 100
SECONDS = 60
CPU_PER_STEP = 20 * STEP_MS
GIVE_UP_MS = 3_000
MAX_WAIT_MS = 500

KINDS = [
    ("checkout", 10, 40),
    ("product page", 70, 10),
    ("search", 30, 20),
    ("widget", 90, 10),
]


def arrival_order():
    weights = [n for _, n, _ in KINDS]
    total, current, order = sum(weights), [0] * len(KINDS), []
    for _ in range(total):
        for i, w in enumerate(weights):
            current[i] += w
        best = max(range(len(KINDS)), key=lambda i: (current[i], -i))
        current[best] -= total
        order.append(best)
    return order


def simulate(policy):
    queues = [deque() for _ in KINDS]
    queued_cpu = [0] * len(KINDS)
    stats = [{"arrived": 0, "on_time": 0, "gave_up": 0, "dropped": 0, "waits": []} for _ in KINDS]
    wasted_cpu = 0
    budget = 0
    order = arrival_order()

    for step in range(SECONDS * 1000 // STEP_MS):
        for kind in order:
            cost = KINDS[kind][2]
            stats[kind]["arrived"] += 1
            if policy == "accept everything":
                admit = True
            elif policy == "drop when full":
                admit = sum(queued_cpu) + cost <= MAX_WAIT_MS * CPU_PER_STEP // STEP_MS
            else:
                ahead = sum(queued_cpu[: kind + 1])
                admit = ahead + cost <= MAX_WAIT_MS * CPU_PER_STEP // STEP_MS
            if admit:
                queues[kind].append(step)
                queued_cpu[kind] += cost
            else:
                stats[kind]["dropped"] += 1

        budget += CPU_PER_STEP
        while True:
            if policy == "shed by priority":
                kind = next((k for k in range(len(KINDS)) if queues[k]), None)
            else:
                waiting = [(queues[k][0], k) for k in range(len(KINDS)) if queues[k]]
                kind = min(waiting)[1] if waiting else None
            if kind is None:
                budget = 0
                break
            cost = KINDS[kind][2]
            waited_ms = (step - queues[kind][0]) * STEP_MS
            if policy == "shed by priority" and waited_ms >= GIVE_UP_MS:
                queues[kind].popleft()
                queued_cpu[kind] -= cost
                stats[kind]["gave_up"] += 1
                continue
            if budget < cost:
                break
            queues[kind].popleft()
            queued_cpu[kind] -= cost
            budget -= cost
            if waited_ms >= GIVE_UP_MS:
                stats[kind]["gave_up"] += 1
                wasted_cpu += cost
            else:
                stats[kind]["on_time"] += 1
                stats[kind]["waits"].append(waited_ms)

    still_waiting = sum(len(q) for q in queues)
    return stats, wasted_cpu, still_waiting


def report(number, policy):
    stats, wasted_cpu, still_waiting = simulate(policy)
    print(f"{number}. {policy}")
    print(f"  {'':<14}{'arrived':>9}{'on time':>10}{'gave up':>9}{'dropped':>10}   slowest on-time wait")
    for (name, _, _), s in zip(KINDS, stats):
        share = 100 * s["on_time"] / s["arrived"]
        slowest = f"{max(s['waits']):,} ms" if s["waits"] else "-"
        print(f"  {name:<14}{s['arrived']:>9,}{share:>9.0f}%{s['gave_up']:>9,}{s['dropped']:>10,}   {slowest}")
    print(f"  CPU spent on customers who had already left: {wasted_cpu / 1000:,.0f} s;"
          f" still queued at the end: {still_waiting:,}\n")


if __name__ == "__main__":
    demand = sum(n * cost for _, n, cost in KINDS) * 1000 // STEP_MS
    print(f"Winter Market preview, 7:00 pm: {sum(n for _, n, _ in KINDS) * 1000 // STEP_MS:,} requests/s for {SECONDS} s")
    print(f"CPU asked for: {demand:,} ms/s; CPU available: {CPU_PER_STEP * 1000 // STEP_MS:,} ms/s "
          f"({100 * demand // (CPU_PER_STEP * 1000 // STEP_MS)}%); customers give up after {GIVE_UP_MS:,} ms\n")
    report(1, "accept everything")
    report(2, "drop when full")
    report(3, "shed by priority")
