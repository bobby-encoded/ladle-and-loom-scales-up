# 30 · Keeping a bad deploy to one corner

## The idea

Some bad changes and bad inputs will always get through. What you can decide in advance is how far one of them can
reach before somebody notices: the blast radius. There are three ways to shrink it. Send every change out in stages
with an automatic check. Deploy new features switched off and release them to a few customers at a time. And split the
fleet into cells, independent copies of the stack with each customer pinned to one, so that nothing can touch
everybody.

## The story

At Ladle & Loom a typo in a settings file sets the checkout rate limit's refill to zero. The file reaches every server
in both regions in twenty seconds, and every checkout fails for 22 minutes. A month later, with no change made by
anyone, one maker's malformed upload crashes each server that handles it, and the retries carry it across the whole
fleet.

## What it builds

| Part | What it shows |
|---|---|
| A bad change | The same breaking change sent out four ways, counted with a working automatic check and without one |
| A bad customer | Requests that crash the server handling them, against one shared pool and against four cells |

## Run it

```bash
python3 blast_radius.py
dotnet run BlastRadius.cs
```

Both print the same output.

## What it prints

```
A change that breaks every checkout it reaches. 400 checkouts a minute
                                           the check catches it      the check misses it; a person notices after 22 min
  how the change goes out                  failed   stopped after    failed   most customers it reached
  everywhere at once                          400      1 min         8800       100%
  in stages: 5%, 25%, 50%, 100%                20      1 min         1600        50%
  one cell of four, then wait a day           100      1 min         2200        25%
  one cell, in stages inside the cell           5      1 min          400      12.5%

One customer whose requests crash the server that handles them. 12 servers, a crashed one takes 60 s to come back
                                           seconds all its servers were down   customers never affected
  one pool: any server takes any customer                    96 of 120                       0%
  four cells of three servers                              114 of 120                      75%
```

A working check is worth the most: even "everywhere at once" falls from 8,800 failed checkouts to 400. The right-hand
columns are what's left when the check can't see the failure. Stages still let it reach half the customers. A cell
stops it at a quarter, however long it takes someone to notice.

In the second table, cells don't make the problem smaller. They decide who has it: the bad customer's own cell is down
for longer, and three quarters of customers are never touched.

## How it works

- **A rollout plan** is a list of how many customers the change reaches and for how long. Stages last 10 minutes each.
- **The check** stops the rollout once it has seen 5 failed checkouts. When it "misses", the rollout runs on its timer
  until a person notices at 22 minutes.
- **The bad customer** sends one request a second. Each lands on a server that is up, picked from a fixed seed, and
  that server is down for the next 60 seconds. In one pool it can reach all 12 servers. In cells it can reach 3.

## Try it

Set `BAKE_MINUTES` to 2 and look at what the stages are worth when the check misses. Then set `CHECK_NEEDS_FAILURES`
to 50 and compare the left-hand columns.
