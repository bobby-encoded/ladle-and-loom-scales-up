# 17 · "Shipped" before "paid"

## The idea

A message broker keeps messages in order only inside one partition, and the partition is chosen by the message's key. Events that must stay in order need the same key, chosen once and used by every service that publishes them. Because that promise sits between teams, it's written down as a contract and tested.

## The story

The payments service at Ladle & Loom starts keying its events by payment ID. One order's events now land on different partitions, and leo gets the email saying his throw has shipped before the one saying his payment was received.

## Run it

```bash
python3 ordering.py
dotnet run Ordering.cs
```

Both print the same output.

## What it prints

```
The email service, Monday 18:00 to Tuesday 18:00: 4 partitions; one consumer stuck from Mon 21:05 to Tue 15:25

1. payments keys by payment ID (as deployed)
  leo, order 2718: Mon 21:12 placed  Tue 14:40 shipped  Tue 15:25 paid   <- out of order
  orders with emails out of order: 113 of 371
  emails more than an hour late:   181 of 1050

2. one partition for everything
  leo, order 2718: Tue 15:25 placed  Tue 15:25 paid  Tue 15:37 shipped
  orders with emails out of order: 0 of 371
  emails more than an hour late:   732 of 1050

3. every event keyed by order ID
  leo, order 2718: Mon 21:12 placed  Mon 21:12 paid  Tue 14:40 shipped
  orders with emails out of order: 0 of 371
  emails more than an hour late:   180 of 1050

Contract check: every order event is keyed by its order ID
  orders       order-placed      key=9001      ok
  payments v2  payment-captured  key=pay-9001  FAIL: key must be the order ID
  payments v3  payment-captured  key=9001      ok
  orders       order-shipped     key=9001      ok
```

## Try it

change `PARTITIONS` to 8. Is leo still out of order in option 1? (The payment key's partition moves.) How many orders are out of order? Then key every event by customer instead of order: what changes, and what could go wrong on the Winter Market sale?
