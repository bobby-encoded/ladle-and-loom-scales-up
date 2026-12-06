using System.Globalization;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

const int Inserts = 20_000;
const int Lookups = 1_000;

var ks = Keys();
var btree = new BTreeStore();
var lsm = new LsmStore();
foreach (var k in ks)
{
    btree.Insert(k);
    lsm.Insert(k);
}
lsm.Flush();

var sample = new List<long>();
for (int i = 0; i < ks.Count; i += Inserts / Lookups) sample.Add(ks[i]);
double before = sample.Sum(k => (double)lsm.SegmentsChecked(k)) / sample.Count;
int segmentsBefore = lsm.Segments.Count;
lsm.Merge();
double after = sample.Sum(k => (double)lsm.SegmentsChecked(k)) / sample.Count;

Console.WriteLine($"Ladle & Loom order events: {Inserts:N0} inserts in random key order\n");
Console.WriteLine($"B-tree (pages of {BTreeStore.PageSize} keys, updated in place)");
Console.WriteLine($"  separate disk writes       {btree.DiskWrites,8:N0}   (random: a different page each time)");
Console.WriteLine($"  keys written               {btree.KeysWritten,8:N0}   ({(double)btree.KeysWritten / Inserts:F1} per insert)");
Console.WriteLine($"  pages read per lookup      {btree.PagesReadPerLookup(),8}");
Console.WriteLine();
Console.WriteLine($"LSM tree (memtable of {LsmStore.MemtableSize:N0}, merge at {LsmStore.MergeAt} segments)");
Console.WriteLine($"  separate disk writes       {lsm.DiskWrites,8:N0}   (sequential: flushes and merges)");
Console.WriteLine($"  keys written               {lsm.KeysWritten,8:N0}   ({(double)lsm.KeysWritten / Inserts:F1} per insert)");
Console.WriteLine($"  segments checked per read  {before,8:F2}   ({segmentsBefore} segments on disk)");
Console.WriteLine($"  after one more merge       {after,8:F2}");

static List<long> Keys()
{
    ulong x = 2718;
    var output = new List<long>();
    for (int i = 0; i < Inserts; i++)
    {
        unchecked { x = x * 6364136223846793005UL + 1442695040888963407UL; }
        output.Add((long)((x >> 33) % 1_000_000_000UL));
    }
    return output;
}

class BTreeStore
{
    public const int PageSize = 50;
    readonly List<List<long>> pages = [[]];
    readonly List<long> firsts = [0];
    public long DiskWrites;
    public long KeysWritten;

    public void Insert(long key)
    {
        int i = Math.Max(UpperBound(firsts, key) - 1, 0);
        var page = pages[i];
        page.Insert(UpperBound(page, key), key);
        DiskWrites += 1;
        KeysWritten += page.Count;
        if (page.Count > PageSize)
        {
            int mid = page.Count / 2;
            var left = page.GetRange(0, mid);
            var right = page.GetRange(mid, page.Count - mid);
            pages[i] = left;
            pages.Insert(i + 1, right);
            firsts.Insert(i + 1, right[0]);
            DiskWrites += 2;
        }
        firsts[i] = pages[i][0];
    }

    public int PagesReadPerLookup()
    {
        int height = 1, n = pages.Count;
        while (n > 1)
        {
            n = (n + PageSize - 1) / PageSize;
            height += 1;
        }
        return height;
    }

    static int UpperBound(List<long> list, long key)
    {
        int lo = 0, hi = list.Count;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (list[mid] <= key) lo = mid + 1; else hi = mid;
        }
        return lo;
    }
}

class LsmStore
{
    public const int MemtableSize = 1_000;
    public const int MergeAt = 4;
    HashSet<long> memtable = [];
    public List<List<long>> Segments = [];
    public long DiskWrites;
    public long KeysWritten;

    public void Insert(long key)
    {
        memtable.Add(key);
        if (memtable.Count >= MemtableSize) Flush();
    }

    public void Flush()
    {
        if (memtable.Count == 0) return;
        var segment = memtable.Order().ToList();
        Segments.Add(segment);
        DiskWrites += 1;
        KeysWritten += segment.Count;
        memtable = [];
        if (Segments.Count >= MergeAt) Merge();
    }

    public void Merge()
    {
        var merged = Segments.SelectMany(s => s).Distinct().Order().ToList();
        Segments = [merged];
        DiskWrites += 1;
        KeysWritten += merged.Count;
    }

    public int SegmentsChecked(long key)
    {
        int checkedCount = 0;
        for (int s = Segments.Count - 1; s >= 0; s--)
        {
            checkedCount += 1;
            int j = Segments[s].BinarySearch(key);
            if (j >= 0) break;
        }
        return checkedCount;
    }
}
