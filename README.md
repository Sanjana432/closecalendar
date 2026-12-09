# CloseCalendar

CloseCalendar helps a finance team inspect how a contractual amendment or cancellation changes monthly allocations. It runs a C# schedule through a local ASP.NET Core dashboard or a terminal and reconciles every period in integer cents.

## Run

Use the .NET 10 SDK. From the repository, run:

~~~sh
dotnet run -- serve
dotnet run -- demo cancel
dotnet run -- demo amend
dotnet run -- self-test
~~~

Open [the period review](http://127.0.0.1:8208/). Cancel the ORBIT contract on December 1. The revised schedule drops $31 from the December close and preserves October and November. Switch to the amendment and see the same December close gain $14. Select a month to review each contract's allocation and cumulative total.

## Analyze your own example

Paste an object into **Analyze contract JSON** or save it and run `dotnet run -- schedule portfolio.json`.

~~~json
{
  "contracts": [{"id":"ORBIT","start":"2026-10-01","end":"2027-01-01","cents":9200}],
  "revision": {"contractId":"ORBIT","effective":"2026-12-01","kind":"amend","remainingCents":4500}
}
~~~

The start date is inclusive and the end date is exclusive. A revision affects one contract. Cancellation sets its remaining amount to zero. An amendment replaces the amount still to allocate from its effective date to the original end. Use a date within the contract term and omit the revision for the baseline.

## Allocation mechanics

The scheduler measures cumulative elapsed calendar days, rounds cumulative recognition half-up to a cent, and differences adjacent month boundaries. The result conserves the original amount even when it divides unevenly across days. Revisions retain the amount recognized before their effective date and apply the same rule to the remainder. Dates include leap days. Input is limited to 128 contracts within a 1,096-day span.

The sample uses a fictional straight-line daily policy. It does not model multiple performance obligations, billing, taxes, or an accounting standard. The built-in checks cover an amendment, a cancellation, leap-year allocation, cent conservation, and invalid revision targets.

[Engineering walkthrough](ENGINEERING.md) covers a reproducible comparison, the expected evidence, and the model boundary.
