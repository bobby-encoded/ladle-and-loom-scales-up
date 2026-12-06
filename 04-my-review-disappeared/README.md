# 04 · "My review disappeared"

## The idea

Read replicas are always a little behind the leader. Most readers never notice. The one who does is the person who just wrote something and reloaded the page. The fix is to send that person's reads to a copy that already has their write, and to keep each person on one replica so nothing appears to go backwards.

## The story

maya posts a review of her pour-over set, reloads the page, and the review is gone. She posts it again. A few seconds later both appear.

## Run it

```bash
python3 lag.py
dotnet run Lag.cs
```

Both print the same output.

## What it prints

```
maya posts a review at second 0; her page reloads every second
replica A is 4 s behind, replica B is 1 s behind

reads at second:            1        2        3        4        5        
any replica (A,B,A,B,A)     missing  seen     missing  seen     seen     
stick to one replica (A)    missing  missing  missing  seen     seen     
read your own writes        seen     seen     seen     seen     seen     (2 of 5 reads went to the leader)
```

## The lab (real Postgres)

A leader and a replica that applies changes 4 seconds late, on purpose.

```bash
cd ..
docker compose up -d
cd 04-my-review-disappeared/lab
uv run review_lab.py        # Python
dotnet run ReviewLab.cs     # C#
```

Expected: from the replica, the review is `missing` for about 3 seconds; with the fix, it's `seen (from the leader)` until the replica catches up, then `seen (from the replica)`.

## Try it

set replica A's lag to 1. Which rows change, and does read-your-writes still need the leader?
