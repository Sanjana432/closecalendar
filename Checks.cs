internal static class Checks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static void Run()
    {
        var cancelled = Schedule.Build(Program.Sample("cancel"));
        Check(cancelled.ChangeCents == -3100, "Cancellation should remove December's unearned amount.");
        Check(cancelled.Closes.Take(2).All(close => close.ChangeCents == 0), "Earlier closes must remain intact.");
        var amended = Schedule.Build(Program.Sample("amend"));
        Check(amended.ChangeCents == 1400 && amended.Closes.Single(close => close.Month == "2026-12").ChangeCents == 1400,
            "Amendment should only change December.");
        Check(amended.Closes.Sum(close => close.RevisedCents) == amended.RevisedCents, "Revised totals reconcile.");
        var leap = Schedule.Build(new Portfolio([new Contract("LEAP", new DateOnly(2024, 1, 1), new DateOnly(2024, 4, 1), 9100)]));
        Check(leap.Closes.Select(close => close.RevisedCents).SequenceEqual([3100L, 2900L, 3100L]),
            "Leap February should contain 29 days.");
        var penny = Schedule.Build(new Portfolio([new Contract("PENNY", new DateOnly(2024, 2, 28), new DateOnly(2024, 3, 2), 1)]));
        Check(penny.Closes.Sum(close => close.RevisedCents) == 1, "Cumulative rounding must conserve a cent.");
        bool rejected = false;
        try { Schedule.Build(Program.Sample("cancel") with { Revision = new Revision("MISSING", new DateOnly(2026, 12, 1), "cancel") }); }
        catch (ArgumentException) { rejected = true; }
        Check(rejected, "Unknown revision target must be rejected.");
        Console.WriteLine("CloseCalendar checks passed.");
    }
}
