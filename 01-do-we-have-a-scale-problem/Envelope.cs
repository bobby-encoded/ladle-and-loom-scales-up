using System.Globalization;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

const double SecondsPerDay = 86_400;
const double OneBoxRps = 300;
const double Headroom = 0.7;
const double AvgResponseKb = 60;
const double OrderRowKb = 2;

Console.WriteLine($"Rule of thumb: 1,000,000 requests/day = {1_000_000 / SecondsPerDay:F1} per second\n");
Estimate("Normal day",            40_000, 25, 3, 0.80,    400);
Estimate("Viral video day",      600_000, 25, 8, 0.80,  6_000);
Estimate("Winter Market sale", 1_200_000, 30, 6, 0.80, 30_000);
StoragePerYear(400);

void Estimate(string name, long visitors, int requestsPerVisit, int peakFactor, double staticShare, int orders)
{
    long perDay = visitors * requestsPerVisit;
    double avgRps = perDay / SecondsPerDay;

    double peakRps = avgRps * peakFactor;

    double appPeakRps = peakRps * (1 - staticShare);

    double usable = OneBoxRps * Headroom;
    int boxesWithCdn = (int)Math.Ceiling(appPeakRps / usable);
    int boxesWithoutCdn = (int)Math.Ceiling(peakRps / usable);

    double peakOrdersPerSec = orders / SecondsPerDay * peakFactor;
    double peakMbit = peakRps * AvgResponseKb * 8 / 1000;

    Console.WriteLine($"== {name}");
    Console.WriteLine($"   requests/day          {perDay,12:N0}");
    Console.WriteLine($"   average per second    {avgRps,12:N1}");
    Console.WriteLine($"   peak per second       {peakRps,12:N1}   (x{peakFactor} in the busiest hour)");
    Console.WriteLine($"   peak reaching the app {appPeakRps,12:N1}   (CDN serves {staticShare * 100:F0}%)");
    Console.WriteLine($"   app servers needed    {boxesWithCdn,12}   ({boxesWithoutCdn} without a CDN)");
    Console.WriteLine($"   orders/sec at peak    {peakOrdersPerSec,12:N2}   (database writes are tiny)");
    Console.WriteLine($"   bandwidth at peak     {peakMbit,12:N1}   Mbit/s");
    Console.WriteLine();
}

void StoragePerYear(int ordersPerDay)
{
    double mb = ordersPerDay * OrderRowKb * 365 / 1000;
    Console.WriteLine($"== Order storage for a year at {ordersPerDay:N0} orders/day: {mb:N1} MB");
}
