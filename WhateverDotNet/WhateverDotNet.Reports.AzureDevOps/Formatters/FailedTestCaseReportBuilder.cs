using System.Text;

using WhateverDotNet.Reports.Abstractions;

namespace WhateverDotNet.Reporting.AzureDevOps.Formatters;

/// <summary>
/// Builds the HTML step table attached to a failed Azure DevOps test result so it can be pasted into a bug.
/// </summary>
public static class FailedTestCaseReportBuilder
{
    public static string GetAttachmentFileName(WhateverTestCase testCase)
        => $"{testCase.Id} - Full Scenario.txt";

    public static string Build(WhateverTestCase testCase)
    {
        ArgumentNullException.ThrowIfNull(testCase);

        WhateverTestStep[] steps = testCase.TestSteps?.ToArray() ?? [];
        StringBuilder report = new();
        report.AppendLine("<table>");
        report.AppendLine("<tr><th>Step</th><th>Outcome</th><th>Action</th></tr>");

        if (steps.Length == 0)
        {
            AppendRow(report, 1, "Failed", testCase.Error, expectedResult: null, actualResult: null, isFailed: true);
        }
        else
        {
            for (int index = 0; index < steps.Length; index++)
            {
                bool isFailed = index == steps.Length - 1;
                WhateverTestStep step = steps[index];
                string? actualResult = isFailed && string.IsNullOrWhiteSpace(step.ActualResult)
                    ? testCase.Error
                    : step.ActualResult;

                AppendRow(
                    report,
                    index + 1,
                    isFailed ? "Failed" : "Passed",
                    step.Action,
                    isFailed ? step.ExpectedResult : null,
                    isFailed || !string.IsNullOrWhiteSpace(step.ActualResult) ? actualResult : null,
                    isFailed);
            }
        }

        report.AppendLine("</table>");
        return report.ToString();
    }

    private static void AppendRow(
        StringBuilder report,
        int stepNumber,
        string outcome,
        string? action,
        string? expectedResult,
        string? actualResult,
        bool isFailed)
    {
        report.AppendLine($"<tr><td>{stepNumber}</td><td>{outcome}</td>");
        report.AppendLine("<td>");
        AppendBlock(report, action);

        if (isFailed)
        {
            if (!string.IsNullOrWhiteSpace(expectedResult))
            {
                report.AppendLine();
                report.AppendLine("<b>Expected Result</b>");
                report.AppendLine();
                AppendBlock(report, expectedResult);
            }

            if (!string.IsNullOrWhiteSpace(actualResult))
            {
                report.AppendLine();
                report.AppendLine("<b>Actual Result</b>");
                report.AppendLine();
                AppendBlock(report, actualResult);
            }
        }
        else if (!string.IsNullOrWhiteSpace(actualResult))
        {
            report.AppendLine();
            report.AppendLine("Actual Result:");
            report.AppendLine();
            AppendBlock(report, actualResult);
        }

        report.AppendLine();
        report.AppendLine("</td>");
        report.AppendLine("</tr>");
    }

    private static void AppendBlock(StringBuilder report, string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        string encoded = EncodeHtml(text);
        if (UseJsonFence(text))
        {
            report.AppendLine();
            report.AppendLine("```json");
            report.AppendLine(encoded);
            report.AppendLine("```");
            return;
        }

        report.Append("<pre>").Append(encoded).AppendLine("</pre>");
    }

    private static bool UseJsonFence(string text)
        => text.Contains('\n') || text.Contains('{') || text.Contains('[');

    private static string EncodeHtml(string value)
        => value
            .Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);
}
