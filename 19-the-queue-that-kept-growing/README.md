# 19 · The queue that kept growing

## The idea

A queue never says no, so overload doesn't show up as errors. It shows up as waiting. You measure how far behind a consumer is, let a slow part tell a fast part to slow down (backpressure), keep urgent messages out from behind bulk ones, and scale consumers on the queue, up to the limit of whatever they call next.

## The story

Ladle & Loom sends a newsletter to 210,000 subscribers through the same queue as its order emails. Order confirmations arrive three hours late, and customers who think their order failed place it again.

## Run it

```bash
python3 email_queue.py
dotnet run EmailQueue.cs
```

Both print the same output.

## What it prints

```
Newsletter: 210,000 emails at 5:00 pm. Order emails: 30 a minute until 9:00 pm.
One worker sends 300 a minute; the provider accepts 1,500 a minute.

1. one queue, 4 workers (what happened on Friday)
   time       queued  workers   oldest order email waiting
   5:30 pm   174,900        4   30 min
   6:00 pm   139,800        4   1 h 0 min
   6:30 pm   104,700        4   1 h 30 min
   7:00 pm    69,600        4   2 h 0 min
   7:30 pm    34,500        4   2 h 30 min
   8:00 pm         0        4   0 min
   worst wait for an order email: 2 h 56 min
   most messages queued: 210,030   newsletter finished: 7:55 pm   rejected by the provider: 0

2. one queue, 40 workers (the first thing we tried)
   time       queued  workers   oldest order email waiting
   5:30 pm   165,900       40   30 min
   6:00 pm   121,800       40   1 h 0 min
   6:30 pm    77,700       40   1 h 30 min
   7:00 pm    33,600       40   2 h 0 min
   7:30 pm         0       40   0 min
   8:00 pm         0       40   0 min
```

(Trimmed: the first 22 of 35 lines.)

## Try it

set `PROVIDER_LIMIT` to 3,000 and run again. How many workers does option 3 use now, and when does the newsletter finish? Then set `BULK_BOUND` to 210,000: what happens to the order emails, and why don't they get worse?
