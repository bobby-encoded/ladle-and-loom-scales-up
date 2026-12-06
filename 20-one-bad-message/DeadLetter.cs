using System.Globalization;
using static Settings;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

Console.WriteLine($"{Messages} order emails from 2:00 pm, one every {Spacing} s. leo's two emails arrive at {Clock(300)} and {Clock(330)}.");
Console.WriteLine($"The provider times out from {Clock(BlipStart)} to {Clock(BlipEnd)}.\n");
Run("1. retry everything forever (what happened on Tuesday)", "forever");
Run("2. retry 5 times, then park in a dead-letter queue", "five tries");
Run("3. park permanent errors at once; back off on temporary ones", "classify");

static string Clock(int second)
{
    int m = second / 60, s = second % 60;
    return $"{2 + m / 60}:{m % 60:D2}:{s:D2} pm";
}

static string Duration(int seconds) => seconds >= 60 ? $"{seconds / 60} min {seconds % 60} s" : $"{seconds} s";

static string Provider(int message, int now, bool fixedAddresses = false)
{
    if (Leo.Contains(message) && !fixedAddresses) return "permanent";
    if (now >= BlipStart && now < BlipEnd) return "temporary";
    return "ok";
}

static void Run(string title, string policy)
{
    var arrivals = new Queue<(int Message, int Arrived)>();
    for (int i = 1; i <= Messages; i++) arrivals.Enqueue((i, (i - 1) * Spacing));
    var lane = new LinkedList<(int Message, int Arrived)>();
    var deadLetters = new List<(int Message, string Answer, int Tries)>();
    var attempts = new Dictionary<int, int>();
    int now = 0, sent = 0, worst = 0;

    while (now < End)
    {
        while (arrivals.Count > 0 && arrivals.Peek().Arrived <= now) lane.AddLast(arrivals.Dequeue());
        if (lane.Count == 0)
        {
            if (arrivals.Count == 0) break;
            now = arrivals.Peek().Arrived;
            continue;
        }

        var (message, arrived) = lane.First!.Value;
        string answer = Provider(message, now);
        now += 1;
        if (answer == "ok")
        {
            lane.RemoveFirst();
            sent++;
            worst = Math.Max(worst, now - arrived);
            continue;
        }

        int tries = attempts[message] = attempts.GetValueOrDefault(message) + 1;
        if (policy == "forever")
            now += 5;
        else if (policy == "five tries")
        {
            if (tries < MaxTries) now += 5;
            else { deadLetters.Add((message, answer, tries)); lane.RemoveFirst(); }
        }
        else
        {
            if (answer == "permanent" || tries == MaxTries)
            { deadLetters.Add((message, answer, tries)); lane.RemoveFirst(); }
            else now += 5 * (1 << (tries - 1));
        }
    }

    int waiting = lane.Count + arrivals.Count(a => a.Arrived < End);
    int oldest = lane.Count > 0 ? End - lane.First!.Value.Arrived : 0;
    Console.WriteLine(title);
    Console.WriteLine($"   by 3:00 pm: {sent} sent, {waiting} waiting, {deadLetters.Count} in the dead-letter queue");
    Console.WriteLine($"   oldest email still waiting: {Duration(oldest)}   worst wait for a sent email: {Duration(worst)}");
    Console.WriteLine($"   tries on leo's first email: {attempts.GetValueOrDefault(11)}");
    foreach (var (message, answer, tries) in deadLetters)
    {
        string who = Leo.Contains(message) ? "leo" : "a good address";
        Console.WriteLine($"   parked: email {message,3} ({who}, {answer} error, after {tries} {(tries == 1 ? "try" : "tries")})");
    }
    if (deadLetters.Count > 0)
    {
        int resent = deadLetters.Count(d => Provider(d.Message, End, fixedAddresses: true) == "ok");
        Console.WriteLine($"   redrive after leo's address is fixed: {resent} of {deadLetters.Count} sent");
    }
    Console.WriteLine();
}

static class Settings
{
    public const int Spacing = 30;
    public const int Messages = 120;
    public static readonly HashSet<int> Leo = [11, 12];
    public const int BlipStart = 1800, BlipEnd = 1850;
    public const int End = 3600;
    public const int MaxTries = 5;
}
