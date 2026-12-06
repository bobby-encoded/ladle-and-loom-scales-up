SKEW = {"app-1": 0, "app-3": 220}


def hms(seconds):
    return f"{seconds // 3600}:{seconds % 3600 // 60:02d}:{seconds % 60:02d}"


def at(h, m, s=0):
    return h * 3600 + m * 60 + s


def show_vector(vc):
    return "{" + ", ".join(f"{k}: {v}" for k, v in sorted(vc.items())) + "}"


class LastWriteWins:
    name = "last write wins (wall clock)"

    def __init__(self, value, stamp, skew):
        self.value, self.stamp, self.skew = value, stamp, skew

    def load(self):
        return self.stamp

    def write(self, server, now, value, seen):
        stamp = now + self.skew[server]
        if stamp > self.stamp:
            unseen = self.stamp != seen
            self.value, self.stamp = value, stamp
            return f"stamp {hms(stamp)}", "kept, replaced a change it never saw" if unseen else "kept"
        return f"stamp {hms(stamp)}", f"DROPPED, older than {hms(self.stamp)}"

    def read(self):
        return self.value


class Lamport:
    name = "Lamport clock"

    def __init__(self, value, counter, writer, local):
        self.value, self.counter, self.writer, self.local = value, counter, writer, dict(local)

    def load(self):
        return self.counter

    def write(self, server, now, value, seen):
        self.local[server] = max(self.local[server], seen) + 1
        mine = (self.local[server], server)
        if mine > (self.counter, self.writer):
            unseen = self.counter != seen
            self.value, self.counter, self.writer = value, *mine
            return f"counter {mine[0]}", "kept, replaced a change it never saw" if unseen else "kept"
        if mine[0] == self.counter:
            return f"counter {mine[0]}", f"DROPPED, a tie with {self.writer}, which sorts later"
        return f"counter {mine[0]}", f"DROPPED, lower than {self.counter}"

    def read(self):
        return self.value


class VectorClock:
    name = "vector clock"

    def __init__(self, value, vc):
        self.siblings = [(dict(vc), value)]

    def load(self):
        merged = {}
        for vc, _ in self.siblings:
            for k, v in vc.items():
                merged[k] = max(merged.get(k, 0), v)
        return merged

    def write(self, server, now, value, seen):
        vc = dict(seen)
        vc[server] = vc.get(server, 0) + 1
        older = [s for s in self.siblings if all(v <= vc.get(k, 0) for k, v in s[0].items())]
        self.siblings = [s for s in self.siblings if s not in older] + [(vc, value)]
        if len(self.siblings) > 1:
            return show_vector(vc), f"CONFLICT, didn't see {show_vector(self.siblings[0][0])}"
        return show_vector(vc), "kept"

    def read(self):
        if len(self.siblings) == 1:
            return self.siblings[0][1]
        return "CONFLICT: " + " | ".join(v for _, v in self.siblings)


def run(title, notes, methods, events, read_at, reader, flag):
    print(title)
    for note in notes:
        print(f"  {note}")
    for method in methods:
        print(f"\n  {method.name}")
        loaded = {}
        for kind, t, device, server, value in events:
            if kind == "load":
                loaded[device] = method.load()
            else:
                stamp, outcome = method.write(server, t, value, loaded[device])
                print(f"    {hms(t)}  {device:<7}{server:<7}{value:<31}{stamp:<23}{outcome}")
        print(f"    {hms(read_at)}  {reader}: {method.read()}{flag(method.read())}")
    print()


if __name__ == "__main__":
    old, new = "12 Alder Street", "7 Birch Lane"
    tuesday = [
        ("load", at(8, 14, 0), "phone", None, None),
        ("write", at(8, 14, 5), "phone", "app-3", old),
        ("load", at(8, 14, 20), "laptop", None, None),
        ("write", at(8, 14, 50), "laptop", "app-1", new),
        ("load", at(8, 15, 50), "laptop", None, None),
        ("write", at(8, 16, 0), "laptop", "app-1", new),
    ]
    run("Scenario 1, Tuesday: leo confirms his old address on his phone, then changes it on his laptop",
        ["app-3's clock is 3 min 40 s fast; app-1's is right"],
        [LastWriteWins(old, at(7, 0), SKEW),
         Lamport(old, 3, "app-1", {"app-1": 3, "app-3": 0}),
         VectorClock(old, {"app-1": 3})],
        tuesday, at(8, 17, 0), "the warehouse prints the label for order 2604",
        lambda v: "  <- his old address" if v == old else "")

    flat, postcode = "7 Birch Lane, Flat 2, R2T 6M3", "7 Birch Lane, R2T 6M8"
    start = "7 Birch Lane, R2T 6M3"
    thursday = [
        ("load", at(8, 30, 0), "phone", None, None),
        ("load", at(8, 30, 0), "laptop", None, None),
        ("write", at(8, 30, 30), "phone", "app-3", flat),
        ("write", at(8, 30, 31), "laptop", "app-1", postcode),
    ]
    run("Scenario 2, Thursday: clocks fixed; phone and laptop edit the same address, neither seeing the other",
        ["both forms opened at 8:30:00 showing " + start],
        [LastWriteWins(start, at(8, 20), {"app-1": 0, "app-3": 0}),
         Lamport(start, 6, "app-1", {"app-1": 6, "app-3": 4}),
         VectorClock(start, {"app-1": 5, "app-3": 1})],
        thursday, at(8, 31, 0), "leo's address",
        lambda v: "" if v.startswith("CONFLICT") else "  <- one change lost, no error")
