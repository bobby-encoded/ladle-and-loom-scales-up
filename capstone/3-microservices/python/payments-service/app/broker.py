"""The message broker, as the payments service sees it: one place to publish payment events.

The names here are the contract with every reader. An "exchange" is where events are published. Each
reader binds its own queue to it and gets its own copy, so payments never needs to know who is reading.
On Azure this is a Service Bus topic and its subscriptions; on AWS, an SNS topic with SQS queues.
"""
import os

import pika

BROKER_URL = os.environ.get("BROKER_URL")
EXCHANGE = "payments.events"


def open_channel():
    connection = pika.BlockingConnection(pika.URLParameters(BROKER_URL))
    channel = connection.channel()
    # Declaring is safe to repeat: it creates the exchange if it's missing and does nothing otherwise.
    channel.exchange_declare(exchange=EXCHANGE, exchange_type="fanout", durable=True)
    # Publisher confirms: publish() now waits for the broker to say it has the message. Without this,
    # a message can be lost on the way and the relay would still mark the row as published.
    channel.confirm_delivery()
    return connection, channel
