"""How the storefront talks to the other services. This is the only file that knows their addresses."""
import os

import httpx2

STOCK_URL = os.environ.get("STOCK_URL", "http://localhost:55451")
PAYMENTS_URL = os.environ.get("PAYMENTS_URL", "http://localhost:55452")
CALL_TIMEOUT_SECONDS = 2


class Services:
    def __init__(self):
        self.calls = 0

    def call(self, url, body=None):
        # Every network call gets a timeout. Returns (status, payload), or (None, {}) when the other side
        # could not be reached at all, which the caller must treat as "I don't know what happened".
        self.calls += 1
        try:
            response = (httpx2.post(url, json=body, timeout=CALL_TIMEOUT_SECONDS) if body is not None
                        else httpx2.get(url, timeout=CALL_TIMEOUT_SECONDS))
        except httpx2.HTTPError:
            return None, {}
        return response.status_code, response.json() if response.content else {}

    def stock(self, path, body=None):
        return self.call(STOCK_URL + path, body)

    def payments(self, path, body=None):
        return self.call(PAYMENTS_URL + path, body)
