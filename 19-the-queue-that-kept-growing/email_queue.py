from collections import deque

PER_WORKER = 300
PROVIDER_LIMIT = 1_500
MAX_WORKERS = PROVIDER_LIMIT // PER_WORKER
NEWSLETTER = 210_000
ORDER_EMAILS = 30
PROMO_MINUTES = 240
BULK_BOUND = 2_000


def clock(minute):
    h, m = divmod(17 * 60 + minute, 60)
    return f"{h - 12}:{m:02d} pm"


def duration(minutes):
    return f"{minutes // 60} h {minutes % 60} min" if minutes >= 60 else f"{minutes} min"


def depth(queue):
    return sum(count for _, _, count in queue)


def take(queue, n):
    taken = []
    while n > 0 and queue:
        kind, arrival, count = queue[0]
        k = min(n, count)
        taken.append((kind, arrival, k))
        n -= k
        if k == count:
            queue.popleft()
        else:
            queue[0][2] -= k
    return taken


def oldest_order_wait(queues, now):
    for queue in queues:
        for kind, arrival, _ in queue:
            if kind == "order":
                return now - arrival
    return 0


def run(title, split, fixed_workers=0):
    orders, bulk = deque(), deque()
    shared = orders
    newsletter_left = NEWSLETTER
    worst_wait = rejected = most_queued = 0
    newsletter_done = None
    print(title)
    print("   time       queued  workers   oldest order email waiting")

    t = 0
    while t < PROMO_MINUTES or orders or bulk or newsletter_left:
        if split:
            room = BULK_BOUND - depth(bulk)
            if newsletter_left and room > 0:
                n = min(room, newsletter_left)
                bulk.append(["news", t, n])
                newsletter_left -= n
        elif newsletter_left:
            shared.append(["news", t, newsletter_left])
            newsletter_left = 0
        if t < PROMO_MINUTES:
            orders.append(["order", t, ORDER_EMAILS])

        queued = depth(orders) + depth(bulk)
        most_queued = max(most_queued, queued)
        if split:
            workers = min(MAX_WORKERS, max(1, -(-queued // PER_WORKER)))
        else:
            workers = fixed_workers

        attempts = min(workers * PER_WORKER, queued)
        accepted = min(attempts, PROVIDER_LIMIT)
        rejected += attempts - accepted
        sent = take(orders, accepted)
        sent += take(bulk, accepted - sum(k for _, _, k in sent))
        for kind, arrival, _ in sent:
            if kind == "order":
                worst_wait = max(worst_wait, t + 1 - arrival)
        if newsletter_done is None and not newsletter_left and not any(k == "news" for q in (orders, bulk) for k, _, _ in q):
            newsletter_done = t + 1

        t += 1
        if t % 30 == 0 and t <= 180:
            wait = oldest_order_wait((orders, bulk), t)
            print(f"   {clock(t):>7}  {depth(orders) + depth(bulk):>8,}  {workers:>7}   {duration(wait)}")

    print(f"   worst wait for an order email: {duration(worst_wait)}")
    print(f"   most messages queued: {most_queued:,}   newsletter finished: {clock(newsletter_done)}"
          f"   rejected by the provider: {rejected:,}\n")


if __name__ == "__main__":
    print(f"Newsletter: {NEWSLETTER:,} emails at 5:00 pm. Order emails: {ORDER_EMAILS} a minute until 9:00 pm.")
    print(f"One worker sends {PER_WORKER} a minute; the provider accepts {PROVIDER_LIMIT:,} a minute.\n")
    run("1. one queue, 4 workers (what happened on Friday)", split=False, fixed_workers=4)
    run("2. one queue, 40 workers (the first thing we tried)", split=False, fixed_workers=40)
    run("3. order emails first, newsletter bounded, workers scale on depth", split=True)
