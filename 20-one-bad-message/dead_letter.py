from collections import deque

SPACING = 30
MESSAGES = 120
LEO = {11, 12}
BLIP = (1800, 1850)
END = 3600
MAX_TRIES = 5


def clock(second):
    m, s = divmod(second, 60)
    return f"{2 + m // 60}:{m % 60:02d}:{s:02d} pm"


def duration(seconds):
    m, s = divmod(seconds, 60)
    return f"{m} min {s} s" if m else f"{s} s"


def provider(message, now, fixed_addresses=False):
    if message in LEO and not fixed_addresses:
        return "permanent"
    if BLIP[0] <= now < BLIP[1]:
        return "temporary"
    return "ok"


def run(title, policy):
    arrivals = deque((i, (i - 1) * SPACING) for i in range(1, MESSAGES + 1))
    lane, dead_letters = deque(), []
    now = sent = 0
    worst = 0
    attempts = {}
    while now < END:
        while arrivals and arrivals[0][1] <= now:
            lane.append(arrivals.popleft())
        if not lane:
            if not arrivals:
                break
            now = arrivals[0][1]
            continue

        message, arrived = lane[0]
        answer = provider(message, now)
        now += 1
        if answer == "ok":
            lane.popleft()
            sent += 1
            worst = max(worst, now - arrived)
            continue

        tries = attempts[message] = attempts.get(message, 0) + 1
        if policy == "forever":
            now += 5
        elif policy == "five tries":
            if tries < MAX_TRIES:
                now += 5
            else:
                dead_letters.append((message, answer, tries))
                lane.popleft()
        else:
            if answer == "permanent" or tries == MAX_TRIES:
                dead_letters.append((message, answer, tries))
                lane.popleft()
            else:
                now += 5 * 2 ** (tries - 1)

    waiting = len(lane) + sum(1 for _, t in arrivals if t < END)
    oldest = END - lane[0][1] if lane else 0
    print(title)
    print(f"   by 3:00 pm: {sent} sent, {waiting} waiting, {len(dead_letters)} in the dead-letter queue")
    print(f"   oldest email still waiting: {duration(oldest)}   worst wait for a sent email: {duration(worst)}")
    print(f"   tries on leo's first email: {attempts.get(11, 0)}")
    for message, answer, tries in dead_letters:
        who = "leo" if message in LEO else "a good address"
        print(f"   parked: email {message:>3} ({who}, {answer} error, after {tries} {'try' if tries == 1 else 'tries'})")
    if dead_letters:
        resent = sum(1 for message, _, _ in dead_letters if provider(message, END, fixed_addresses=True) == "ok")
        print(f"   redrive after leo's address is fixed: {resent} of {len(dead_letters)} sent")
    print()


if __name__ == "__main__":
    print(f"{MESSAGES} order emails from 2:00 pm, one every {SPACING} s. leo's two emails arrive at {clock(300)} "
          f"and {clock(330)}.")
    print(f"The provider times out from {clock(BLIP[0])} to {clock(BLIP[1])}.\n")
    run("1. retry everything forever (what happened on Tuesday)", "forever")
    run("2. retry 5 times, then park in a dead-letter queue", "five tries")
    run("3. park permanent errors at once; back off on temporary ones", "classify")
