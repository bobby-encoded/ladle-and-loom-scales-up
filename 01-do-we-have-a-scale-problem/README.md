# 01 · Do we even have a scale problem?

## The idea

Before you scale anything, turn "lots of traffic" into numbers: requests per second at the peak, how much of that a CDN can take, and how many servers the rest needs with some headroom. A million requests a day sounds large and is about twelve a second.

## The story

A cooking creator features Ladle & Loom's pour-over set and traffic jumps fifteen times over. The one server is struggling, and the first instinct is a bigger machine or Kubernetes. Ten minutes with a pencil shows that most of the load is product photos.

## Run it

```bash
python3 envelope.py
dotnet run Envelope.cs
```

Both print the same output.

## What it prints

```
Rule of thumb: 1,000,000 requests/day = 11.6 per second

== Normal day
   requests/day             1,000,000
   average per second            11.6
   peak per second               34.7   (x3 in the busiest hour)
   peak reaching the app          6.9   (CDN serves 80%)
   app servers needed               1   (1 without a CDN)
   orders/sec at peak            0.01   (database writes are tiny)
   bandwidth at peak             16.7   Mbit/s

== Viral video day
   requests/day            15,000,000
   average per second           173.6
   peak per second            1,388.9   (x8 in the busiest hour)
   peak reaching the app        277.8   (CDN serves 80%)
   app servers needed               2   (7 without a CDN)
   orders/sec at peak            0.56   (database writes are tiny)
   bandwidth at peak            666.7   Mbit/s

== Winter Market sale
   requests/day            36,000,000
```

(Trimmed: the first 22 of 30 lines.)

## Try it

set `ONE_BOX_RPS` to 150 and `static_share` to 0.5. How many servers does the sale need now? Which single change brings it back down the most?
