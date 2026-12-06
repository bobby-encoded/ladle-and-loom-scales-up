from shop.payments import api as payments
from shop.platform.db import money


def sales_report(db):
    count, total = payments.captured_total(db)
    return f"{count} orders paid, {money(total)}"
