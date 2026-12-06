# 31 · Changing the engine while flying

## The idea

In a running system the old and the new always overlap. Deploys roll out over minutes, so old and new copies of every
service run side by side, and stored events keep their old shape long after the code has moved on. So a shape that
several services share (an event, an API, a database column) is changed in steps that both old and new can live with:
add the new field beside the old, move the readers, and remove the old one last. A compatibility check in the build
refuses the changes that would break a reader.

## The story

Ladle & Loom renames one field in its order event, from `total_cents` to `amount_cents`. Three services read that
event and break in three ways. Email rejects every confirmation. The warehouse handoff stops. The sales report, which
defaulted the missing field to zero, shows no sales since ten o'clock and raises no error.

## What it builds

1,000 order events sent through the rename twice. The producer and the three consumers each deploy at a different
moment, and the sales report is then rebuilt from the log.

| Part | What it shows |
|---|---|
| Run 1 | The rename in one step, with everything deployed "at the same time" |
| Run 2 | Add the new field, move the readers, remove the old field later |
| The check | Each step tested against what the consumers say they read |

## Run it

```bash
python3 schema_change.py
dotnet run SchemaChange.cs
```

Both print the same output.

## What it prints

```
1. rename in one step, and deploy everything "at the same time"
  email: events it could not read (dead-lettered)          25
  shipping: events it could not read (dead-lettered)       45
  reporting: orders counted as $0.00, no error raised      95
  reporting, rebuilt from the log at event 600: orders counted as $0.00   425   ($50,458.50 missing)

2. add the new field, move the readers, remove the old field at event 800
  email: events it could not read (dead-lettered)           0
  shipping: events it could not read (dead-lettered)        0
  reporting: orders counted as $0.00, no error raised       0
  reporting, rebuilt from the log at event 600: orders counted as $0.00     0   ($0.00 missing)

The compatibility check, run in the build before anything is deployed
  rename in one step                      BREAKING    removes total_cents, still read by email, reporting, shipping
  step 1: add amount_cents                compatible  adds amount_cents
  step 3, too early: remove total_cents   BREAKING    removes total_cents, still read by email, reporting, shipping
  step 3, after the readers have moved    compatible  removes total_cents, which no consumer reads any more
```

In run 1 every consumer loses events, and the later it deploys the more it loses. The rebuild is the worst line: the
new reader meets 425 old events in the log and counts each as zero. In run 2 the consumers deploy at the same three
moments and nothing is lost, because every event can be read by every version of every reader.

The check reaches the same verdict before anything is deployed.

## How it works

- **The producer's deploy** covers events 400 to 449, with old and new copies taking turns.
- **The consumers** deploy at events 430, 470 and 520. Before that they read the old field. After it, they read the new
  field (run 1), or the new field with the old as a fallback (run 2).
- **The rebuild** replays the first 600 events with the new reader.
- **The check** compares the fields before and after a change with the fields each consumer has declared it reads. A
  change is breaking when it removes one of those.

## Try it

Set `OLD_FIELD_REMOVED_AT` to 450 and run it. Which consumers break now, and which line of the check predicted it?
