# 02 · What the database is doing on disk

## The idea

Databases store data in one of two broad ways. A B-tree updates data in place, which makes reads quick and every write a little expensive. An LSM tree appends writes and merges them later, which makes writes cheap and reads do more work. A write-heavy table on the wrong one slows everything that shares its disk.

## The story

Ladle & Loom starts recording every view, click and cart change in a new table with several indexes. Checkout gets slow on a Thursday evening, and nothing about checkout had changed.

## Run it

```bash
python3 engines.py
dotnet run Engines.cs
```

Both print the same output.

## What it prints

```
Ladle & Loom order events: 20,000 inserts in random key order

B-tree (pages of 50 keys, updated in place)
  separate disk writes         21,150   (random: a different page each time)
  keys written                744,469   (37.2 per insert)
  pages read per lookup             3

LSM tree (memtable of 1,000, merge at 4 segments)
  separate disk writes             27   (sequential: flushes and merges)
  keys written                108,997   (5.4 per insert)
  segments checked per read      1.95   (2 segments on disk)
  after one more merge           1.00
```

## Try it

set `MERGE_AT` to 10 in the code. What happens to "segments checked per read" and to "keys written"? That's the real trade-off in tuning compaction.
