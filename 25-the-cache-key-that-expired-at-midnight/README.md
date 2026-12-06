# 25 · The cache key that expired at midnight

## The idea

When a popular cache entry expires at a busy moment, every request that misses rebuilds it at once and the database drowns in copies of one query. This is a cache stampede. The fixes: let one request rebuild while the others wait, keep serving the old value during the rebuild, or rebuild before it expires.

## The story

The Winter Market sale opens at midnight at Ladle & Loom. The sale banner's cache entry expires at the same moment, five thousand requests run the same slow query, and checkout is broken for eleven minutes.

## Run it

```bash
python3 stampede.py
dotnet run Stampede.cs
```

Both print the same output.

## What it prints

```
Winter Market, midnight: the banner key expires; 2,500 pages a second; 80 connections, 8 cores

1. no protection (the incident)
  pages rendered                27,500
  banner queries run             4,827
  pages given the old banner         0
  slowest page waited          118,754 ms
  checkout query took           29,719 ms
  database busy until          120,682 ms after midnight

2. no protection, 400 connections (the first thing we tried)
  pages rendered                27,500
  banner queries run            23,495
  pages given the old banner         0
  slowest page waited          578,057 ms
  checkout query took           30,341 ms
  database busy until          587,418 ms after midnight

3. single-flight
  pages rendered                27,500
  banner queries run                 1
  pages given the old banner         0
```

(Trimmed: the first 22 of 41 lines.)

## Try it

set `EARLY_WINDOW = 0` and run strategy 5. What happens, and why does it now look like strategy 3? Then set `QUERY_WORK = 20_000` (a 20 ms query): how much smaller is the unprotected stampede?
