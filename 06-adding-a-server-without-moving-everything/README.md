# 06 · Adding a server without moving everything

## The idea

A cache spread over several servers needs a rule for which server holds which key. The obvious rule, hash the key and take it modulo the number of servers, works until that number changes, and then almost every key moves at once. Consistent hashing puts servers on a ring, with many points each, so a new server takes only its fair share.

## The story

Ladle & Loom adds a fourth cache server on a Thursday evening. Three quarters of the cache goes cold in a moment, every miss lands on the database, and rolling back makes it happen again.

## Run it

```bash
python3 ring.py
dotnet run Ring.cs
```

Both print the same output.

## What it prints

```
Ladle & Loom cache: 100,000 keys, adding cache-4 to three servers
Before: 95% hit rate, 100 database reads/s; the database answers 800/s

1. hash mod N
  keys moved: 75,163 of 100,000 (75.2%)   moved to: cache-1, cache-2, cache-3, cache-4
  keys per server: cache-1 24,951  cache-2 25,100  cache-3 24,973  cache-4 24,976
  busiest / average: 1.00
  hit rate right after: 24%   database reads: 1,528/s   <- over capacity

2. hash ring, 1 point per server
  keys moved: 29,746 of 100,000 (29.7%)   moved to: cache-4
  keys per server: cache-1 34,052  cache-2 5,111  cache-3 31,091  cache-4 29,746
  busiest / average: 1.36
  hit rate right after: 67%   database reads: 665/s

3. hash ring, 160 virtual nodes per server
  keys moved: 25,285 of 100,000 (25.3%)   moved to: cache-4
  keys per server: cache-1 26,128  cache-2 24,562  cache-3 24,025  cache-4 25,285
  busiest / average: 1.05
  hit rate right after: 71%   database reads: 580/s
```

## Try it

set `VIRTUAL_NODES` to 10, then 1,000, and watch busiest / average. Then change the code to *remove* `cache-2` instead of adding `cache-4`: where do its keys go with one point per server, and with 160?
