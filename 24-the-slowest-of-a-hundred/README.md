# 24 · The slowest of a hundred

## The idea

A page that waits for 40 calls is as slow as the slowest of them. A delay that hits one call in a hundred is invisible on every service's dashboard and lands on a third of page loads. You measure it with percentiles for the whole page, and shrink it with hedged requests and less fan-out.

## The story

Ladle & Loom's product page makes 40 calls in parallel. Every service's dashboard says it's fast, and one visitor in three still gets a slow page.

## Run it

```bash
python3 tail.py
dotnet run Tail.cs
```

Both print the same output.

## What it prints

```
One call, as each service's dashboard shows it (100,000 calls):
  average 27 ms   p50 20 ms   p95 30 ms   p99 30 ms   p99.9 933 ms

The page waits for its slowest call (10,000 page loads; slow = over 300 ms):
                        calls slow pages  1-0.99^n        p50        p90        p99
  waits for all             1       1.0%      1.0%      20 ms      29 ms      30 ms
  waits for all            10       9.7%      9.6%      29 ms      30 ms     934 ms
  waits for all            40      32.7%     33.1%      30 ms     832 ms     983 ms
  waits for all           100      62.9%     63.4%     586 ms     932 ms     994 ms
  hedged after 50 ms       40       0.4%         -      30 ms      75 ms      80 ms   +1.0% calls
```

## Try it

change the slow chance from 1 in 100 to 1 in 1,000 (`% 1000 == 0`). How slow is the 40-call page now? Then set `HEDGE_AFTER_MS` to 20: how many extra calls does hedging send, and why?
