"""The ordering module's interface."""
from shop.ordering.checkout.handler import checkout, confirmed_count
from shop.ordering.old_cart_check.handler import cart_check_the_old_way
from shop.ordering.order_page.handler import order_page

__all__ = ["checkout", "confirmed_count", "order_page", "cart_check_the_old_way"]
