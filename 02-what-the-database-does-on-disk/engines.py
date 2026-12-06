from bisect import bisect_right, insort

INSERTS = 20_000
PAGE_SIZE = 50
MEMTABLE_SIZE = 1_000
MERGE_AT = 4
LOOKUPS = 1_000


def keys():
    x = 2718
    out = []
    for _ in range(INSERTS):
        x = (x * 6364136223846793005 + 1442695040888963407) & 0xFFFFFFFFFFFFFFFF
        out.append((x >> 33) % 1_000_000_000)
    return out


class BTreeStore:

    def __init__(self):
        self.pages = [[]]
        self.firsts = [0]
        self.disk_writes = 0
        self.keys_written = 0

    def insert(self, key):
        i = max(bisect_right(self.firsts, key) - 1, 0)
        page = self.pages[i]
        insort(page, key)
        self.disk_writes += 1
        self.keys_written += len(page)
        if len(page) > PAGE_SIZE:
            mid = len(page) // 2
            left, right = page[:mid], page[mid:]
            self.pages[i] = left
            self.pages.insert(i + 1, right)
            self.firsts.insert(i + 1, right[0])
            self.disk_writes += 2
        self.firsts[i] = self.pages[i][0]

    def pages_read_per_lookup(self):
        height, n = 1, len(self.pages)
        while n > 1:
            n = -(-n // PAGE_SIZE)
            height += 1
        return height


class LsmStore:
    def __init__(self):
        self.memtable = set()
        self.segments = []
        self.disk_writes = 0
        self.keys_written = 0

    def insert(self, key):
        self.memtable.add(key)
        if len(self.memtable) >= MEMTABLE_SIZE:
            self.flush()

    def flush(self):
        if not self.memtable:
            return
        segment = sorted(self.memtable)
        self.segments.append(segment)
        self.disk_writes += 1
        self.keys_written += len(segment)
        self.memtable = set()
        if len(self.segments) >= MERGE_AT:
            self.merge()

    def merge(self):
        merged = sorted(set().union(*self.segments))
        self.segments = [merged]
        self.disk_writes += 1
        self.keys_written += len(merged)

    def segments_checked(self, key):
        checked = 0
        for segment in reversed(self.segments):
            checked += 1
            j = bisect_right(segment, key) - 1
            if j >= 0 and segment[j] == key:
                break
        return checked


def main():
    ks = keys()
    btree, lsm = BTreeStore(), LsmStore()
    for k in ks:
        btree.insert(k)
        lsm.insert(k)
    lsm.flush()

    sample = ks[::INSERTS // LOOKUPS]
    before = sum(lsm.segments_checked(k) for k in sample) / len(sample)
    segments_before = len(lsm.segments)
    lsm.merge()
    after = sum(lsm.segments_checked(k) for k in sample) / len(sample)

    print(f"Ladle & Loom order events: {INSERTS:,} inserts in random key order\n")
    print(f"B-tree (pages of {PAGE_SIZE} keys, updated in place)")
    print(f"  separate disk writes       {btree.disk_writes:>8,}   (random: a different page each time)")
    print(f"  keys written               {btree.keys_written:>8,}   ({btree.keys_written / INSERTS:.1f} per insert)")
    print(f"  pages read per lookup      {btree.pages_read_per_lookup():>8}")
    print()
    print(f"LSM tree (memtable of {MEMTABLE_SIZE:,}, merge at {MERGE_AT} segments)")
    print(f"  separate disk writes       {lsm.disk_writes:>8,}   (sequential: flushes and merges)")
    print(f"  keys written               {lsm.keys_written:>8,}   ({lsm.keys_written / INSERTS:.1f} per insert)")
    print(f"  segments checked per read  {before:>8.2f}   ({segments_before} segments on disk)")
    print(f"  after one more merge       {after:>8.2f}")


if __name__ == "__main__":
    main()
