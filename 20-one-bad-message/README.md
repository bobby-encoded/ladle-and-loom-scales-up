# 20 · One bad message

## The idea

A message that can never succeed gets retried for ever and stops everything queued behind it. You tell errors that will pass from errors that won't, park the second kind in a dead-letter queue with the reason, put them back once the data is fixed, and stop bad data at the door before it reaches the queue at all.

## The story

An app release at Ladle & Loom lets leo save his email as `leo@example,com`. The email worker retries his confirmation for ever, in order, and every order email behind it waits.

## Run it

```bash
python3 dead_letter.py
dotnet run DeadLetter.cs
```

Both print the same output.

## What it prints

```
120 order emails from 2:00 pm, one every 30 s. leo's two emails arrive at 2:05:00 pm and 2:05:30 pm.
The provider times out from 2:30:00 pm to 2:30:50 pm.

1. retry everything forever (what happened on Tuesday)
   by 3:00 pm: 10 sent, 110 waiting, 0 in the dead-letter queue
   oldest email still waiting: 55 min 0 s   worst wait for a sent email: 1 s
   tries on leo's first email: 550

2. retry 5 times, then park in a dead-letter queue
   by 3:00 pm: 117 sent, 0 waiting, 3 in the dead-letter queue
   oldest email still waiting: 0 s   worst wait for a sent email: 25 s
   tries on leo's first email: 5
   parked: email  11 (leo, permanent error, after 5 tries)
   parked: email  12 (leo, permanent error, after 5 tries)
   parked: email  61 (a good address, temporary error, after 5 tries)
   redrive after leo's address is fixed: 3 of 3 sent

3. park permanent errors at once; back off on temporary ones
   by 3:00 pm: 118 sent, 0 waiting, 2 in the dead-letter queue
   oldest email still waiting: 0 s   worst wait for a sent email: 1 min 20 s
   tries on leo's first email: 1
   parked: email  11 (leo, permanent error, after 1 try)
   parked: email  12 (leo, permanent error, after 1 try)
   redrive after leo's address is fixed: 2 of 2 sent
```

## Try it

make the provider blip last 3 minutes (`BLIP = (1800, 1980)`). How many good emails does each parking policy put in the DLQ now? What would you change about the retry waits?
