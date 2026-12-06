"""The stock module's interface: questions in the caller's words.

"Can I have one?" and "what's left?". How the answer is stored is the stock module's own business, which
is what lets count_per_region change the table without any other module noticing.
"""
from shop.stock.count_per_region.handler import count_per_region
from shop.stock.levels.handler import levels
from shop.stock.reserve.handler import reserve

__all__ = ["reserve", "levels", "count_per_region"]
