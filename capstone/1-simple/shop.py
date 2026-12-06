# /// script
# requires-python = ">=3.15"
# dependencies = ["psycopg[binary]"]
# ///
"""Build 1: the simple shop. One program, one database, one transaction per checkout.

This is where almost every system should start, and where many should stay.
Run it:  docker compose up -d --wait   (in the capstone folder), then:  uv run shop.py
"""
import psycopg

DATABASE = "postgresql://loom:local-lab-only@localhost:55440/simple"
DECLINED_CARD = "4000-0002"

SCHEMA = """
DROP TABLE IF EXISTS payments, orders, stock, products;
CREATE TABLE products (sku text PRIMARY KEY, name text NOT NULL, price_cents int NOT NULL);
CREATE TABLE stock    (sku text PRIMARY KEY REFERENCES products, qty int NOT NULL CHECK (qty >= 0));
CREATE TABLE orders   (order_id int PRIMARY KEY, customer text NOT NULL, sku text NOT NULL REFERENCES products,
                       total_cents int NOT NULL, status text NOT NULL);
CREATE TABLE payments (order_id int PRIMARY KEY REFERENCES orders, amount_cents int NOT NULL, status text NOT NULL);
INSERT INTO products VALUES ('LL-POUR-SET', 'Ceramic pour-over set', 6450),
                            ('LL-LINEN-THROW', 'Linen throw blanket', 11900),
                            ('LL-OAK-LADLE', 'Oak ladle', 2400);
INSERT INTO stock VALUES ('LL-POUR-SET', 3), ('LL-LINEN-THROW', 1), ('LL-OAK-LADLE', 5);
"""


def money(cents):
    return f"${cents // 100:,}.{cents % 100:02d}"


def card_provider_charge(card, amount_cents):
    # A stand-in for the card company. A real one is a slow call over the internet that can time out,
    # which is the first thing that goes wrong with this design: see the note in checkout().
    return card != DECLINED_CARD


class SoldOut(Exception):
    pass


class CardDeclined(Exception):
    pass


def checkout(db, order_id, customer, sku, card):
    # Everything below happens in ONE database transaction. If any step fails, the database undoes
    # all of it. No order without stock, no stock taken without an order. That guarantee is free here,
    # and it is exactly what builds 2 and 3 have to work to keep.
    try:
        with db.transaction():
            # One statement reads and writes the count, and refuses to go below zero. Two checkouts
            # racing for the last throw cannot both win (chapter 7, "atomic update").
            # Other scenario: if you SELECT the qty first and UPDATE after, two shoppers can both
            # read 1 and both buy it.
            taken = db.execute(
                "UPDATE stock SET qty = qty - 1 WHERE sku = %s AND qty >= 1 RETURNING sku", (sku,)).fetchone()
            if taken is None:
                raise SoldOut(sku)
            price = db.execute("SELECT price_cents FROM products WHERE sku = %s", (sku,)).fetchone()[0]
            db.execute("INSERT INTO orders VALUES (%s, %s, %s, %s, 'confirmed')", (order_id, customer, sku, price))

            # Other scenario: this call goes out to another company while our transaction is open and
            # the stock row is locked. If the provider takes 30 seconds, so does everyone else who
            # wants that product. Fine for a small shop. It is the reason build 3 authorizes the card
            # outside any database transaction.
            if not card_provider_charge(card, price):
                raise CardDeclined(card)
            db.execute("INSERT INTO payments VALUES (%s, %s, 'captured')", (order_id, price))
        return "confirmed"
    except SoldOut:
        return "sold out, not charged"
    except CardDeclined:
        return "card declined, nothing reserved"


def order_page(db, order_id):
    # One query, one JOIN. The database stitches the order, the product and the payment together.
    # Build 3 has to do this stitching itself, across three services.
    row = db.execute("""
        SELECT o.customer, p.name, o.total_cents, o.status, COALESCE(pay.status, 'none')
        FROM orders o JOIN products p USING (sku) LEFT JOIN payments pay USING (order_id)
        WHERE o.order_id = %s""", (order_id,)).fetchone()
    return f"order {order_id}: {row[0]}, {row[1]}, {money(row[2])}, order {row[3]}, payment {row[4]}"


def sales_report(db):
    count, total = db.execute("""
        SELECT count(*), COALESCE(sum(pay.amount_cents), 0)
        FROM orders o JOIN payments pay USING (order_id) WHERE pay.status = 'captured'""").fetchone()
    return f"{count} orders paid, {money(total)}"


def stock_levels(db):
    rows = db.execute("SELECT sku, qty FROM stock ORDER BY sku").fetchall()
    return ", ".join(f"{sku} {qty}" for sku, qty in rows)


def the_day(db):
    print("Build 1: one app, one database, one transaction per checkout\n")
    print("  3141  maya buys a pour-over set      ->", checkout(db, 3141, "maya", "LL-POUR-SET", "4242-0001"))
    print("  2718  leo buys the last linen throw  ->", checkout(db, 2718, "leo", "LL-LINEN-THROW", "4242-0002"))
    print("  2719  maya wants a linen throw too   ->", checkout(db, 2719, "maya", "LL-LINEN-THROW", "4242-0001"))
    print("  2720  leo's card is declined         ->", checkout(db, 2720, "leo", "LL-OAK-LADLE", DECLINED_CARD))
    print()
    print("  order page   ", order_page(db, 3141))
    print("  sales report ", sales_report(db))
    print("  stock        ", stock_levels(db))
    print("  orders       ", db.execute("SELECT count(*) FROM orders WHERE status = 'confirmed'").fetchone()[0], "confirmed")
    print()
    print("  network calls in one checkout: 0   databases: 1   things to deploy: 1")
    print("  a change to the stock table can break: any query in this file")


if __name__ == "__main__":
    with psycopg.connect(DATABASE, autocommit=True) as db:
        db.execute(SCHEMA)
        the_day(db)
