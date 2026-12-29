using System.Globalization;
using MeitouPathfinding.Tests;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

// The known code's fingerprints on the MeitouClient this was built against, for Engine/KnownPrints.cs.
if (Environment.GetEnvironmentVariable("MEITOU_PRINTS") == "1")
{
    Prints.Write();
    return 0;
}

var checks = new Checks();
foreach (var (name, run) in RuleTests.All.Concat(WaterTests.All).Concat(SettingsTests.All).Concat(DataPassTests.All).Concat(WorkshopTests.All).Concat(WalkerTests.All).Concat(WalkerChainTests.All).Concat(ChainTests.All).Concat(HazardTests.All).Concat(GateTests.All))
{
    checks.Begin(name);
    try
    {
        run(checks);
    }
    catch (Exception e)
    {
        checks.Fail("threw " + e);
    }
}

Console.WriteLine($"{checks.Tests} tests, {checks.Passed} checks passed, {checks.Failed} failed");
return checks.Failed;

namespace MeitouPathfinding.Tests
{
    /// <summary>
    /// The runner's checks: each failure is printed with its test's name.
    /// </summary>
    sealed class Checks
    {
        string _test = "";

        public int Tests { get; private set; }

        public int Passed { get; private set; }

        public int Failed { get; private set; }

        public void Begin(string name)
        {
            _test = name;
            Tests++;
        }

        public void That(bool condition, string what, string? actual = null)
        {
            if (condition)
            {
                Passed++;
                return;
            }

            Fail(what + (actual is null ? "" : " (got " + actual + ")"));
        }

        public void Equal(float expected, float actual, string what) =>
            That(MathF.Abs(expected - actual) < 1e-4f, $"{what}: {expected}", actual.ToString(CultureInfo.InvariantCulture));

        public void Fail(string what)
        {
            Failed++;
            Console.WriteLine($"FAIL {_test}: {what}");
        }
    }
}
