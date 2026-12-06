var replicas = new Dictionary<string, int> { ["A"] = 4, ["B"] = 1 };
const int WriteAt = 0;
int[] reads = [1, 2, 3, 4, 5];
string[] order = ["A", "B"];

bool ReplicaHasIt(string name, int second) => second - WriteAt >= replicas[name];

Console.WriteLine("maya posts a review at second 0; her page reloads every second");
Console.WriteLine("replica A is 4 s behind, replica B is 1 s behind\n");
Row("reads at second:", reads.Select(t => t.ToString()));
Row("any replica (A,B,A,B,A)", reads.Select((t, i) => ReplicaHasIt(order[i % 2], t) ? "seen" : "missing"));

Row("stick to one replica (A)", reads.Select(t => ReplicaHasIt("A", t) ? "seen" : "missing"));

int leaderReads = 0;
var results = new List<string>();
for (int i = 0; i < reads.Length; i++)
{
    if (!ReplicaHasIt(order[i % 2], reads[i])) leaderReads++;
    results.Add("seen");
}
Row("read your own writes", results, $"({leaderReads} of {reads.Length} reads went to the leader)");

static void Row(string label, IEnumerable<string> cells, string note = "") =>
    Console.WriteLine($"{label,-28}" + string.Concat(cells.Select(c => $"{c,-9}")) + note);
