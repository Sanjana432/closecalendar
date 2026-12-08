using System.Globalization;
using System.Text.RegularExpressions;

public sealed record Contract(string Id, DateOnly Start, DateOnly End, long Cents);
public sealed record Revision(string ContractId, DateOnly Effective, string Kind, long? RemainingCents = null);
public sealed record Portfolio(Contract[] Contracts, Revision? Revision = null);
public sealed record Contribution(string Id, long BaselineCents, long RevisedCents, long ChangeCents);
public sealed record Close(string Month, long BaselineCents, long RevisedCents, long ChangeCents,
    long BaselineCumulativeCents, long RevisedCumulativeCents, Contribution[] Contracts);
public sealed record Report(Close[] Closes, long BaselineCents, long RevisedCents, long ChangeCents, Revision? Revision);

public static partial class Schedule
{
    private const long MaxCents = 100_000_000;
    private const int MaxDays = 1096;

    [GeneratedRegex(@"^[A-Z][A-Z0-9-]{0,19}$")]
    private static partial Regex NamePattern();

    public static Report Build(Portfolio input)
    {
        Validate(input);
        var from = input.Contracts.Min(contract => contract.Start);
        var end = input.Contracts.Max(contract => contract.End);
        if (end.DayNumber - from.DayNumber > MaxDays)
            throw new ArgumentException("The collection must span at most 1,096 days.");

        var month = new DateOnly(from.Year, from.Month, 1);
        List<Close> closes = [];
        long baselineTotal = 0, revisedTotal = 0;
        while (month < end)
        {
            DateOnly next = month.AddMonths(1);
            var rows = input.Contracts
                .Where(contract => contract.Start < next && contract.End > month)
                .Select(contract => ForMonth(contract, input.Revision, month, next))
                .ToArray();
            long baseline = rows.Sum(row => row.BaselineCents);
            long revised = rows.Sum(row => row.RevisedCents);
            baselineTotal += baseline;
            revisedTotal += revised;
            closes.Add(new Close(month.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                baseline, revised, revised - baseline, baselineTotal, revisedTotal, rows));
            month = next;
        }
        return new Report([.. closes], baselineTotal, revisedTotal, revisedTotal - baselineTotal, input.Revision);
    }

    private static void Validate(Portfolio input)
    {
        if (input.Contracts is null || input.Contracts.Length is < 1 or > 128)
            throw new ArgumentException("Provide 1 to 128 contracts.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (Contract contract in input.Contracts)
        {
            if (contract is null || contract.Id is null || !NamePattern().IsMatch(contract.Id) || !ids.Add(contract.Id))
                throw new ArgumentException("Use unique uppercase contract IDs of up to 20 characters.");
            int duration = contract.End.DayNumber - contract.Start.DayNumber;
            if (contract.Start.Year is < 2000 or > 2199 || contract.End.Year > 2199 ||
                duration is < 1 or > MaxDays || contract.Cents is < 1 or > MaxCents)
                throw new ArgumentException($"Contract {contract.Id} needs valid dates and whole positive cents.");
        }
        if (input.Revision is not { } revision) return;
        Contract? target = input.Contracts.FirstOrDefault(contract => contract.Id == revision.ContractId);
        if (target is null || revision.Effective < target.Start || revision.Effective >= target.End)
            throw new ArgumentException("The revision must take effect within its contract term.");
        if (revision.Kind == "cancel" && revision.RemainingCents is null) return;
        if (revision.Kind == "amend" && revision.RemainingCents is >= 0 and <= MaxCents) return;
        throw new ArgumentException("Use cancel without remaining cents or amend with 0 to 100,000,000 remaining cents.");
    }

    private static long Accrued(long cents, DateOnly start, DateOnly end, DateOnly through)
    {
        int term = end.DayNumber - start.DayNumber;
        int elapsed = Math.Clamp(through.DayNumber - start.DayNumber, 0, term);
        return (cents * elapsed + term / 2) / term;
    }

    private static long Revised(Contract contract, Revision? revision, DateOnly through)
    {
        if (revision is null || revision.ContractId != contract.Id || through <= revision.Effective)
            return Accrued(contract.Cents, contract.Start, contract.End, through);
        long prior = Accrued(contract.Cents, contract.Start, contract.End, revision.Effective);
        long rest = Accrued(revision.RemainingCents ?? 0, revision.Effective, contract.End, through);
        return prior + rest;
    }

    private static Contribution ForMonth(Contract contract, Revision? revision, DateOnly month, DateOnly next)
    {
        long baseline = Accrued(contract.Cents, contract.Start, contract.End, next)
            - Accrued(contract.Cents, contract.Start, contract.End, month);
        long revised = Revised(contract, revision, next) - Revised(contract, revision, month);
        return new Contribution(contract.Id, baseline, revised, revised - baseline);
    }
}
