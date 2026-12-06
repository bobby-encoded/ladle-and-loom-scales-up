REPLICAS = {"A": 4, "B": 1}
WRITE_AT = 0
READS = [1, 2, 3, 4, 5]


def replica_has_it(name, second):
    return second - WRITE_AT >= REPLICAS[name]


def any_replica():
    order = ["A", "B"]
    return ["seen" if replica_has_it(order[i % 2], t) else "missing" for i, t in enumerate(READS)]


def stick_to_one(name="A"):
    return ["seen" if replica_has_it(name, t) else "missing" for t in READS]


def read_your_writes():
    order, results, leader_reads = ["A", "B"], [], 0
    for i, t in enumerate(READS):
        replica = order[i % 2]
        if not replica_has_it(replica, t):
            leader_reads += 1
        results.append("seen")
    return results, leader_reads


def row(label, cells, note=""):
    print(f"{label:<28}" + "".join(f"{c:<9}" for c in cells) + note)


if __name__ == "__main__":
    print("maya posts a review at second 0; her page reloads every second")
    print("replica A is 4 s behind, replica B is 1 s behind\n")
    row("reads at second:", [str(t) for t in READS])
    row("any replica (A,B,A,B,A)", any_replica())
    row("stick to one replica (A)", stick_to_one())
    results, leader_reads = read_your_writes()
    row("read your own writes", results, f"({leader_reads} of {len(READS)} reads went to the leader)")
