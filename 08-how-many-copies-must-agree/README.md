# 08 · How many copies must agree?

## The idea

When data lives on several copies, each write waits for some of them (W) and each read asks some of them (R), out of N in total. If R + W is greater than N, every read overlaps the latest write. If it isn't, a read can miss it. You choose R and W per kind of request, by what a stale answer would cost.

## The story

Ladle & Loom keeps prices on three copies, two in North America and one in Europe. A price change waits for one copy and a read asks one copy. On a Sunday morning European shoppers see yesterday's price for the linen duvet cover, and six of them pay the new one.

## Run it

```bash
python3 quorum.py
dotnet run Quorum.cs
```

Both print the same output.

## What it prints

```
Part 1: N = 3 copies. Which mixes of W and R can miss the latest write?

W  R  R+W>N  stale reads (worst case)  read in EU  write in NA  one copy down
1  1  no     6 of 9                    2 ms        1 ms         reads ok, writes ok
1  2  no     3 of 9                    90 ms       1 ms         reads ok, writes ok
2  1  no     3 of 9                    2 ms        2 ms         reads ok, writes ok
2  2  yes    0 of 9                    90 ms       2 ms         reads ok, writes ok
1  3  yes    0 of 3                    91 ms       1 ms         reads FAIL, writes ok
3  1  yes    0 of 3                    2 ms        90 ms        reads ok, writes FAIL

Part 2: the night of the incident
  the duvet is $199 (version 1) on every copy; at midnight it goes back to $249 (version 2)
  the link to Europe is down from 11:50 pm to 4:10 am: eu-1 misses the write and never gets it

  W=1 R=1  (what we ran)
    midnight write: ok
    9:12 am read in Europe: $199 from eu-1  <- yesterday's price
  W=3 R=1  (the first thing we tried)
    midnight write: FAILED, 2 of 3 copies answered
    9:12 am read in Europe: $199 from eu-1  <- yesterday's price
  W=2 R=1  (W=2 alone)
    midnight write: ok
```

(Trimmed: the first 22 of 27 lines.)

## Try it

set `N` to 5 copies (add `na-3` and `eu-2`). Which W and R give zero stale reads while two copies are down?
