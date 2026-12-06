# 11 · The leader that didn't know it was fired

## The idea

A lock with a lease says which worker may write, for a limited time. If the holder is paused, the lease runs out, another worker takes over, and the first one wakes up still believing it holds the lock. A fencing token fixes this: every lock grant gets a bigger number, every write carries it, and the storage refuses any write with a number lower than the highest it has seen.

## The story

Ladle & Loom runs two copies of its stock-sync worker with a lock between them. One is paused for forty seconds by the hosting provider, wakes up, and writes a stock count of 14 over the correct count of 3. Six linen throws are sold that don't exist.

## Run it

```bash
python3 fencing.py
dotnet run Fencing.cs
```

Both print the same output.

## What it prints

```
Ladle & Loom stock sync: lease 15 s, sync-1 paused 40 s

1. lock with a lease only
  6:00:00  sync-1 takes the lock (token 41), reads linen throws = 14
  6:00:01  sync-1's machine is paused for 40 s
  6:00:15  the lease runs out; nobody tells sync-1
  6:00:17  sync-2 takes the lock (token 42), reads 3, writes 3
  6:00:41  sync-1 wakes up, writes 14: accepted   <- an old count over a newer one
  stock table says 14; 3 on the shelf; by 9:30 sold 9, told sold out 0, oversold 6

2. lock with a lease + "do I still hold it?" before writing
  6:00:00  sync-1 takes the lock (token 41), reads linen throws = 14
  6:00:01  sync-1 checks: still the holder? yes
  6:00:01  sync-1's machine is paused for 40 s
  6:00:15  the lease runs out; nobody tells sync-1
  6:00:17  sync-2 takes the lock (token 42), reads 3, writes 3
  6:00:41  sync-1 wakes up, writes 14: accepted   <- an old count over a newer one
  stock table says 14; 3 on the shelf; by 9:30 sold 9, told sold out 0, oversold 6

3. lock with a lease + fencing token checked by the stock table
  6:00:00  sync-1 takes the lock (token 41), reads linen throws = 14
  6:00:01  sync-1's machine is paused for 40 s
```

(Trimmed: the first 22 of 26 lines.)

## Try it

in `fencing.py`, change the fence check to `token <= self.fence` (strictly higher only). Now let `sync-2` write two rows with the same token. What breaks, and why is "at least the highest" the right rule?
