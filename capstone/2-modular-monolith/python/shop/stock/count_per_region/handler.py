from shop.platform.db import as_module
from shop.stock.storage import layout


def count_per_region(db):
    # The change that broke checkout in chapter 12: stock is counted per region. Here it is a change to
    # one table and to files inside shop/stock, and no other module can tell it happened.
    with as_module(db, "stock"):
        db.execute("""
            ALTER TABLE stock.stock ADD COLUMN region text NOT NULL DEFAULT 'na';
            ALTER TABLE stock.stock DROP CONSTRAINT stock_pkey;
            ALTER TABLE stock.stock ADD PRIMARY KEY (sku, region);
            INSERT INTO stock.stock SELECT sku, 0, 'eu' FROM stock.stock WHERE region = 'na';
        """)
    layout["per_region"] = True
