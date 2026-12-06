"""The outbox relay (chapter 18): copies events from the outbox table to the broker, in order.

The capture route saved the event in the same transaction as the payment. This loop is the second half:
it publishes each saved event, and marks the row only after the broker has confirmed it.
"""
import json
import threading
import time

import pika

from app import broker
from app.db import connect

POLL_SECONDS = 0.2


def publish_pending(db, channel):
    # If the process dies after publishing and before the UPDATE, the row is published again on the
    # next pass. So this is at-least-once delivery, and every reader must cope with a repeat
    # (chapter 16). The reader in the storefront does, with the version number.
    rows = db.execute("SELECT event_id, order_id, status, amount_cents, version FROM outbox"
                      " WHERE published_at IS NULL ORDER BY event_id").fetchall()
    for event_id, order_id, status, amount_cents, version in rows:
        body = json.dumps({"event_id": event_id, "order_id": order_id, "status": status,
                           "amount_cents": amount_cents, "version": version})
        # delivery_mode 2 asks the broker to write the message to disk, so it survives a broker restart.
        channel.basic_publish(exchange=broker.EXCHANGE, routing_key="", body=body,
                              properties=pika.BasicProperties(delivery_mode=2, content_type="application/json"))
        db.execute("UPDATE outbox SET published_at = now() WHERE event_id = %s", (event_id,))
    return len(rows)


def run_forever():
    while True:
        try:
            connection, channel = broker.open_channel()
            with connect() as db:
                while True:
                    publish_pending(db, channel)
                    connection.sleep(POLL_SECONDS)
        except Exception:
            # The broker or the database went away. Wait and start again. Nothing is lost: unpublished
            # rows are still in the outbox.
            time.sleep(1)


def start():
    if broker.BROKER_URL:
        threading.Thread(target=run_forever, daemon=True).start()
