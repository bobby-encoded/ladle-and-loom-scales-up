"""The scripted day for build 3. It is only an HTTP client: it talks to the three running services and
prints what happened. It works the same against the Python services and the C# ones, because they
offer the same HTTP interface.

Start the services first (see the README), then:  python3 day.py
"""
import json
import os
import time
import urllib.request

STOREFRONT = os.environ.get("STOREFRONT_URL", "http://localhost:55450")
STOCK = os.environ.get("STOCK_URL", "http://localhost:55451")
PAYMENTS = os.environ.get("PAYMENTS_URL", "http://localhost:55452")
DECLINED_CARD = "4000-0002"


def call(url, body=None):
    data = json.dumps(body).encode() if body is not None else None
    request = urllib.request.Request(url, data=data, method="POST" if body is not None else "GET",
                                     headers={"Content-Type": "application/json"})
    with urllib.request.urlopen(request, timeout=10) as response:
        return json.loads(response.read() or b"{}")


def checkout(order_id, customer, sku, card):
    return call(STOREFRONT + "/checkout", {"order_id": order_id, "customer": customer, "sku": sku, "card": card})


def order_page(order_id):
    return call(f"{STOREFRONT}/orders/{order_id}/page")["page"]


def sales_report():
    return call(STOREFRONT + "/reports/sales")["report"]


def stock_levels():
    return call(STOCK + "/levels")["levels"]


def wait_until(is_true, what):
    # Events travel through the broker in the background, so "has it arrived yet?" is a real question.
    # Ask until the answer is yes, with a limit. Sleeping for a fixed time and hoping is how tests
    # become unreliable.
    for _ in range(100):
        if is_true():
            return
        time.sleep(0.1)
    raise SystemExit(f"gave up waiting for {what}")


def events_published():
    return call(PAYMENTS + "/outbox")["published"]


def read_model():
    return call(STOREFRONT + "/read-model")


if __name__ == "__main__":
    for service in (STOREFRONT, STOCK, PAYMENTS):
        call(service + "/admin/reset", {})

    print("Build 3: three services over HTTP, three databases, a saga for each checkout\n")
    first = checkout(3141, "maya", "LL-POUR-SET", "4242-0001")
    print("  3141  maya buys a pour-over set      ->", first["result"])
    print("  2718  leo buys the last linen throw  ->", checkout(2718, "leo", "LL-LINEN-THROW", "4242-0002")["result"])
    print("  2719  maya wants a linen throw too   ->", checkout(2719, "maya", "LL-LINEN-THROW", "4242-0001")["result"])
    print("  2720  leo's card is declined         ->", checkout(2720, "leo", "LL-OAK-LADLE", DECLINED_CARD)["result"])
    wait_until(lambda: events_published() == 2 and read_model()["position"] == 2, "the payment events to arrive")
    print()
    print("  order page   ", order_page(3141))
    print("  sales report ", sales_report())
    print("  stock        ", stock_levels())
    print("  orders       ", call(STOREFRONT + "/orders/confirmed")["count"], "confirmed")
    print()
    print(f"  payment events through the broker: {events_published()} published, {read_model()['position']} applied to the sales report")
    call(PAYMENTS + "/admin/publish-garbage", {})
    wait_until(lambda: read_model()["dead_lettered"] == 1, "the unreadable message to be set aside")
    print("  a message the storefront can't read arrives -> dead-lettered:", read_model()["dead_lettered"],
          "| sales report:", sales_report())
    call(PAYMENTS + "/authorize", {"key": "order-3141-payment", "order_id": 3141, "card": "4242-0001", "amount_cents": 6450})
    print("  order 3141's payment is sent again with the same key -> payment rows for that order:",
          call(PAYMENTS + "/count/3141")["count"])
    call(PAYMENTS + "/admin/down", {"down": True})
    print("  the payments service goes down")
    print("  2721  maya buys an oak ladle         ->", checkout(2721, "maya", "LL-OAK-LADLE", "4242-0001")["result"])
    print("  order page   ", order_page(3141))
    print("  sales report ", sales_report(), "(from the read model, no call to payments)")
    print("  stock        ", stock_levels())
    call(PAYMENTS + "/admin/down", {"down": False})
    print()
    print(f"  network calls in one checkout: {first['network_calls']}   databases: 3   things to deploy: 3")
    print("  a change to the stock table can break: the stock service, and nothing else")
