from fastapi import APIRouter
from pydantic import BaseModel

import pika

from app import broker
from app.db import connect

router = APIRouter()
state = {"down": False}

SCHEMA = """
DROP TABLE IF EXISTS outbox, payments;
CREATE TABLE payments (idempotency_key text PRIMARY KEY, order_id int NOT NULL, amount_cents int NOT NULL,
                       status text NOT NULL, version int NOT NULL);
CREATE TABLE outbox   (event_id serial PRIMARY KEY, order_id int NOT NULL, status text NOT NULL,
                       amount_cents int NOT NULL, version int NOT NULL, published_at timestamptz);
"""


class DownRequest(BaseModel):
    down: bool


@router.post("/admin/reset")
def reset():
    with connect() as db:
        db.execute(SCHEMA)
    state["down"] = False
    return {"reset": True}


@router.post("/admin/down")
def down(request: DownRequest):
    # For the demo only. Real services don't have an off switch on the network.
    state["down"] = request.down
    return {"down": state["down"]}


@router.post("/admin/publish-garbage")
def publish_garbage():
    # For the demo only: put a message on the exchange that no reader can understand, to show what a
    # reader does with it (chapter 20).
    connection, channel = broker.open_channel()
    channel.basic_publish(exchange=broker.EXCHANGE, routing_key="", body=b"this is not a payment event",
                          properties=pika.BasicProperties(delivery_mode=2))
    connection.close()
    return {"published": True}
