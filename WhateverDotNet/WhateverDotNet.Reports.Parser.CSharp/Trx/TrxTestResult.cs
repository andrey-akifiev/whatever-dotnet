namespace WhateverDotNet.Reports.Parser.CSharp.Trx;

public class TrxTestResult
{
    public string? TestName { get; init; }

    public string? ClassName { get; init; }
    
    public TimeSpan? Duration { get; init; }

    public string? Outcome { get; init; }

    public string? StdOut { get; init; }

    public string? StdErr { get; init; }

    /// <summary>
    /// Work item id from TRX property key <c>Test Id</c> / <c>TestId</c>, when present and non-empty.
    /// </summary>
    public string? WorkItemTestId { get; init; }

    /// <summary>
    /// Display title from TRX property key <c>TestName</c> / <c>Test Name</c>, when present and non-empty.
    /// </summary>
    public string? WorkItemTestTitle { get; init; }

    /// <summary>
    /// Remaining <c>UnitTest/Properties</c> entries (tags and other metadata). Empty values are stored as <c>true</c>.
    /// </summary>
    public Dictionary<string, object>? PropertyAttributes { get; init; }
}
