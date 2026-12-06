# 05 · 

## The idea

When one database can't take all the writes, you split the data across several (shards). The hard part is choosing what to split by. The key has to match how you query, and your biggest single key decides your worst day, because no hash can spread one key across two shards.

## The story

Ladle & Loom Market opens to 3,000 makers whose stock tools sync every minute. Writes swamp the database on launch morning, and one linen mill turns out to be 30% of all of them.

## Run it

```bash
python3 shards.py
dotnet run Shards.cs
```

Both print the same output.

## What it prints

```
Ladle & Loom Market: 3,566 writes/s in total; one shard handles 1,200

1. shard by maker
  shard 0          625 writes/s
  shard 1          625 writes/s
  shard 2        1,691 writes/s   <- over capacity
  shard 3          625 writes/s
  busiest / average: 1.90   shards for one maker's stock page: 1

2. shard by maker + product
  shard 0          891 writes/s
  shard 1          891 writes/s
  shard 2          891 writes/s
  shard 3          891 writes/s
  busiest / average: 1.00   shards for one maker's stock page: 4

3. shard by maker, the mill on its own shard
  shard 0          625 writes/s
  shard 1          625 writes/s
  shard 2          624 writes/s
  shard 3          625 writes/s
  shard mill     1,067 writes/s
  busiest / average: 1.50   shards for one maker's stock page: 1
```

## Try it

change `MILL_SKUS` to 300,000. Which strategies still work? What would you do with a tenant bigger than one shard?
