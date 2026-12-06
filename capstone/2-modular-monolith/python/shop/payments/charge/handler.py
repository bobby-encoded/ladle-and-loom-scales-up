from shop.platform.db import as_module

DECLINED_CARD = "4000-0002"


def charge(db, order_id, card, amount_cents):
    # A stand-in for the card company, which declines one card number.
    if card == DECLINED_CARD:
        return False
    with as_module(db, "payments"):
        db.execute("INSERT INTO payments.payments VALUES (%s, %s, 'captured')", (order_id, amount_cents))
    return True
