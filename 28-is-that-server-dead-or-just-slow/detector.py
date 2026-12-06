HEARTBEAT_MS = 1000
JITTER_MS = 100
PAUSE_ONE_IN = 50
PAUSE_MIN_MS, PAUSE_SPREAD_MS = 1500, 3001
HEARTBEATS = 3600
WINDOW = 200
TIGHT_MS, LOOSE_MS = 2000, 10000
SEED = 2804

SERVERS = 5
SERVER_CAN_SERVE = 110
OFFERED = 420
CHECK_PASSES_BELOW = 90
PAUSED_SERVER = 2
PAUSE_FROM, PAUSE_TO = 10, 15
SECONDS = 60
MISSES_TO_REMOVE = 2
PASSES_TO_RETURN = 2
IGNORE_CHECKS_BELOW_HEALTHY = 50


def lcg(seed):
    x = seed
    while True:
        x = (x * 6364136223846793005 + 1442695040888963407) & 0xFFFFFFFFFFFFFFFF
        yield x >> 33


def heartbeat_gaps(pauses):
    numbers = lcg(SEED)
    gaps = []
    for _ in range(HEARTBEATS):
        jitter, roll, length = next(numbers), next(numbers), next(numbers)
        gap = HEARTBEAT_MS - JITTER_MS + jitter % (2 * JITTER_MS + 1)
        if pauses and roll % PAUSE_ONE_IN == 0:
            gap += PAUSE_MIN_MS + length % PAUSE_SPREAD_MS
        gaps.append(gap)
    return gaps


def fixed(timeout_ms):
    return lambda recent: timeout_ms


def adaptive(recent):
    return max(recent) * 6 // 5


def watch(gaps, timeout_for):
    false_alarms = 0
    for i in range(WINDOW, len(gaps)):
        if gaps[i] > timeout_for(gaps[i - WINDOW:i]):
            false_alarms += 1
    return false_alarms, timeout_for(gaps[-WINDOW:])


def detectors():
    calm, pausing = heartbeat_gaps(pauses=False), heartbeat_gaps(pauses=True)
    long_gaps = sum(1 for gap in pausing if gap > TIGHT_MS)
    print(f"One hour of heartbeats, one a second. The second server pauses now and then ({long_gaps} gaps over 2 s)."
          " Neither one crashes until the end\n")
    print("                                          a calm server            a server that pauses")
    print("  detector                             false alarms  notices     false alarms  notices")
    ways = (("fixed timeout, 2 s", fixed(TIGHT_MS)),
            ("fixed timeout, 10 s", fixed(LOOSE_MS)),
            ("adaptive: longest recent gap + 20%", adaptive))
    for label, timeout_for in ways:
        calm_alarms, calm_notice = watch(calm, timeout_for)
        pause_alarms, pause_notice = watch(pausing, timeout_for)
        print(f"  {label:<36}{calm_alarms:>12}  {calm_notice:>5} ms {pause_alarms:>14}  {pause_notice:>5} ms")
    print()


def is_paused(server, second):
    return server == PAUSED_SERVER and PAUSE_FROM <= second < PAUSE_TO


def health_check_passes(server, second, load):
    return not is_paused(server, second) and load * 100 < CHECK_PASSES_BELOW * SERVER_CAN_SERVE


def who_gets_traffic(healthy, fail_open):
    marked = [s for s in range(SERVERS) if healthy[s]]
    if fail_open and len(marked) * 100 < IGNORE_CHECKS_BELOW_HEALTHY * SERVERS:
        return list(range(SERVERS))
    return marked


def one_minute(fail_open):
    healthy = [True] * SERVERS
    misses, passes = [0] * SERVERS, [0] * SERVERS
    failed = seconds_with_nobody = marked_dead = 0
    for second in range(SECONDS):
        serving = who_gets_traffic(healthy, fail_open)
        if not serving:
            failed += OFFERED
            seconds_with_nobody += 1
        share = OFFERED // len(serving) if serving else 0
        for s in serving:
            failed += share if is_paused(s, second) else max(0, share - SERVER_CAN_SERVE)
        for s in range(SERVERS):
            if health_check_passes(s, second, share if s in serving else 0):
                passes[s], misses[s] = passes[s] + 1, 0
            else:
                misses[s], passes[s] = misses[s] + 1, 0
            if healthy[s] and misses[s] >= MISSES_TO_REMOVE:
                healthy[s] = False
                marked_dead += 1
            elif not healthy[s] and passes[s] >= PASSES_TO_RETURN:
                healthy[s] = True
    return failed, marked_dead, seconds_with_nobody


def cascade():
    print(f"{SERVERS} storefront servers, {OFFERED} requests a second, each server can take {SERVER_CAN_SERVE}."
          f" One server pauses for {PAUSE_TO - PAUSE_FROM} s. Nothing crashes")
    print("                                                    requests failed  marked dead  seconds with no server")
    for label, fail_open in (("send traffic only to servers that pass", False),
                             ("under half passing: ignore the checks", True)):
        failed, marked_dead, nobody = one_minute(fail_open)
        print(f"  {label:<48}{failed:>17}{marked_dead:>13}{nobody:>24}")
    alone = (OFFERED // SERVERS) * (PAUSE_TO - PAUSE_FROM)
    print(f"  {'the pause by itself, with no health checks':<48}{alone:>17}{0:>13}{0:>24}")


if __name__ == "__main__":
    detectors()
    cascade()
