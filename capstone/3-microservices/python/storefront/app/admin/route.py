from fastapi import APIRouter

from app.db import connect
from app.payment_events import consumer

router = APIRouter()

SCHEMA = """
DROP TABLE IF EXISTS sales_report, relay_position, checkout_sagas, orders, products;
CREATE TABLE products (sku text PRIMARY KEY, name text NOT NULL, price_cents int NOT NULL);
CREATE TABLE orders   (order_id int PRIMARY KEY, customer text NOT NULL, sku text NOT NULL,
                       total_cents int NOT NULL, status text NOT NULL);
CREATE TABLE checkout_sagas (order_id int NOT NULL, step text NOT NULL, outcome text NOT NULL,
                             at timestamptz NOT NULL DEFAULT now());
CREATE TABLE sales_report   (order_id int PRIMARY KEY, status text NOT NULL, amount_cents int NOT NULL, version int NOT NULL);
CREATE TABLE relay_position (source text PRIMARY KEY, last_event_id int NOT NULL);
INSERT INTO relay_position VALUES ('payments', 0);
INSERT INTO products VALUES ('LL-POUR-SET', 'Ceramic pour-over set', 6450),
                            ('LL-LINEN-THROW', 'Linen throw blanket', 11900),
                            ('LL-OAK-LADLE', 'Oak ladle', 2400);
"""


@router.post("/admin/reset")
def reset():
    with connect() as db:
        db.execute(SCHEMA)
    if consumer.BROKER_URL:
        # Empty this service's queues too, so that every run of the day starts from nothing.
        connection, channel = consumer.open_channel()
        channel.queue_purge(consumer.QUEUE)
        channel.queue_purge(consumer.DEAD_LETTERS)
        connection.close()
    return {"reset": True}
