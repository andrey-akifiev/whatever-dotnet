namespace WhateverDotNet.Reports.Parser.CSharp;

/// <summary>
/// Format patterns aligned with <c>TestExecutionLoggerOptions</c> in WhateverDotNet.API.Abstractions (logging).
/// Each pattern must contain <c>{0}</c> for the logged body segment; the line before <c>{0}</c> (after trimming) is the section header in StdOut.
/// </summary>
public sealed class TestLogParserOptions
{
    /// <summary>
    /// Format string used for actual results (e.g. <c>ACTUAL RESULT:\n{0}\n</c>).
    /// </summary>
    public string? ActualResultPattern { get; set; }

    /// <summary>
    /// Format string used for expected results (e.g. <c>EXPECTED RESULT:\n{0}\n</c>).
    /// </summary>
    public string? ExpectedResultPattern { get; set; }

    /// <summary>
    /// Format string used for preconditions (e.g. <c>PRECONDITION:\n{0}\n</c>).
    /// </summary>
    public string? PreconditionPattern { get; set; }

    /// <summary>
    /// Format string used for shared steps, if any; parsed the same way as <see cref="StepPattern"/>.
    /// </summary>
    public string? SharedStepPattern { get; set; }

    /// <summary>
    /// Format string used for steps (e.g. <c>STEP:\n{0}\n</c>).
    /// </summary>
    public string? StepPattern { get; set; }

    /// <summary>
    /// Default patterns matching typical test execution logger usage.
    /// </summary>
    public static TestLogParserOptions Default { get; } = new()
    {
        ActualResultPattern = "ACTUAL RESULT:\n{0}\n",
        ExpectedResultPattern = "EXPECTED RESULT:\n{0}\n",
        PreconditionPattern = "PRECONDITION:\n{0}\n",
        StepPattern = "STEP:\n{0}\n",
    };
}
