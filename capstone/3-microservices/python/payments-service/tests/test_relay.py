"""Tests for the relay's one decision: a row is marked published only after the broker took it."""
import pytest
from fastapi.testclient import TestClient

from app.db import connect
from app.main import app
from app.outbox_relay.relay import publish_pending

PAYMENT = {"key": "order-1-payment", "order_id": 1, "card": "4242-0001", "amount_cents": 6450}


class Channel:
    def __init__(self, fails=False):
        self.sent, self.fails = [], fails

    def basic_publish(self, exchange, routing_key, body, properties):
        if self.fails:
            raise ConnectionError("broker went away")
        self.sent.append(body)


@pytest.fixture
def captured_payment():
    client = TestClient(app)
    client.post("/admin/reset")
    client.post("/authorize", json=PAYMENT)
    client.post("/capture", json={"key": PAYMENT["key"]})
    return client


def test_a_saved_event_is_published_once(captured_payment):
    channel = Channel()
    with connect() as db:
        assert publish_pending(db, channel) == 1
        assert publish_pending(db, channel) == 0
    assert len(channel.sent) == 1
    assert captured_payment.get("/outbox").json() == {"saved": 1, "published": 1}


def test_if_the_broker_fails_the_event_stays_in_the_outbox(captured_payment):
    with connect() as db, pytest.raises(ConnectionError):
        publish_pending(db, Channel(fails=True))
    assert captured_payment.get("/outbox").json() == {"saved": 1, "published": 0}
