START, END = 8 * 60, 17 * 60
BAD_FROM, BAD_TO = 13 * 60 + 20, 14 * 60 + 50
BLIP_FROM, BLIP_TO = 10 * 60 + 15, 10 * 60 + 17
NOISE_PER_10K = 4
REQUESTS_PER_CHECKOUT = 1_200
SITE_ALERT = 0.05
SLO = 0.999
CHECKOUTS_30_DAYS = 60_000
PAGE_BURN = 14.4

_state = 3141


def rand(n):
    global _state
    _state = (_state * 6364136223846793005 + 1442695040888963407) & 0xFFFFFFFFFFFFFFFF
    return (_state >> 33) % n


def hhmm(minute):
    return f"{minute // 60:02d}:{minute % 60:02d}"


def request_log():
    log, turn = [], 0
    for minute in range(START, END):
        instances = 20 if BAD_FROM <= minute < BAD_TO else 19
        attempts = 32 + rand(17) + (8 if minute >= 12 * 60 else 0)
        for _ in range(attempts):
            instance = turn % instances + 1
            turn += 1
            roll = rand(10_000)
            if instance == 20:
                status = 502
            elif BLIP_FROM <= minute < BLIP_TO and roll < 2_500:
                status = 504
            elif roll < NOISE_PER_10K:
                status = 504
            else:
                status = 200
            log.append((minute, instance, status))
    return log


def per_minute(log):
    attempts, failed = {m: 0 for m in range(START, END)}, {m: 0 for m in range(START, END)}
    for minute, _, status in log:
        attempts[minute] += 1
        if status >= 500:
            failed[minute] += 1
    return attempts, failed


def burn(attempts, failed, minute, window):
    first = max(START, minute - window + 1)
    a = sum(attempts[m] for m in range(first, minute + 1))
    f = sum(failed[m] for m in range(first, minute + 1))
    return (f / a) / (1 - SLO) if a else 0.0


def evaluate(name, firing):
    pages = false_pages = 0
    first_hit = stops = None
    was = False
    for minute in range(START, END):
        now = firing(minute)
        if now and not was:
            pages += 1
            if not BAD_FROM <= minute < BAD_TO:
                false_pages += 1
        if now and first_hit is None and minute >= BAD_FROM:
            first_hit = minute
        if not now and stops is None and minute >= BAD_TO:
            stops = minute
        was = now
    found = f"{hhmm(first_hit)} (+{first_hit - BAD_FROM} min)" if first_hit is not None else "never"
    print(f"  {name:<34}{pages:>6}{false_pages:>8}   {found:<17}{hhmm(stops) if stops else '-'}")


if __name__ == "__main__":
    log = request_log()
    attempts, failed = per_minute(log)
    total, total_failed = len(log), sum(failed.values())
    print(f"Winter Market sale, {hhmm(START)}-{hhmm(END)}: {total:,} checkout attempts, {total_failed} failed\n")

    pings = sum(20 if BAD_FROM <= m < BAD_TO else 19 for m in range(START, END))
    worst = max(failed[m] / (attempts[m] * REQUESTS_PER_CHECKOUT) for m in range(START, END))
    print("1. What the dashboard watched")
    print(f"  health checks       {pings:,} pings, all 200 OK  -> uptime 100.00%")
    print(f"  site-wide 5xx rate  worst minute {worst:.4%}  -> alert at {SITE_ALERT:.0%}: never fired\n")

    print(f"2. What customers saw (SLI = good checkouts / all checkouts; SLO {SLO:.1%})")
    for hour in range(START // 60, END // 60):
        a = sum(attempts[m] for m in range(hour * 60, hour * 60 + 60))
        f = sum(failed[m] for m in range(hour * 60, hour * 60 + 60))
        sli = (a - f) / a
        flag = "   <- below SLO" if sli < SLO else ""
        print(f"  {hour:02d}:00  {a:>5,} attempts  {f:>4} failed  {sli:8.2%}{flag}")

    bad_a = sum(attempts[m] for m in range(BAD_FROM, BAD_TO))
    bad_f = sum(failed[m] for m in range(BAD_FROM, BAD_TO))
    allowed = round(CHECKOUTS_30_DAYS * (1 - SLO))
    window_burn = (bad_f / bad_a) / (1 - SLO)
    print(f"\n3. Error budget: {SLO:.1%} of ~{CHECKOUTS_30_DAYS:,} checkouts in 30 days -> {allowed} failures allowed")
    print(f"  failed today: {total_failed}   budget used: {total_failed / allowed:.0%}")
    print(f"  {hhmm(BAD_FROM)}-{hhmm(BAD_TO)}: {bad_f} of {bad_a:,} failed ({bad_f / bad_a:.2%}) -> burn rate {window_burn:.1f}x,"
          f" a 30-day budget gone in {30 * 24 / window_burn:.1f} hours\n")

    print("4. Alert rules on the same log")
    print(f"  {'rule':<34}{'pages':>6}{'false':>8}   {'caught the bug':<17}clears")
    evaluate("any failed checkout in a minute", lambda m: failed[m] > 0)
    evaluate(f"burn rate over 1h > {PAGE_BURN}", lambda m: burn(attempts, failed, m, 60) > PAGE_BURN)
    evaluate(f"burn over 1h AND 5m > {PAGE_BURN}",
             lambda m: burn(attempts, failed, m, 60) > PAGE_BURN and burn(attempts, failed, m, 5) > PAGE_BURN)
