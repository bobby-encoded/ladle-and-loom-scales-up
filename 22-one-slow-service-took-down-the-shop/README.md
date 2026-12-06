# 22 · One slow service took down the shop

## The idea

A service that is slow is more dangerous than one that is down, because everything that calls it waits. Three tools stop one slow dependency from taking everything with it: a timeout on every call, a bulkhead that gives the important path workers of its own, and a circuit breaker that stops calling a dependency while it's failing.

## The story

The recommendations service at Ladle & Loom slows to five seconds a call. Product pages and checkout share one pool of workers, every worker ends up waiting on a box of suggestions, and nobody can pay.

## Run it

```bash
python3 breakers.py
dotnet run Breakers.cs
```

Both print the same output.

## What it prints

```
One minute: 60 product pages and 5 checkout steps a second; recommendations take 5 s from 10 s to 40 s

1. one pool of 40 workers, no timeout
  checkout  done   208   lost    92   slowest  15.2 s
  pages     done 2,583   lost 1,017   slowest  15.0 s
  calls to recommendations 2,791   shown without the widget 0   breaker opened 0

2. one pool of 40 workers, 1 s timeout
  checkout  done   273   lost    27   slowest  11.2 s
  pages     done 3,396   lost   204   slowest  11.0 s
  calls to recommendations 3,669   shown without the widget 0   breaker opened 0

3. bulkhead (30 pages + 10 checkout), 1 s timeout
  checkout  done   300   lost     0   slowest   1.3 s
  pages     done 3,222   lost   378   slowest  11.0 s
  calls to recommendations 3,522   shown without the widget 0   breaker opened 0

4. bulkhead + 1 s timeout + circuit breaker
  checkout  done   300   lost     0   slowest   1.3 s
  pages     done 3,600   lost     0   slowest   1.1 s
  calls to recommendations 1,931   shown without the widget 1,969   breaker opened 5
```

## Try it

give the bulkhead 34 workers for pages and 6 for checkout (setup 3). What happens to checkout, and what does that tell you about sizing bulkheads? Then set `TRIP_AFTER` to 50: how much later does the breaker open, and what does it cost?
