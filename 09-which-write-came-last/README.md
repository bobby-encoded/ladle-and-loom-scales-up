# 09 · Which write came last?

## The idea

When two writes to the same record meet, something has to decide which one counts. "The one with the later timestamp" trusts clocks on different machines, and those clocks disagree. A logical clock orders writes by what each had already seen. A Lamport counter gets cause and effect right, and a vector clock can also tell you when two writes happened without knowing of each other.

## The story

leo moves house and updates his address at Ladle & Loom. One app server's clock is 3 minutes 40 seconds fast, an older save carries a later timestamp, and his parcel goes to the old address with no error anywhere.

## Run it

```bash
python3 clocks.py
dotnet run Clocks.cs
```

Both print the same output.

## What it prints

```
Scenario 1, Tuesday: leo confirms his old address on his phone, then changes it on his laptop
  app-3's clock is 3 min 40 s fast; app-1's is right

  last write wins (wall clock)
    8:14:05  phone  app-3  12 Alder Street                stamp 8:17:45          kept
    8:14:50  laptop app-1  7 Birch Lane                   stamp 8:14:50          DROPPED, older than 8:17:45
    8:16:00  laptop app-1  7 Birch Lane                   stamp 8:16:00          DROPPED, older than 8:17:45
    8:17:00  the warehouse prints the label for order 2604: 12 Alder Street  <- his old address

  Lamport clock
    8:14:05  phone  app-3  12 Alder Street                counter 4              kept
    8:14:50  laptop app-1  7 Birch Lane                   counter 5              kept
    8:16:00  laptop app-1  7 Birch Lane                   counter 6              kept
    8:17:00  the warehouse prints the label for order 2604: 7 Birch Lane

  vector clock
    8:14:05  phone  app-3  12 Alder Street                {app-1: 3, app-3: 1}   kept
    8:14:50  laptop app-1  7 Birch Lane                   {app-1: 4, app-3: 1}   kept
    8:16:00  laptop app-1  7 Birch Lane                   {app-1: 5, app-3: 1}   kept
    8:17:00  the warehouse prints the label for order 2604: 7 Birch Lane

Scenario 2, Thursday: clocks fixed; phone and laptop edit the same address, neither seeing the other
```

(Trimmed: the first 22 of 38 lines.)

## Try it

set `app-3`'s skew to **minus** 220 seconds (slow, not fast). Which of leo's saves survive now under last write wins? Then give scenario 2's laptop a load time after the phone's write and watch the conflict disappear.
