"""The catalogue module's interface. Other modules import this file and nothing else from catalogue."""
from shop.catalogue.product_details.handler import product_details

__all__ = ["product_details"]
