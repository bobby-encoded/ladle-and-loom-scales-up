# 13 · Splitting the database without stopping the shop

## The idea

Moving a table to a new service is safe when every step can be undone, and when the new service has handled real
traffic before anyone depends on it. So the move goes in small steps: run the new service beside the old table, feed it
every write, compare the two until they agree, flip which one is the truth, and remove the old table last. This is
often called expand, migrate, contract.

## The story

Ladle & Loom moves its stock table to a new stock service in one overnight cutover. The shop closes for forty minutes
and reopens on the new service. On Monday the daily stock check reports that all six products have the wrong count: the
new code adds write-offs when it should subtract them. Going back isn't possible, because a day and a half of
reservations exist only in the new database.

## What it builds

One day of stock writes (reservations, deliveries and write-offs), replayed through three ways of moving the table. The
new service has the same bug in every run, and the network drops the same calls in every run.

| Run | What it does |
|---|---|
| 1 | Big bang: close the shop, copy the table, open on the new service |
| 2 | Dual write: the app writes to the old table, then to the new service |
| 3 | Parallel run: the new service replays every write from a log; compare, fix, then flip |

## Run it

```bash
python3 migration.py
dotnet run Migration.cs
```

Both print the same output.

## What it prints

```
1. big bang: close the shop, copy the table, open on the new service
  writes refused while the shop was closed          40
  mismatches found before customers were on it       0
  SKUs with a wrong count when someone noticed       6   (104 units off)
  writes a rollback would lose                     560

3. parallel run: the new service replays every write from a log; compare, fix, then flip
  writes refused while the shop was closed           0
  writes the replay had to retry                    11   (all applied, in order)
  mismatches found before customers were on it       3   (first at write 320, fixed by write 380)
  clean compares in a row before the flip           26
  writes held during the flip, then applied          2
  SKUs with a wrong count at the end                 0
  writes a rollback would lose                       0   (the old table is kept in step for a week)
```

(Trimmed. Run 2, the dual write, ends 126 units off with 9 second writes that never arrived.)

The parallel run meets the same bug and the same bad network as the other two. The network costs it 11 retries and no
data. The bug shows up as a difference in a report, twenty writes into the move, while the old table is still the one
answering customers.

## How it works

- **The day:** 1,200 writes across six products, generated from a fixed seed so both languages see the same day. The
  move starts at write 300 and the switch is at write 900.
- **The bug:** the new service's first version adds the units of a write-off. The old code subtracts them.
- **The compare:** during the parallel run, every 20 writes, the new table is checked against the old one. The first
  difference schedules a fix: a corrected service and a fresh copy of the table, 60 writes later.
- **The flip:** two writes are held while the replay catches up, then applied. After the flip the old table is kept in
  step, so flipping back loses nothing.

## Try it

Set `NETWORK_FAILS_PER_100` to 20 and compare runs 2 and 3. Then set `COMPARE_EVERY` to 200 and see how long the bug
lives before a compare finds it.
