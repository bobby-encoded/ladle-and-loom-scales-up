TICK_MS = 10
HEARTBEAT = 5
MIN_TIMEOUT, SPREAD = 15, 16
ORDER_EVERY = 20
STOCK = 14


class Lcg:

    def __init__(self, seed):
        self.state = seed

    def next(self, n):
        self.state = (1664525 * self.state + 1013904223) % 2**32
        return (self.state >> 16) % n


def ms(t):
    return f"t={t * TICK_MS:>5,} ms"


def watchdog_run():
    print("A. Two database servers and a watchdog (what we had)")
    split_at, heal_at, end = 100, 400, 450
    primaries = ["db-1"]
    stock = {"db-1": STOCK, "db-2": STOCK}
    confirmed = {"db-1": 0, "db-2": 0}
    sold_out = failed = missed = 0
    print(f"  {ms(0)}  db-1 is primary; db-2 copies it; a watchdog on db-2 checks db-1 every 100 ms")
    for t in range(end):
        split = split_at <= t < heal_at
        if t == split_at:
            print(f"  {ms(t)}  network split: zone 1 and zone 2 can't reach each other")
        if t == heal_at:
            print(f"  {ms(t)}  network healed")
        if t % 10 == 0 and "db-2" not in primaries:
            missed = missed + 1 if split else 0
            if missed == 3:
                primaries.append("db-2")
                print(f"  {ms(t)}  db-2's watchdog: 3 checks missed -> promotes db-2, points the primary name at it")
        if t % ORDER_EVERY == 10:
            for zone in (1, 2):
                if zone == 1 or not split:
                    target = "db-1"
                elif "db-2" in primaries:
                    target = "db-2"
                else:
                    failed += 1
                    continue
                if stock[target] == 0:
                    sold_out += 1
                    continue
                stock[target] -= 1
                confirmed[target] += 1
                if "db-2" not in primaries and not split:
                    stock["db-2"] = stock["db-1"]
    sold = confirmed["db-1"] + confirmed["db-2"]
    print(f"  orders confirmed by db-1: {confirmed['db-1']}   by db-2: {confirmed['db-2']}"
          f"   told sold out: {sold_out}   failed: {failed}")
    print(f"  linen throws: {STOCK} in stock, {sold} sold -> oversold by {sold - STOCK}")
    print(f"  primaries after the network healed: {', '.join(primaries)}   <- split brain\n")


class Node:
    def __init__(self, name, zone, rng):
        self.name, self.zone, self.rng = name, zone, rng
        self.alive = True
        self.role = "follower"
        self.term = 0
        self.voted_for = None
        self.log = []
        self.reset_timer()

    def reset_timer(self):
        self.timer = MIN_TIMEOUT + self.rng.next(SPREAD)

    def last(self):
        return (self.log[-1][0] if self.log else 0, len(self.log))


class Cluster:
    def __init__(self):
        rng = Lcg(2718)
        self.nodes = [Node(f"db-{i}", i, rng) for i in (1, 2, 3)]
        self.majority = len(self.nodes) // 2 + 1
        self.cut_off = None
        self.leaders = {}

    def same_side(self, zone_a, zone_b):
        return self.cut_off is None or (zone_a == self.cut_off) == (zone_b == self.cut_off)

    def reachable(self, a, b):
        return a.alive and b.alive and self.same_side(a.zone, b.zone)

    def peers(self, node):
        return [p for p in self.nodes if p is not node and self.reachable(node, p)]

    def step_down(self, node, term, t, why):
        if node.role == "leader":
            print(f"  {ms(t)}  {node.name} {why} -> steps down to follower")
        node.term, node.voted_for, node.role = term, None, "follower"
        node.reset_timer()

    def replicate(self, leader, t):
        holders = 1
        for p in self.peers(leader):
            if p.term > leader.term:
                self.step_down(leader, p.term, t, f"hears about term {p.term}")
                return 0
            if p.role == "leader":
                self.step_down(p, leader.term, t, f"hears from term {leader.term}'s leader")
            elif p.term < leader.term:
                p.term, p.voted_for, p.role = leader.term, None, "follower"
            dropped = [e for e in p.log if e not in leader.log]
            if dropped:
                print(f"  {ms(t)}  {p.name} copies term {leader.term}'s log; drops {len(dropped)} unconfirmed orders")
            p.log = list(leader.log)
            p.reset_timer()
            holders += 1
        return holders

    def election(self, cand, t):
        cand.role, cand.term, cand.voted_for = "candidate", cand.term + 1, cand.name
        votes = 1
        for p in self.peers(cand):
            if cand.term > p.term:
                self.step_down(p, cand.term, t, f"sees term {cand.term}")
            if p.voted_for in (None, cand.name) and cand.last() >= p.last():
                p.voted_for = cand.name
                p.reset_timer()
                votes += 1
        if votes >= self.majority:
            cand.role = "leader"
            assert cand.term not in self.leaders
            self.leaders[cand.term] = cand.name
            print(f"  {ms(t)}  {cand.name} times out -> asks for votes in term {cand.term}"
                  f" -> {votes} of {len(self.nodes)} -> leader")
            self.replicate(cand, t)
        else:
            cand.role = "follower"
            cand.reset_timer()


