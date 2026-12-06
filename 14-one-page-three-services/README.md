# 14 · One page, three services

## The idea

Once data is split across services, a question that used to be one query has to be put back together. For one thing
looked up by its ID, ask the services that own the pieces and stitch the answers. For anything across many rows (a
report, a filtered list, a search), keep a read model: a table shaped for the question, kept up to date by events from
the owners, so nothing is called when the question is asked. Writing to one model and reading from another is called
CQRS.

## The story

Ladle & Loom's weekly sales report was one SQL join. With payments and stock in their own databases, it loops over
last week's 2,800 orders and asks the payments service about each. It times out, the owner refreshes, and the payments
service spends Monday morning answering the report while checkout waits.

## What it builds

One week of orders and refunds, and the same report answered several ways.

| Part | What it shows |
|---|---|
| The order page | One order by ID: two calls, and the page survives payments being down |
| Report 1 | One network call per order |
| Report 2 | The same, 500 orders per call |
| Report 3 | A read model fed by payment events |
| Feeding the read model | Three kinds of event over a delivery that repeats some events and reorders others |

## Run it

```bash
python3 read_model.py
dotnet run ReadModel.cs
```

Both print the same output.

## What it prints

```
1. ask the services, one call per order
  network calls                      2806
  time, one after another           112.2 s   (the gateway gives up at 30 s)
  calls that failed                     3   (one is enough to lose the report)
  if payments is down                         no report

3. a read model: the report's own table, kept up to date by payment events
  network calls when the report runs    0
  time                                        one query on one table
  events not yet applied at 9:00       12   (the report is $798.00 behind, and says so)
  if payments is down                         the report still answers, as of the last event applied

Feeding the read model: 2918 events arrive, 31 of them twice, 23 refunds ahead of their payment
  a. delta events, added up as they arrive       $181,684.00   off by $2,214.50
  b. state events, the last to arrive wins       $181,040.00   off by $1,570.50
  c. state events with a version, highest wins   $179,469.50   off by $0.00
  the payments service itself                    $179,469.50
```

(Trimmed. The order page and report 2 are in the full output.)

The read model makes no calls when the report runs, so it can't slow the payments service and doesn't need it to be
up. What it costs is freshness: at 9:00 it was 12 events behind.

The last block is the part to remember. A delta event says what changed, so a repeat is counted twice. A state event
says how things stand, so a repeat is harmless, but an old one arriving late overwrites a newer one. A state event with
a version fixes that: the reader keeps the highest version it has seen.

## How it works

- **The week:** 2,800 orders from a fixed seed, 3 in 100 refunded, so both languages see the same week.
- **The network:** every call takes 40 ms and fails 1 time in 1,000. Calls run one after another.
- **The delivery:** 1 event in 100 arrives twice. For about a quarter of refunded orders, the refund arrives before the
  payment.
- **The three totals:** `add_up_deltas`, `last_one_wins` and `highest_version_wins` each read the same delivered
  events.

## Try it

Set `REFUND_FIRST_PER_100` to 0 and see which totals now agree. Then set `DUPLICATES_PER_100` to 0 instead.
