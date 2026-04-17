namespace WhateverDotNet.Reports.Abstractions;

public class WhateverTestStep
{
    public string? Action { get; init; }
    public string? ExpectedResult { get; init; }
    public string? ActualResult { get; init; }
}