def raft_run():
    print("B. Three voters, Raft-style elections (the fix)")
    c = Cluster()
    crash_at, restart_at, split_at, heal_at, end = 100, 200, 300, 600, 700
    crashed = None
    confirmed, unconfirmed, refused = set(), 0, 0
    two_leader_ticks = stale_confirmed = 0
    next_order = 1
    for t in range(end):
        leaders = [n for n in c.nodes if n.alive and n.role == "leader"]
        if t == crash_at:
            crashed = leaders[0]
            crashed.alive = False
            print(f"  {ms(t)}  {crashed.name} (the leader) crashes")
        if t == restart_at:
            crashed.alive, crashed.role = True, "follower"
            crashed.reset_timer()
            print(f"  {ms(t)}  {crashed.name} restarts as a follower, still in term {crashed.term}")
        if t == split_at:
            c.cut_off = leaders[0].zone
            print(f"  {ms(t)}  network split: zone {c.cut_off} ({leaders[0].name}, the leader) is cut off")
        if t == heal_at:
            c.cut_off = None
            print(f"  {ms(t)}  network healed")
        for n in c.nodes:
            if n.alive and n.role == "leader" and t % HEARTBEAT == 0:
                c.replicate(n, t)
        for n in c.nodes:
            if n.alive and n.role != "leader":
                n.timer -= 1
                if n.timer <= 0:
                    c.election(n, t)
        if t % ORDER_EVERY == 10:
            for zone in (1, 2, 3):
                options = [n for n in c.nodes if n.alive and n.role == "leader" and c.same_side(zone, n.zone)]
                if not options:
                    refused += 1
                    continue
                leader = max(options, key=lambda n: n.term)
                order = (leader.term, next_order)
                next_order += 1
                leader.log.append(order)
                if c.replicate(leader, t) >= c.majority:
                    confirmed.add(order)
                    newest = max(n.term for n in c.nodes if n.alive and n.role == "leader")
                    if leader.term < newest:
                        stale_confirmed += 1
                else:
                    unconfirmed += 1
        if len([n for n in c.nodes if n.alive and n.role == "leader"]) > 1:
            two_leader_ticks += 1
    final = [n for n in c.nodes if n.role == "leader"][0]
    lost = len([o for o in confirmed if o not in final.log])
    print(f"  orders confirmed: {len(confirmed)}   not confirmed (asked to retry): {unconfirmed}"
          f"   refused (no leader): {refused}   confirmed then lost: {lost}")
    print(f"  time with two servers calling themselves leader: {two_leader_ticks * TICK_MS:,} ms;"
          f" orders the old one confirmed: {stale_confirmed}")
    print("  leader of each term: " + ", ".join(f"term {k} {v}" for k, v in sorted(c.leaders.items())) + "\n")


def sizes():
    print("C. How many voters?")
    print("  voters   majority   can lose")
    for n in range(1, 7):
        majority = n // 2 + 1
        note = "   <- no better than one less" if n % 2 == 0 else ""
        print(f"  {n:>6}   {majority:>8}   {n - majority:>8}{note}")


if __name__ == "__main__":
    print("Ladle & Loom: who is the primary database?\n")
    watchdog_run()
    raft_run()
    sizes()
