# 16 · Charged twice for one linen throw

## The idea

A message broker delivers every message at least once, which means sometimes twice. You can't stop that, so you make handling a message twice harmless. An idempotency key names the action (this order's payment), is claimed once with a unique insert, and is passed all the way to the card provider, so a repeat does nothing.

## The story

leo buys a linen throw at Ladle & Loom. The card provider takes 34 seconds to answer, the broker gives the message to a second worker after 30, and leo is charged $119.00 twice.

## Run it

```bash
python3 idempotency.py
dotnet run Idempotency.cs
```

Both print the same output.

## What it prints

```
A normal autumn day: 400 take-payment messages, delivered at least once
  slow: 4, lost ack: 3, crash after: 1, crash before: 4

1. charge on every delivery
  deliveries                          412
  card charges taken                  408
  customers charged twice               8   <- rule 1 broken
  orders never charged                  0
  money taken, no payment record        0
  charges on leo, order 2718            2   ($238.00)

2. check for a payment row, then charge
  deliveries                          412
  card charges taken                  405
  customers charged twice               5   <- rule 1 broken
  orders never charged                  0
  money taken, no payment record        0
  charges on leo, order 2718            2   ($238.00)

3. ack on receipt (at most once)
  deliveries                          400
  card charges taken                  396
```

(Trimmed: the first 22 of 34 lines.)

## Try it

in `with_idempotency_key`, stop passing `key` to `provider.charge`. Which kind of message now charges twice? Then raise "crash after" from 5 per thousand to 50 and compare strategies 2 and 4.
