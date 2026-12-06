from shop.platform.db import as_module


def status_of(db, order_id):
    with as_module(db, "payments"):
        row = db.execute("SELECT status FROM payments.payments WHERE order_id = %s", (order_id,)).fetchone()
    return row[0] if row else "none"
