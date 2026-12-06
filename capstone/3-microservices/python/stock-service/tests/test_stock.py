"""Tests for the stock service alone, against its real database. No other service is running.
Needs: docker compose up -d --wait db   (in the capstone folder)."""
import pytest
from fastapi.testclient import TestClient

from app.main import app


@pytest.fixture
def stock():
    client = TestClient(app)
    client.post("/admin/reset")
    return client


def test_reserving_takes_one(stock):
    assert stock.post("/reserve", json={"order_id": 1, "sku": "LL-POUR-SET"}).status_code == 200
    assert "LL-POUR-SET 2" in stock.get("/levels").json()["levels"]


def test_a_repeated_reserve_takes_nothing_more(stock):
    for _ in range(3):
        stock.post("/reserve", json={"order_id": 1, "sku": "LL-POUR-SET"})
    assert "LL-POUR-SET 2" in stock.get("/levels").json()["levels"]


def test_sold_out_is_refused(stock):
    stock.post("/reserve", json={"order_id": 1, "sku": "LL-LINEN-THROW"})
    assert stock.post("/reserve", json={"order_id": 2, "sku": "LL-LINEN-THROW"}).status_code == 409


def test_release_gives_it_back_once(stock):
    stock.post("/reserve", json={"order_id": 1, "sku": "LL-LINEN-THROW"})
    assert stock.post("/release", json={"order_id": 1}).json() == {"released": True}
    assert stock.post("/release", json={"order_id": 1}).json() == {"released": False}
    assert "LL-LINEN-THROW 1" in stock.get("/levels").json()["levels"]


def test_releasing_something_never_reserved_is_harmless(stock):
    assert stock.post("/release", json={"order_id": 99}).json() == {"released": False}
