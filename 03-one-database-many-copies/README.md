# 03 · One database, many copies

## The idea

A backup lets you get data back. A replica keeps you running. Keeping a second, live copy of the database means choosing how it's kept up to date (waiting for it on every write, or not) and what happens when the first copy dies. Two numbers decide it: how much data you can afford to lose, and how long you can afford to be down.

## The story

Ladle & Loom's only database server dies on a Wednesday afternoon. The last backup is from the night before, and the day's orders are on the machine that just stopped.

## Run it

```bash
python3 replication.py
dotnet run Replication.cs
```

Both print the same output.

## What it prints

```
Ladle & Loom, Wednesday 2:14 pm: the database dies after 40 orders today

recovery                           orders lost     back in    extra wait per write
A. restore last night backup                40      45 min                    0 ms
B. promote an async follower                 4        30 s                    0 ms
C. promote a sync follower                   0        30 s                    2 ms
```

## Try it

change `SHIP_EVERY` to 1 and to 20. What happens to "orders lost"? Which real-world setting does each one resemble?
