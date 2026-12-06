"""The scripted day, as assertions against a real database. Needs: docker compose up -d --wait."""
import pytest

from shop.ordering import api as ordering
from shop.payments import api as payments
from shop.platform import db as platform
from shop.reporting import api as reporting
from shop.stock import api as stock
from shop.stock.storage import layout


@pytest.fixture
def db():
    with platform.connect() as connection:
        platform.reset(connection)
        layout["per_region"] = False
        yield connection


def test_a_sale_takes_stock_and_money(db):
    assert ordering.checkout(db, 3141, "maya", "LL-POUR-SET", "4242-0001") == "confirmed"
    assert "LL-POUR-SET 2" in stock.levels(db)
    assert reporting.sales_report(db) == "1 orders paid, $64.50"


def test_sold_out_charges_nothing(db):
    ordering.checkout(db, 2718, "leo", "LL-LINEN-THROW", "4242-0002")
    assert ordering.checkout(db, 2719, "maya", "LL-LINEN-THROW", "4242-0001") == "sold out, not charged"
    assert payments.status_of(db, 2719) == "none"


def test_a_declined_card_gives_the_stock_back(db):
    assert ordering.checkout(db, 2720, "leo", "LL-OAK-LADLE", payments.DECLINED_CARD) == "card declined, nothing reserved"
    assert "LL-OAK-LADLE 5" in stock.levels(db)
    assert ordering.confirmed_count(db) == 0


def test_the_database_refuses_a_read_across_modules(db):
    assert ordering.cart_check_the_old_way(db, "LL-OAK-LADLE") == "refused by the database (42501)"


def test_stock_can_change_shape_without_breaking_checkout(db):
    stock.count_per_region(db)
    assert ordering.checkout(db, 2721, "maya", "LL-OAK-LADLE", "4242-0001") == "confirmed"
    assert "LL-OAK-LADLE 4" in stock.levels(db)
