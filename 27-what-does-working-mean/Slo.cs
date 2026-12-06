using System.Globalization;
using static Settings;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

var log = RequestLog();
var (attempts, failed) = PerMinute(log);
int total = log.Count, totalFailed = failed.Values.Sum();
Console.WriteLine($"Winter Market sale, {Hhmm(Start)}-{Hhmm(End)}: {total:N0} checkout attempts, {totalFailed} failed\n");

int pings = 0;
double worst = 0;
for (int m = Start; m < End; m++)
{
    pings += BadFrom <= m && m < BadTo ? 20 : 19;
    worst = Math.Max(worst, (double)failed[m] / ((double)attempts[m] * RequestsPerCheckout));
}
Console.WriteLine("1. What the dashboard watched");
Console.WriteLine($"  health checks       {pings:N0} pings, all 200 OK  -> uptime 100.00%");
Console.WriteLine($"  site-wide 5xx rate  worst minute {Pct(worst, 4)}  -> alert at {Pct(SiteAlert, 0)}: never fired\n");

Console.WriteLine($"2. What customers saw (SLI = good checkouts / all checkouts; SLO {Pct(Slo, 1)})");
for (int hour = Start / 60; hour < End / 60; hour++)
{
    int a = 0, f = 0;
    for (int m = hour * 60; m < hour * 60 + 60; m++) { a += attempts[m]; f += failed[m]; }
    double sli = (double)(a - f) / a;
    string flag = sli < Slo ? "   <- below SLO" : "";
    Console.WriteLine($"  {hour:D2}:00  {a,5:N0} attempts  {f,4} failed  {Pct(sli, 2),8}{flag}");
}

int badA = 0, badF = 0;
for (int m = BadFrom; m < BadTo; m++) { badA += attempts[m]; badF += failed[m]; }
long allowed = (long)Math.Round(Checkouts30Days * (1 - Slo), MidpointRounding.ToEven);
double windowBurn = ((double)badF / badA) / (1 - Slo);
Console.WriteLine($"\n3. Error budget: {Pct(Slo, 1)} of ~{Checkouts30Days:N0} checkouts in 30 days -> {allowed} failures allowed");
Console.WriteLine($"  failed today: {totalFailed}   budget used: {Pct((double)totalFailed / allowed, 0)}");
Console.WriteLine($"  {Hhmm(BadFrom)}-{Hhmm(BadTo)}: {badF} of {badA:N0} failed ({Pct((double)badF / badA, 2)}) -> burn rate {windowBurn:F1}x," +
                  $" a 30-day budget gone in {30 * 24 / windowBurn:F1} hours\n");

Console.WriteLine("4. Alert rules on the same log");
Console.WriteLine($"  {"rule",-34}{"pages",6}{"false",8}   {"caught the bug",-17}clears");
Evaluate("any failed checkout in a minute", m => failed[m] > 0);
Evaluate($"burn rate over 1h > {PageBurn}", m => Burn(attempts, failed, m, 60) > PageBurn);
Evaluate($"burn over 1h AND 5m > {PageBurn}",
         m => Burn(attempts, failed, m, 60) > PageBurn && Burn(attempts, failed, m, 5) > PageBurn);

static string Hhmm(int minute) => $"{minute / 60:D2}:{minute % 60:D2}";

static string Pct(double x, int decimals) => (x * 100).ToString("F" + decimals) + "%";

static List<(int minute, int instance, int status)> RequestLog()
{
    var log = new List<(int, int, int)>();
    long turn = 0;
    for (int minute = Start; minute < End; minute++)
    {
        int instances = BadFrom <= minute && minute < BadTo ? 20 : 19;
        int attempts = 32 + (int)Rng.Next(17) + (minute >= 12 * 60 ? 8 : 0);
        for (int i = 0; i < attempts; i++)
        {
            int instance = (int)(turn % instances) + 1;
            turn++;
            ulong roll = Rng.Next(10_000);
            int status;
            if (instance == 20) status = 502;
            else if (BlipFrom <= minute && minute < BlipTo && roll < 2_500) status = 504;
            else if (roll < NoisePer10K) status = 504;
            else status = 200;
            log.Add((minute, instance, status));
        }
    }
    return log;
}

static (Dictionary<int, int> attempts, Dictionary<int, int> failed) PerMinute(List<(int minute, int instance, int status)> log)
{
    var attempts = new Dictionary<int, int>();
    var failed = new Dictionary<int, int>();
    for (int m = Start; m < End; m++) { attempts[m] = 0; failed[m] = 0; }
    foreach (var (minute, _, status) in log)
    {
        attempts[minute]++;
        if (status >= 500) failed[minute]++;
    }
    return (attempts, failed);
}

static double Burn(Dictionary<int, int> attempts, Dictionary<int, int> failed, int minute, int window)
{
    int first = Math.Max(Start, minute - window + 1), a = 0, f = 0;
    for (int m = first; m <= minute; m++) { a += attempts[m]; f += failed[m]; }
    return a > 0 ? ((double)f / a) / (1 - Slo) : 0.0;
}

static void Evaluate(string name, Func<int, bool> firing)
{
    int pages = 0, falsePages = 0;
    int? firstHit = null, stops = null;
    bool was = false;
    for (int minute = Start; minute < End; minute++)
    {
        bool now = firing(minute);
        if (now && !was)
        {
            pages++;
            if (!(BadFrom <= minute && minute < BadTo)) falsePages++;
        }
        if (now && firstHit is null && minute >= BadFrom) firstHit = minute;
        if (!now && stops is null && minute >= BadTo) stops = minute;
        was = now;
    }
    string found = firstHit is int hit ? $"{Hhmm(hit)} (+{hit - BadFrom} min)" : "never";
    Console.WriteLine($"  {name,-34}{pages,6}{falsePages,8}   {found,-17}{(stops is int s ? Hhmm(s) : "-")}");
}

static class Rng
{
    static ulong state = 3141;
    public static ulong Next(ulong n)
    {
        unchecked { state = state * 6364136223846793005UL + 1442695040888963407UL; }
        return (state >> 33) % n;
    }
}

static class Settings
{
    public const int Start = 8 * 60, End = 17 * 60;
    public const int BadFrom = 13 * 60 + 20, BadTo = 14 * 60 + 50;
    public const int BlipFrom = 10 * 60 + 15, BlipTo = 10 * 60 + 17;
    public const ulong NoisePer10K = 4;
    public const int RequestsPerCheckout = 1_200;
    public const double SiteAlert = 0.05;
    public const double Slo = 0.999;
    public const int Checkouts30Days = 60_000;
    public const double PageBurn = 14.4;
}
