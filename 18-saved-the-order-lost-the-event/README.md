# 18 · Saved the order, lost the event

## The idea

Saving an order and publishing its event are two writes to two different systems, and nothing makes them happen together. Whichever goes first, a crash in between leaves one without the other. The transactional outbox turns them into one write: the event is saved in the same database transaction as the order, and a relay publishes it afterwards.

## The story

Ladle & Loom's checkout saves the order and then publishes "order placed". A restart between the two leaves nine paid orders that no other service ever hears about: no confirmation email, no parcel.

## Run it

```bash
python3 outbox.py
dotnet run Outbox.cs
```

Both print the same output.

## What it prints

```
Tuesday's deploy: 240 checkouts, 3 restarts (3 checkouts in flight each), 6 rejected by the database

1. save, then publish (as deployed)
  maya, order 4471: saved and paid; no event, so no email and no parcel   <- lost
  orders saved: 234   events sent: 225   handled: 225
  lost (order, no event): 9   ghosts (event, no order): 0   repeats dropped: 0

2. publish, then save (the first fix)
  maya, order 4471: "thanks for your order" sent; no order in the database   <- ghost
  orders saved: 225   events sent: 240   handled: 240
  lost (order, no event): 0   ghosts (event, no order): 15   repeats dropped: 0

3. outbox in the same transaction, relay publishes
  maya, order 4471: saved and announced
  orders saved: 234   events sent: 244   handled: 234
  lost (order, no event): 0   ghosts (event, no order): 0   repeats dropped: 10
```

## Try it

set `RELAY_EVERY` to 1 and then to 50. How many repeats get dropped, and why? Then remove the `event_id` check in `consume()` and count the duplicate emails.
