# 21 · Retrying made it worse

## The idea

A retry is a second request sent at the moment the other side is weakest. Done carelessly, by every client at once, retries turn a ten-second blip into a twenty-minute outage. Three things fix it together: exponential backoff, jitter, and a budget for the total number of retries. Each one alone isn't enough.

## The story

Ladle & Loom's card provider freezes for ten seconds on a Thursday evening. The storefront and the payments service both retry at once, the flood keeps the provider down, and checkout is out for twenty minutes.

## Run it

```bash
python3 retries.py
dotnet run Retries.cs
```

Both print the same output.

## What it prints

```
2,400 payments in one minute; the provider takes 100/s and falls over above 200/s
Each character is one second:  . fine   # some calls turned away   ~ frozen   X down

=== the provider freezes for 3 seconds ===

1. retry right away, at two layers (up to 16 calls a payment)
  .....~~~XXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXX
  calls 34,860   busiest second 1,276   crashes 25   paid 204   not paid 2,196

2. exponential backoff, no jitter (2 s, 4 s, 8 s)
  .....~~~..XXX.XXX.#...XXX...................................
  calls 3,036   busiest second 164   crashes 3   paid 2,276   not paid 124

3. exponential backoff + full jitter
  .....~~~##..................................................
  calls 2,544   busiest second 109   crashes 0   paid 2,400   not paid 0

4. backoff + jitter + retry budget (about 1 retry per 10 calls)
  .....~~~#...................................................
  calls 2,453   busiest second 73   crashes 0   paid 2,330   not paid 70

=== the provider freezes for 10 seconds ===
```

(Trimmed: the first 22 of 38 lines.)

## Try it

set `BUDGET_EARN` to 3 (about one retry per three calls). How many payments go through in the long freeze, and does the provider crash? Then drop the budget and set `BASE_TICKS` to 50: what does a longer first wait buy, and what does it cost a waiting customer?
