# 23 · Dropping the widget to save the checkout

## The idea

When more work arrives than your servers can do, something will be dropped. Either you choose what, or the overload chooses for you and drops everything, checkout included. Choosing is called load shedding: refuse the least important work first, early and cheaply, and skip requests whose caller has already given up.

## The story

A preview email sends Ladle & Loom's storefront 130% of what its CPUs can do. The queue accepts everything, so every request is late, and maya waits nine seconds at checkout while the servers render a recommendations widget.

## Run it

```bash
python3 shedding.py
dotnet run Shedding.cs
```

Both print the same output.

## What it prints

```
Winter Market preview, 7:00 pm: 2,000 requests/s for 60 s
CPU asked for: 26,000 ms/s; CPU available: 20,000 ms/s (130%); customers give up after 3,000 ms

1. accept everything
                  arrived   on time  gave up   dropped   slowest on-time wait
  checkout          6,000       17%    3,620         0   2,900 ms
  product page     42,000       17%   25,390         0   2,900 ms
  search           18,000       16%   10,900         0   2,900 ms
  widget           54,000       16%   32,770         0   2,900 ms
  CPU spent on customers who had already left: 944 s; still queued at the end: 27,705

2. drop when full
                  arrived   on time  gave up   dropped   slowest on-time wait
  checkout          6,000       80%        0     1,174   400 ms
  product page     42,000       76%        0     9,972   400 ms
  search           18,000       77%        0     4,107   400 ms
  widget           54,000       77%        0    12,318   400 ms
  CPU spent on customers who had already left: 0 s; still queued at the end: 612

3. shed by priority
                  arrived   on time  gave up   dropped   slowest on-time wait
  checkout          6,000      100%        0         0   0 ms
```

(Trimmed: the first 22 of 26 lines.)

## Try it

set `MAX_WAIT_MS` to 2,500 and run again. What happens to the widget's slowest wait and to "gave up"? Then raise checkout to 30 arrivals per step (300 a second): what does priority shedding drop now, and in what order?
