# 10 · Electing a leader

## The idea

A standby that promotes itself when it can't reach the primary will one day be wrong: the primary was fine and only the network between them had failed. Then there are two primaries. The cure is to let a majority of an odd number of voters choose the leader, so that the side of a split without a majority can't elect anyone or confirm anything.

## The story

Ladle & Loom's standby database has a watchdog that promotes it when the primary stops answering. On a Thursday evening the network between them drops for a few minutes. Both servers take orders, and each ends up with orders the other has never seen.

## Run it

```bash
python3 election.py
dotnet run Election.cs
```

Both print the same output.

## What it prints

```
Ladle & Loom: who is the primary database?

A. Two database servers and a watchdog (what we had)
  t=    0 ms  db-1 is primary; db-2 copies it; a watchdog on db-2 checks db-1 every 100 ms
  t=1,000 ms  network split: zone 1 and zone 2 can't reach each other
  t=1,200 ms  db-2's watchdog: 3 checks missed -> promotes db-2, points the primary name at it
  t=4,000 ms  network healed
  orders confirmed by db-1: 14   by db-2: 4   told sold out: 25   failed: 1
  linen throws: 14 in stock, 18 sold -> oversold by 4
  primaries after the network healed: db-1, db-2   <- split brain

B. Three voters, Raft-style elections (the fix)
  t=  210 ms  db-2 times out -> asks for votes in term 1 -> 3 of 3 -> leader
  t=1,000 ms  db-2 (the leader) crashes
  t=1,150 ms  db-3 times out -> asks for votes in term 2 -> 2 of 3 -> leader
  t=2,000 ms  db-2 restarts as a follower, still in term 1
  t=3,000 ms  network split: zone 3 (db-3, the leader) is cut off
  t=3,120 ms  db-1 times out -> asks for votes in term 3 -> 2 of 3 -> leader
  t=6,000 ms  network healed
  t=6,000 ms  db-3 hears from term 3's leader -> steps down to follower
  t=6,000 ms  db-3 copies term 3's log; drops 15 unconfirmed orders
  orders confirmed: 82   not confirmed (asked to retry): 15   refused (no leader): 8   confirmed then lost: 0
```

(Trimmed: the first 22 of 33 lines.)

## Try it

in `election.py`, set `self.majority = 1` in `Cluster` and run it again. What happens during the split? How many orders does each side confirm, and how many are lost when they rejoin?
