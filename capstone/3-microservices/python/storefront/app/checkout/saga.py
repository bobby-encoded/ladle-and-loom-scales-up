"""The checkout saga (chapter 15). What build 1 did in one database transaction is done here as steps,
each written to a log, each with an undo."""


def log(db, order_id, step, outcome):
    # The saga log. If this process died mid-checkout, a recovery job would read this table, find the
    # sagas with no "finished" line, and either complete or undo them. Without it, the undo lives only
    # in this function's memory and dies with the process.
    db.execute("INSERT INTO checkout_sagas (order_id, step, outcome) VALUES (%s, %s, %s)", (order_id, step, outcome))


def run(db, services, order_id, customer, sku, card):
    price = db.execute("SELECT price_cents FROM products WHERE sku = %s", (sku,)).fetchone()[0]
    key = f"order-{order_id}-payment"
    db.execute("INSERT INTO orders VALUES (%s, %s, %s, %s, 'pending')", (order_id, customer, sku, price))
    log(db, order_id, "create order", "ok")

    # Step order matters: do the thing that is easy to undo first. Releasing stock is free. Refunding a
    # card is slow and shows on a statement.
    status, _ = services.stock("/reserve", {"order_id": order_id, "sku": sku})
    log(db, order_id, "reserve stock", str(status))
    if status != 200:
        return undo(db, services, order_id, reserved=False, result="sold out, not charged")

    status, _ = services.payments("/authorize", {"key": key, "order_id": order_id, "card": card, "amount_cents": price})
    log(db, order_id, "authorize payment", str(status))
    if status == 402:
        return undo(db, services, order_id, reserved=True, result="card declined, nothing reserved")
    if status != 200:
        # Other scenario: instead of cancelling, keep the order "pending" and retry the payment for a few
        # minutes. That is kinder to the customer and needs the recovery job to be real.
        return undo(db, services, order_id, reserved=True,
                    result="payments unavailable: stock released, order cancelled")

    db.execute("UPDATE orders SET status = 'confirmed' WHERE order_id = %s", (order_id,))
    log(db, order_id, "confirm order", "ok")
    # From here on the saga only goes forward. A failed capture is retried later with the same key; the
    # order is not cancelled, because the customer has already been told "confirmed".
    services.payments("/capture", {"key": key})
    log(db, order_id, "capture payment", "finished")
    return "confirmed"


def undo(db, services, order_id, reserved, result):
    if reserved:
        services.stock("/release", {"order_id": order_id})
        log(db, order_id, "undo: release stock", "ok")
    db.execute("UPDATE orders SET status = 'cancelled' WHERE order_id = %s", (order_id,))
    log(db, order_id, "undo: cancel order", "finished")
    return result
