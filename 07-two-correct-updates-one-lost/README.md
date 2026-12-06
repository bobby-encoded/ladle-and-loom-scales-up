# 07 · Two "correct" updates, one lost

## The idea

Two people read the same number, each changes it, and each writes it back. Both saves succeed and one change is gone. This is a lost update, and wrapping the steps in a transaction doesn't prevent it at the default isolation level. Four things do: a single atomic statement, a row lock, a version check, or a stricter isolation level with a retry.

## The story

At Ladle & Loom the owner adds 30 linen throws from a delivery while support writes off 12 damaged ones. The table should say 58. It says 70, and two days later four orders are taken for throws that aren't on the shelf.

## Run it

```bash
python3 lost_update.py
dotnet run LostUpdate.cs
```

Both print the same output.

## What it prints

```
LL-LINEN-THROW: 40 in stock. The owner adds 30 (a delivery); support writes off 12 (damaged).
Done one after the other, the answer is 58.

1. read, change in the app, write back (inside BEGIN ... COMMIT, READ COMMITTED)
  owner    SELECT qty              -> 40
  support  SELECT qty              -> 40
  support  UPDATE SET qty = 28     (40 - 12)   COMMIT
  owner    UPDATE SET qty = 70     (40 + 30)   COMMIT
  final: 70   expected: 58   LOST UPDATE: the write-off vanished; 12 throws that don't exist are for sale

2. atomic update: let the database do the arithmetic
  owner    UPDATE SET qty = qty + 30  -> 70   (row locked)
  support  UPDATE SET qty = qty - 12  ... waits for the row lock
  owner    COMMIT
  support  (lock granted) qty = 70 - 12 -> 58   COMMIT
  final: 58   expected: 58   ok

3. SELECT ... FOR UPDATE: lock the row while you decide
  owner    SELECT qty FOR UPDATE   -> 40   (row locked)
  support  SELECT qty FOR UPDATE   ... waits for the row lock
  owner    UPDATE SET qty = 70     (40 + 30)   COMMIT
  support  (lock granted)          -> 70
```

(Trimmed: the first 22 of 42 lines.)

## The lab (real Postgres)

One Postgres, two real connections changing the same row. The same five cases, against the real database.

```bash
cd lab
docker compose up -d --wait
uv run stock_lab.py         # Python
dotnet run StockLab.cs      # C#
docker compose down -v      # when you're done
```

Expected: case 1 ends at `70` (`LOST UPDATE`); cases 2 and 3 show the second session `still waiting after 1 s: True` until the first commits; case 4 shows `0 rows` and a retry; case 5 shows `40001: could not serialize access due to concurrent update` and a retry. Cases 2 to 5 end at `58`.

## Try it

in the lab, change case 1 to `BEGIN ISOLATION LEVEL SERIALIZABLE` and run it. Then add a third session that writes off 5 more throws, interleaved between the other two, and check each fix still ends at 53.
