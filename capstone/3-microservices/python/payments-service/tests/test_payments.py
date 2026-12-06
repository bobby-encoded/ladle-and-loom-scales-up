"""Tests for the payments service alone, against its real database."""
import pytest
from fastapi.testclient import TestClient

from app.main import app

PAYMENT = {"key": "order-1-payment", "order_id": 1, "card": "4242-0001", "amount_cents": 6450}


@pytest.fixture
def payments():
    client = TestClient(app)
    client.post("/admin/reset")
    return client


def test_a_declined_card_saves_nothing(payments):
    assert payments.post("/authorize", json={**PAYMENT, "card": "4000-0002"}).status_code == 402
    assert payments.get("/count/1").json() == {"count": 0}


def test_the_same_key_twice_is_one_payment(payments):
    payments.post("/authorize", json=PAYMENT)
    payments.post("/authorize", json=PAYMENT)
    assert payments.get("/count/1").json() == {"count": 1}


def test_capture_writes_one_event_even_when_repeated(payments):
    payments.post("/authorize", json=PAYMENT)
    payments.post("/capture", json={"key": PAYMENT["key"]})
    payments.post("/capture", json={"key": PAYMENT["key"]})
    assert payments.get("/outbox").json() == {"saved": 1, "published": 0}
    assert payments.get("/status/1").json() == {"status": "captured"}


def test_when_down_it_refuses_everything_but_admin(payments):
    payments.post("/admin/down", json={"down": True})
    assert payments.post("/authorize", json=PAYMENT).status_code == 503
    assert payments.post("/admin/down", json={"down": False}).status_code == 200
