# 27 · What does "working" mean?

## The idea

"The servers are up" and "customers can pay" are different questions, and only the second matters. You measure what customers feel (a service level indicator), set a target for it (a service level objective), treat the gap as a budget you're allowed to spend, and page someone when that budget is burning too fast.

## The story

On sale day at Ladle & Loom every health check is green and the site-wide error rate is 0.02%. One checkout in twenty fails for ninety minutes, because one of twenty payments instances has a dead key, and no alert fires.

## Run it

```bash
python3 slo.py
dotnet run Slo.cs
```

Both print the same output.

## What it prints

```
Winter Market sale, 08:00-17:00: 24,041 checkout attempts, 244 failed

1. What the dashboard watched
  health checks       10,350 pings, all 200 OK  -> uptime 100.00%
  site-wide 5xx rate  worst minute 0.0245%  -> alert at 5%: never fired

2. What customers saw (SLI = good checkouts / all checkouts; SLO 99.9%)
  08:00  2,470 attempts     0 failed   100.00%
  09:00  2,370 attempts     2 failed    99.92%
  10:00  2,434 attempts    22 failed    99.10%   <- below SLO
  11:00  2,372 attempts     1 failed    99.96%
  12:00  2,912 attempts     2 failed    99.93%
  13:00  2,826 attempts    97 failed    96.57%   <- below SLO
  14:00  2,804 attempts   117 failed    95.83%   <- below SLO
  15:00  2,942 attempts     2 failed    99.93%
  16:00  2,911 attempts     1 failed    99.97%

3. Error budget: 99.9% of ~60,000 checkouts in 30 days -> 60 failures allowed
  failed today: 244   budget used: 407%
  13:20-14:50: 214 of 4,249 failed (5.04%) -> burn rate 50.4x, a 30-day budget gone in 14.3 hours

4. Alert rules on the same log
```

(Trimmed: the first 22 of 26 lines.)

## Try it

change `BAD_FROM` to 16:00 and `BAD_TO` to 16:20 (a short outage late in the day). Does the burn-rate rule still catch it? Then change `SLO` to 0.995. Why does the same failure stop paging, and what would you add?
