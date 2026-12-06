namespace Shop.Platform;

static class Schema
{
    // One schema per module, owned by that module's role. Nobody else has rights on it.
    //
    // Notice what is missing compared with build 1: the foreign keys between modules. stock.sku no
    // longer REFERENCES catalogue.products, and orders.sku doesn't either. Every such key ties two
    // modules together inside the database, and each has to be cut before a module can move out.
    public const string Sql = """
        DROP SCHEMA IF EXISTS catalogue, ordering, stock, payments CASCADE;
        CREATE SCHEMA catalogue AUTHORIZATION catalogue_module;
        CREATE SCHEMA ordering  AUTHORIZATION ordering_module;
        CREATE SCHEMA stock     AUTHORIZATION stock_module;
        CREATE SCHEMA payments  AUTHORIZATION payments_module;

        CREATE TABLE catalogue.products (sku text PRIMARY KEY, name text NOT NULL, price_cents int NOT NULL);
        CREATE TABLE stock.stock        (sku text PRIMARY KEY, qty int NOT NULL CHECK (qty >= 0));
        CREATE TABLE ordering.orders    (order_id int PRIMARY KEY, customer text NOT NULL, sku text NOT NULL,
                                         total_cents int NOT NULL, status text NOT NULL);
        CREATE TABLE payments.payments  (order_id int PRIMARY KEY, amount_cents int NOT NULL, status text NOT NULL);
        ALTER TABLE catalogue.products OWNER TO catalogue_module;
        ALTER TABLE stock.stock        OWNER TO stock_module;
        ALTER TABLE ordering.orders    OWNER TO ordering_module;
        ALTER TABLE payments.payments  OWNER TO payments_module;

        INSERT INTO catalogue.products VALUES ('LL-POUR-SET', 'Ceramic pour-over set', 6450),
                                              ('LL-LINEN-THROW', 'Linen throw blanket', 11900),
                                              ('LL-OAK-LADLE', 'Oak ladle', 2400);
        INSERT INTO stock.stock VALUES ('LL-POUR-SET', 3), ('LL-LINEN-THROW', 1), ('LL-OAK-LADLE', 5);
        """;
}
