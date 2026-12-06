"""Tests for the saga, with stand-ins for the other two services. They check the decisions: what is
undone, and in what order, when a step fails. Needs the storefront's own database only."""
import pytest

from app.admin.route import SCHEMA
from app.checkout import saga
from app.db import connect
from app.payment_events import consumer
from app.sales_report import read_model


class FakeServices:
    def __init__(self, reserve=200, authorize=200):
        self.answers = {"/reserve": reserve, "/authorize": authorize}
        self.seen = []

    def stock(self, path, body=None):
        self.seen.append(path)
        return self.answers.get(path, 200), {}

    def payments(self, path, body=None):
        self.seen.append(path)
        return self.answers.get(path, 200), {}


@pytest.fixture
def db():
    with connect() as connection:
        connection.execute(SCHEMA)
        yield connection


def order_status(db, order_id):
    return db.execute("SELECT status FROM orders WHERE order_id = %s", (order_id,)).fetchone()[0]


def test_a_good_checkout_reserves_then_authorizes_then_captures(db):
    services = FakeServices()
    assert saga.run(db, services, 1, "maya", "LL-POUR-SET", "4242") == "confirmed"
    assert services.seen == ["/reserve", "/authorize", "/capture"]
    assert order_status(db, 1) == "confirmed"


def test_sold_out_never_touches_the_card(db):
    services = FakeServices(reserve=409)
    assert saga.run(db, services, 1, "maya", "LL-POUR-SET", "4242") == "sold out, not charged"
    assert services.seen == ["/reserve"]
    assert order_status(db, 1) == "cancelled"


def test_a_declined_card_releases_the_stock(db):
    services = FakeServices(authorize=402)
    assert saga.run(db, services, 1, "leo", "LL-OAK-LADLE", "4000-0002") == "card declined, nothing reserved"
    assert services.seen == ["/reserve", "/authorize", "/release"]


def test_payments_unreachable_releases_the_stock(db):
    services = FakeServices(authorize=None)
    assert saga.run(db, services, 1, "maya", "LL-OAK-LADLE", "4242").startswith("payments unavailable")
    assert services.seen[-1] == "/release"
    assert order_status(db, 1) == "cancelled"


def test_every_saga_ends_with_a_finished_line_in_the_log(db):
    saga.run(db, FakeServices(authorize=402), 1, "leo", "LL-OAK-LADLE", "4000-0002")
    last = db.execute("SELECT outcome FROM checkout_sagas WHERE order_id = 1 ORDER BY at DESC, step LIMIT 1").fetchone()[0]
    assert last == "finished"


def test_an_old_event_never_replaces_a_newer_one(db):
    read_model.apply(db, [(2, 7, "refunded", 6450, 3)])
    read_model.apply(db, [(1, 7, "captured", 6450, 2)])
    assert read_model.totals(db) == (0, 0)
    assert read_model.position(db) == 2


def test_a_payment_event_from_the_broker_updates_the_report(db):
    body = b'{"event_id": 1, "order_id": 7, "status": "captured", "amount_cents": 6450, "version": 2}'
    assert consumer.handle(db, body) == "applied"
    assert consumer.handle(db, body) == "applied"
    assert read_model.totals(db) == (1, 6450)


def test_a_message_that_cannot_be_read_is_dead_lettered(db):
    assert consumer.handle(db, b"this is not a payment event") == "dead-letter"
    assert consumer.handle(db, b'{"order_id": 7}') == "dead-letter"
    assert read_model.totals(db) == (0, 0)
