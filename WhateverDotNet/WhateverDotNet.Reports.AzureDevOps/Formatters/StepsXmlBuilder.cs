using System.Xml.Linq;

using WhateverDotNet.Reports.Abstractions;

namespace WhateverDotNet.Reporting.AzureDevOps.Formatters;

/// <summary>
/// Builds Azure DevOps Test Case steps XML (Microsoft.VSTS.TCM.Steps).
/// Schema: lowercase "steps", step id starts at 1; each step has two parameterizedString elements (Action, Expected Result).
/// </summary>
public static class StepsXmlBuilder
{
    public static string BuildStepsXml(IEnumerable<WhateverTestStep>? steps)
    {
        if (steps == null || !steps.Any())
        {
            return @"<steps id=""0""></steps>";
        }

        XElement stepsEl = new("steps", new XAttribute("id", "0"));
        int stepIdx = 1;
        foreach (var step in steps)
        {
            string action = WrapStepCellAsCode(step.Action);
            string expected = BuildExpectedCell(step);
            XElement stepEl = new("step",
                new XAttribute("id", stepIdx.ToString()),
                new XAttribute("type", "ValidateStep"),
                new XElement("parameterizedString", new XAttribute("isformatted", "true"), step.Action),
                new XElement("parameterizedString", new XAttribute("isformatted", "true"), expected),
                new XElement("description"));
            stepsEl.Add(stepEl);
            stepIdx++;
        }
        return stepsEl.ToString(SaveOptions.DisableFormatting);
    }

    private static string BuildExpectedCell(WhateverTestStep step)
    {
        string expected = step.ExpectedResult ?? string.Empty;
        string body;
        if (string.IsNullOrWhiteSpace(step.ActualResult))
        {
            body = expected;
        }
        else
        {
            body = string.IsNullOrWhiteSpace(expected)
                ? "ACTUAL RESULT:\n" + step.ActualResult
                : expected + "\n\nACTUAL RESULT:\n" + step.ActualResult;
        }

        return WrapStepCellAsCode(body);
    }

    /// <summary>
    /// Azure DevOps step fields use HTML when <c>isformatted</c> is true; wrap body as a code block for readable API/JSON text.
    /// </summary>
    private static string WrapStepCellAsCode(string? plainText)
    {
        if (string.IsNullOrEmpty(plainText))
        {
            return string.Empty;
        }

        string escaped = EscapeForParameterizedString(plainText);
        return "<pre><code class=\"language-json\">" + escaped + "</code></pre>";
    }

    private static string EscapeForParameterizedString(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }
        
        return value
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;")
            .Replace("'", "&apos;");
    }
}