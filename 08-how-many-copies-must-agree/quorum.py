from itertools import combinations

COPIES = ["na-1", "na-2", "eu-1"]
N = len(COPIES)
FROM_NA = {"na-1": 1, "na-2": 2, "eu-1": 90}
FROM_EU = {"eu-1": 2, "na-1": 90, "na-2": 91}


def nearest(latency):
    return sorted(latency, key=lambda c: latency[c])


def stale_reads(w, r):
    stale = total = 0
    for written in combinations(COPIES, w):
        for asked in combinations(COPIES, r):
            total += 1
            if not set(written) & set(asked):
                stale += 1
    return stale, total


def part1():
    print(f"Part 1: N = {N} copies. Which mixes of W and R can miss the latest write?\n")
    print(f"{'W':<3}{'R':<3}{'R+W>N':<7}{'stale reads (worst case)':<26}{'read in EU':<12}{'write in NA':<13}one copy down")
    for w, r in [(1, 1), (1, 2), (2, 1), (2, 2), (1, 3), (3, 1)]:
        stale, total = stale_reads(w, r)
        read_ms = FROM_EU[nearest(FROM_EU)[r - 1]]
        write_ms = FROM_NA[nearest(FROM_NA)[w - 1]]
        down = f"reads {'ok' if r < N else 'FAIL'}, writes {'ok' if w < N else 'FAIL'}"
        print(f"{w:<3}{r:<3}{'yes' if r + w > N else 'no':<7}{f'{stale} of {total}':<26}"
              f"{f'{read_ms} ms':<12}{f'{write_ms} ms':<13}{down}")


def write(copies, w, version, price, reachable):
    stored = [c for c in nearest(FROM_NA) if c in reachable]
    for c in stored:
        copies[c] = (version, price)
    if len(stored) < w:
        return f"FAILED, {len(stored)} of {w} copies answered"
    return "ok"


def read(copies, r):
    asked = nearest(FROM_EU)[:r]
    version, price = max(copies[c] for c in asked)
    repaired = [c for c in asked if copies[c][0] < version]
    for c in repaired:
        copies[c] = (version, price)
    return price, asked, repaired


def part2():
    print("\nPart 2: the night of the incident")
    print("  the duvet is $199 (version 1) on every copy; at midnight it goes back to $249 (version 2)")
    print("  the link to Europe is down from 11:50 pm to 4:10 am: eu-1 misses the write and never gets it\n")
    settings = [
        (1, 1, "what we ran"),
        (3, 1, "the first thing we tried"),
        (2, 1, "W=2 alone"),
        (2, 2, "the fix"),
    ]
    for w, r, label in settings:
        copies = {c: (1, 199) for c in COPIES}
        result = write(copies, w, 2, 249, reachable={"na-1", "na-2"})
        price, asked, repaired = read(copies, r)
        verdict = "  <- yesterday's price" if price == 199 else ""
        print(f"  W={w} R={r}  ({label})")
        print(f"    midnight write: {result}")
        print(f"    9:12 am read in Europe: ${price} from {', '.join(asked)}{verdict}")
        if repaired:
            print(f"    read repair: {', '.join(repaired)} updated to version 2")


if __name__ == "__main__":
    part1()
    part2()
