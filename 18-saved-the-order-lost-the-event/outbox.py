CHECKOUTS, FIRST_ORDER = 240, 4401
MAYA = 4471
RESTARTS = [70, 150, 220]
IN_FLIGHT = 3
RELAY_EVERY = 10
RELAY_RESTART = 150


def cut(n):
    return any(r <= n < r + IN_FLIGHT for r in RESTARTS)


def rejected(n):
    return n % 40 == 0


def run(version):
    orders, broker, outbox = set(), [], []
    for n in range(1, CHECKOUTS + 1):
        order_id = FIRST_ORDER + n - 1
        event = {"event_id": n, "order_id": order_id, "type": "order-placed"}
        if version == 1:
            if rejected(n):
                continue
            orders.add(order_id)
            if cut(n):
                continue
            broker.append(event)
        elif version == 2:
            broker.append(event)
            if cut(n) or rejected(n):
                continue
            orders.add(order_id)
        else:
            if rejected(n):
                continue
            orders.add(order_id)
            outbox.append([n, order_id, False])
        if version == 3 and n % RELAY_EVERY == 0:
            relay(outbox, broker, restarted=(n == RELAY_RESTART))
    if version == 3:
        relay(outbox, broker, restarted=False)
    return orders, broker


def relay(outbox, broker, restarted):
    batch = [row for row in outbox if not row[2]]
    for event_id, order_id, _ in batch:
        broker.append({"event_id": event_id, "order_id": order_id, "type": "order-placed"})
    if restarted:
        return
    for row in batch:
        row[2] = True


def consume(broker):
    seen, handled = set(), []
    for event in broker:
        if event["event_id"] in seen:
            continue
        seen.add(event["event_id"])
        handled.append(event["order_id"])
    return handled


def report(title, version):
    orders, broker = run(version)
    handled = consume(broker)
    announced = set(handled)
    lost = len(orders - announced)
    ghosts = len(announced - orders)
    if MAYA in orders and MAYA not in announced:
        maya = "saved and paid; no event, so no email and no parcel   <- lost"
    elif MAYA in announced and MAYA not in orders:
        maya = "\"thanks for your order\" sent; no order in the database   <- ghost"
    else:
        maya = "saved and announced"
    print(title)
    print(f"  maya, order {MAYA}: {maya}")
    print(f"  orders saved: {len(orders)}   events sent: {len(broker)}   handled: {len(handled)}")
    print(f"  lost (order, no event): {lost}   ghosts (event, no order): {ghosts}   repeats dropped: {len(broker) - len(handled)}\n")


if __name__ == "__main__":
    print(f"Tuesday's deploy: {CHECKOUTS} checkouts, {len(RESTARTS)} restarts ({IN_FLIGHT} checkouts in flight each), "
          f"{sum(rejected(n) for n in range(1, CHECKOUTS + 1))} rejected by the database\n")
    report("1. save, then publish (as deployed)", 1)
    report("2. publish, then save (the first fix)", 2)
    report("3. outbox in the same transaction, relay publishes", 3)
