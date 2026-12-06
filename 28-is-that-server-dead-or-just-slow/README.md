# 28 · Is that server dead or just slow?

## The idea

When a server stops answering, you can't tell whether it has crashed, is slow, or can't be reached. All of them look
like silence. So a failure detector never knows, it only suspects, and every detector trades two mistakes against each
other: calling a live server dead, and taking too long to notice a dead one. The way out is to suspect well (let the
timeout follow what's normal) and to make being wrong cheap (never let health checks remove everything).

## The story

Ladle & Loom runs five storefront servers behind a load balancer that checks each one every second. One server is
paused for five seconds and is removed, as it should be. Its traffic lands on the other four, which get busy and answer
their health checks late. The load balancer removes them too. For two seconds the shop has no servers, and none of them
had crashed.

## What it builds

| Part | What it shows |
|---|---|
| Three detectors | A 2-second timeout, a 10-second timeout and an adaptive one, each watching an hour of heartbeats from a calm server and from one that pauses |
| One minute of traffic | Five servers, one paused for five seconds, with health checks that remove servers, and again with a floor |

## Run it

```bash
python3 detector.py
dotnet run Detector.cs
```

Both print the same output.

## What it prints

```
One hour of heartbeats, one a second. The second server pauses now and then (72 gaps over 2 s). Neither one crashes until the end

                                          a calm server            a server that pauses
  detector                             false alarms  notices     false alarms  notices
  fixed timeout, 2 s                             0   2000 ms             70   2000 ms
  fixed timeout, 10 s                            0  10000 ms              0  10000 ms
  adaptive: longest recent gap + 20%             0   1318 ms              4   3777 ms

5 storefront servers, 420 requests a second, each server can take 110. One server pauses for 5 s. Nothing crashes
                                                    requests failed  marked dead  seconds with no server
  send traffic only to servers that pass                       1008            5                       2
  under half passing: ignore the checks                         252            5                       0
  the pause by itself, with no health checks                    420            0                       0
```

The tight timeout is wrong 70 times in an hour. The loose one is never wrong and takes ten seconds to notice anything.
The adaptive one is quicker than both on the calm server and has 4 false alarms on the one that pauses.

In the second block, the health checks turn a pause worth 420 failed requests into 1,008. With a floor (when fewer
than half the servers pass, ignore the checks and send to all of them) the same minute costs 252.

## How it works

- **Heartbeats:** one a second, give or take 100 ms, from a fixed seed. On the pausing server, 1 in 50 is delayed by
  1.5 to 4.5 seconds. "False alarms" counts gaps longer than the detector's timeout. "Notices" is the timeout in force
  at the end of the hour, which is how long a real crash would go unseen.
- **The adaptive detector:** the longest of the last 200 gaps, plus a fifth.
- **The servers:** traffic is split evenly across the servers in the pool. A health check passes when the server
  isn't paused and is under 90% busy. Two misses mark a server dead and two passes bring it back.
- **The floor:** when fewer than half are marked healthy, traffic goes to all five.

## Try it

Set `SERVER_CAN_SERVE` to 150 and run it again to see what spare capacity does to the cascade. Then set `WINDOW` to 20
and look at the adaptive detector's false alarms.
