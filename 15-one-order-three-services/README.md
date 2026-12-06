# 15 · One order, three services

## The idea

Once an order touches three services with three databases, there's no single transaction to roll back. You can make everyone wait on a coordinator (two-phase commit), or run the order as a saga: a chain of small steps, each with its own undo, written down so that a crash can't lose your place.

## The story

Ladle & Loom's checkout charges the card and then asks the stock service to reserve. When the stoneware mugs sell out, 33 customers are charged for mugs they won't get, and one more is charged by a server that restarted in the middle.

## Run it

```bash
python3 saga.py
dotnet run Saga.cs
```

Both print the same output.

## What it prints

```
Mug pair restock: 150 in stock, 190 checkouts, every 31st card declined,
a storefront server restarts during checkout 97

1. charge, then reserve (no undo)
  orders confirmed                    150
  cards declined                        6
  refunds issued                        0
  charged for nothing                  34   <- money taken, no mug
  first sold-out order charged       6157

2. charge, then reserve, refund in the same request
  orders confirmed                    150
  cards declined                        6
  refunds issued                       33
  charged for nothing                   1   <- money taken, no mug

3. two-phase commit; the coordinator crashes after everyone votes yes
  orders confirmed                    150
  charged for nothing                   0
  mug stock row locked (seconds)       90   <- in doubt, coordinator down
  checkouts that waited                15   (longest 30 s)
  shoppers who gave up after 30 s      29   <- stuck at the spinner
```

(Trimmed: the first 22 of 48 lines.)

## Try it

move `"authorize payment"` before `"reserve stock"` in `STEPS`. How many sold-out shoppers now get a card hold and a void? Then make the restart happen after `"confirm order"` instead: should recovery go forward or back?
