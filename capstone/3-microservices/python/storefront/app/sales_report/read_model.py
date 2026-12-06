"""The sales report's read model (chapter 14): this service's own copy of what was paid."""


def apply(db, events):
    # The version check makes this safe to repeat and safe against events arriving out of order: an
    # older event never replaces a newer one.
    for event_id, order_id, payment_status, amount_cents, version in events:
        with db.transaction():
            db.execute("""
                INSERT INTO sales_report VALUES (%s, %s, %s, %s)
                ON CONFLICT (order_id) DO UPDATE SET status = EXCLUDED.status, amount_cents = EXCLUDED.amount_cents,
                    version = EXCLUDED.version WHERE sales_report.version < EXCLUDED.version""",
                       (order_id, payment_status, amount_cents, version))
            db.execute("UPDATE relay_position SET last_event_id = GREATEST(last_event_id, %s) WHERE source = 'payments'",
                       (event_id,))


def position(db):
    return db.execute("SELECT last_event_id FROM relay_position WHERE source = 'payments'").fetchone()[0]


def totals(db):
    return db.execute(
        "SELECT count(*), COALESCE(sum(amount_cents), 0) FROM sales_report WHERE status = 'captured'").fetchone()
