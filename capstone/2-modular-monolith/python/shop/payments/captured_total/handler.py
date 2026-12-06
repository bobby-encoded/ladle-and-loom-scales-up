from shop.platform.db import as_module


def captured_total(db):
    with as_module(db, "payments"):
        return db.execute("SELECT count(*), COALESCE(sum(amount_cents), 0) FROM payments.payments"
                          " WHERE status = 'captured'").fetchone()
