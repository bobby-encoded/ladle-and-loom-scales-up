"""Build 2: the modular monolith, laid out as a real project.

  shop/<module>/api.py            the module's interface: the only file other modules may import
  shop/<module>/<feature>/        one folder per feature (a "vertical slice")
  shop/platform/                  the little that everything shares

Run it from this folder:  uv run python -m shop
"""
from shop.ordering import api as ordering
from shop.payments import api as payments
from shop.platform import db as platform
from shop.reporting import api as reporting
from shop.stock import api as stock


def the_day(db):
    print("Build 2: one app, a schema and a database role per module, still one transaction per checkout\n")
    print("  3141  maya buys a pour-over set      ->", ordering.checkout(db, 3141, "maya", "LL-POUR-SET", "4242-0001"))
    print("  2718  leo buys the last linen throw  ->", ordering.checkout(db, 2718, "leo", "LL-LINEN-THROW", "4242-0002"))
    print("  2719  maya wants a linen throw too   ->", ordering.checkout(db, 2719, "maya", "LL-LINEN-THROW", "4242-0001"))
    print("  2720  leo's card is declined         ->", ordering.checkout(db, 2720, "leo", "LL-OAK-LADLE", payments.DECLINED_CARD))
    print()
    print("  order page   ", ordering.order_page(db, 3141))
    print("  sales report ", reporting.sales_report(db))
    print("  stock        ", stock.levels(db))
    print("  orders       ", ordering.confirmed_count(db), "confirmed")
    print()
    print("  the old cart code reads the stock table from the ordering module ->", ordering.cart_check_the_old_way(db, "LL-OAK-LADLE"))
    stock.count_per_region(db)
    print("  stock is now counted per region; code edited: the stock module only")
    print("  2721  maya buys an oak ladle after   ->", ordering.checkout(db, 2721, "maya", "LL-OAK-LADLE", "4242-0001"))
    print()
    print("  network calls in one checkout: 0   databases: 1   things to deploy: 1")
    print("  a change to the stock table can break: the stock module, and nothing else")


if __name__ == "__main__":
    with platform.connect() as db:
        platform.reset(db)
        the_day(db)
