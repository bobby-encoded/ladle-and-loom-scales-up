# 26 · The bot that bought every throw

## The idea

A rate limit says how often each caller may do something. It needs a key (who is being limited) and an algorithm (a token bucket allows a small burst and then a steady rate; a sliding window counts recent requests). And it protects the server. Protecting limited stock takes a different limit: how many each customer may buy.

## The story

Two hundred linen throws go on sale at Ladle & Loom. A script running twenty accounts sends 400 checkout requests a second and takes 198 of them before a person has finished typing a card number.

## Run it

```bash
python3 ratelimit.py
dotnet run RateLimit.cs
```

Both print the same output.

## What it prints

```
A burst at the window edge: 10 requests from one account between 9,900 and 10,080 ms
  let through: fixed window 10, sliding window 5, token bucket 2

Winter Market, 12:11 am: 200 linen throws; a bot on 20 accounts (400 requests/s) and 1,000 people

1. no limits (the incident)
  throws to the bot (20 accounts)             198
  throws to people                              2
  people's requests refused by the limit        0
  most one bot account got through in 1 s      20
  sold out after                           484 ms

2. fixed window: 5 per 10-second window, per account
  throws to the bot (20 accounts)             131
  throws to people                             69
  people's requests refused by the limit        0
  most one bot account got through in 1 s       5
  sold out after                        10,070 ms

3. sliding window: 5 in any 10 seconds, per account
  throws to the bot (20 accounts)             131
  throws to people                             69
```

(Trimmed: the first 22 of 39 lines.)

## Try it

set `BOT_ACCOUNTS = 200`. What happens to strategy 5, and why? What key would you add to the purchase limit so that 200 accounts don't mean 200 throws?
