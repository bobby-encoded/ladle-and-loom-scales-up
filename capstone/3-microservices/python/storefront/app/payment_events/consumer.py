"""The storefront's reader of payment events: its own queue on the broker, feeding the sales read model.

  payments.events (exchange)  -->  storefront.sales-report (this service's queue)
                                          |  a message we reject
                                          v
                                   storefront.sales-report.dead (the dead-letter queue)

Three rules do the work (chapters 16, 17 and 20):
  - acknowledge a message only after it has been applied, so a crash in between means it comes again;
  - applying it twice is harmless, because the read model keeps the highest version;
  - a message that can never be understood is rejected to the dead-letter queue, so it doesn't block
    everything behind it.
"""
import json
import os
import threading
import time

import pika

from app.db import connect
from app.sales_report import read_model

BROKER_URL = os.environ.get("BROKER_URL")
EXCHANGE = "payments.events"
QUEUE = "storefront.sales-report"
DEAD_LETTERS = QUEUE + ".dead"
FIELDS = ("event_id", "order_id", "status", "amount_cents", "version")


def open_channel():
    connection = pika.BlockingConnection(pika.URLParameters(BROKER_URL))
    channel = connection.channel()
    channel.exchange_declare(exchange=EXCHANGE, exchange_type="fanout", durable=True)
    # The dead-letter queue first, then the main queue pointing at it. A message this service rejects
    # is moved there by the broker itself.
    channel.exchange_declare(exchange=DEAD_LETTERS, exchange_type="fanout", durable=True)
    channel.queue_declare(queue=DEAD_LETTERS, durable=True)
    channel.queue_bind(queue=DEAD_LETTERS, exchange=DEAD_LETTERS)
    channel.queue_declare(queue=QUEUE, durable=True, arguments={"x-dead-letter-exchange": DEAD_LETTERS})
    channel.queue_bind(queue=QUEUE, exchange=EXCHANGE)
    return connection, channel


def handle(db, body):
    """Apply one message. Returns "applied", or "dead-letter" for a message that can never be applied."""
    try:
        event = json.loads(body)
        row = tuple(event[field] for field in FIELDS)
    except (ValueError, KeyError, TypeError):
        # A permanent failure: retrying will never help. Park it, with the others untouched.
        # Other scenario: a temporary failure, such as the database being down, should NOT come here.
        # That one raises, the message is not acknowledged, and the broker delivers it again.
        return "dead-letter"
    read_model.apply(db, [row])
    return "applied"


def run_forever():
    while True:
        try:
            connection, channel = open_channel()
            with connect() as db:
                def on_message(ch, method, properties, body):
                    if handle(db, body) == "applied":
                        ch.basic_ack(method.delivery_tag)
                    else:
                        ch.basic_reject(method.delivery_tag, requeue=False)

                # One message at a time, in the order the broker delivers them.
                channel.basic_qos(prefetch_count=1)
                channel.basic_consume(queue=QUEUE, on_message_callback=on_message)
                channel.start_consuming()
        except Exception:
            time.sleep(1)


def dead_letter_count():
    connection, channel = open_channel()
    try:
        return channel.queue_declare(queue=DEAD_LETTERS, passive=True).method.message_count
    finally:
        connection.close()


def start():
    if BROKER_URL:
        threading.Thread(target=run_forever, daemon=True).start()
