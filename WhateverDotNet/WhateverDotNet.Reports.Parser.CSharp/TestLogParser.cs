using System.Text;
using WhateverDotNet.Reports.Abstractions;

namespace WhateverDotNet.Reports.Parser.CSharp;

/// <summary>
/// Parses TRX <c>StdOut</c> produced with structured section markers derived from <see cref="TestLogParserOptions"/> patterns.
/// Each precondition, step, or shared-step section becomes its own <see cref="WhateverTestStep"/>; expected and actual
/// blocks attach to the preceding step. Section bodies run until a blank line (or the next header / Fluent Assertions trailer).
/// </summary>
public static class TestLogParser
{
    /// <summary>
    /// Parses raw stdout into test steps.
    /// </summary>
    public static IReadOnlyList<WhateverTestStep> ParseSteps(string stdOut, TestLogParserOptions? options = null)
    {
        if (string.IsNullOrWhiteSpace(stdOut))
        {
            return Array.Empty<WhateverTestStep>();
        }

        MarkerSet markers = MarkerSet.Resolve(options ?? TestLogParserOptions.Default);
        string[] lines = stdOut.Split(["\r\n", "\r", "\n"], StringSplitOptions.None);
        List<Section> sections = ParseSections(lines, markers);

        List<StepDraft> drafts = new();

        foreach (Section section in sections)
        {
            switch (section.Kind)
            {
                case SectionKind.Precondition:
                case SectionKind.Step:
                case SectionKind.SharedStep:
                    drafts.Add(new StepDraft { Action = section.Body });
                    break;
                case SectionKind.ExpectedResult:
                    AppendExpectedToPrecedingStep(drafts, section.Body);
                    break;
                case SectionKind.ActualResult:
                    AppendActualToPrecedingStep(drafts, section.Body);
                    break;
            }
        }

        List<WhateverTestStep> steps = new(drafts.Count);
        foreach (StepDraft d in drafts)
        {
            steps.Add(
                new WhateverTestStep
                {
                    Action = d.Action,
                    ExpectedResult = d.Expected,
                    ActualResult = d.Actual,
                });
        }

        return steps;
    }

    private static void AppendExpectedToPrecedingStep(List<StepDraft> drafts, string body)
    {
        StepDraft? target = GetLastStepForAttachment(drafts);
        if (target == null)
        {
            return;
        }

        target.Expected = string.IsNullOrEmpty(target.Expected)
            ? body
            : target.Expected + "\n\n" + body;
    }

    private static void AppendActualToPrecedingStep(List<StepDraft> drafts, string body)
    {
        StepDraft? target = GetLastStepForAttachment(drafts);
        if (target == null)
        {
            return;
        }

        target.Actual = string.IsNullOrEmpty(target.Actual)
            ? body
            : target.Actual + "\n\n" + body;
    }

    private static StepDraft? GetLastStepForAttachment(List<StepDraft> drafts) =>
        drafts.Count == 0 ? null : drafts[^1];

    private static List<Section> ParseSections(string[] lines, MarkerSet markers)
    {
        List<Section> sections = new();
        int i = 0;
        while (i < lines.Length)
        {
            string trimmed = lines[i].Trim();
            if (!TryGetSectionKind(trimmed, markers, out SectionKind kind))
            {
                i++;
                continue;
            }

            i++;
            StringBuilder body = new();
            while (i < lines.Length)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line))
                {
                    break;
                }

                string t = line.Trim();
                if (markers.IsSectionHeader(t) || IsFluentAssertionsNoise(t))
                {
                    break;
                }

                body.AppendLine(line);
                i++;
            }

            if (i < lines.Length && string.IsNullOrWhiteSpace(lines[i]))
            {
                i++;
            }

            sections.Add(new Section(kind, body.ToString().TrimEnd()));
        }

        return sections;
    }

    private static bool TryGetSectionKind(string trimmedLine, MarkerSet markers, out SectionKind kind)
    {
        if (trimmedLine == markers.PreconditionMarker)
        {
            kind = SectionKind.Precondition;
            return true;
        }

        if (trimmedLine == markers.StepMarker)
        {
            kind = SectionKind.Step;
            return true;
        }

        if (markers.SharedStepMarker != null && trimmedLine == markers.SharedStepMarker)
        {
            kind = SectionKind.SharedStep;
            return true;
        }

        if (trimmedLine == markers.ExpectedResultMarker)
        {
            kind = SectionKind.ExpectedResult;
            return true;
        }

        if (trimmedLine == markers.ActualResultMarker)
        {
            kind = SectionKind.ActualResult;
            return true;
        }

        kind = default;
        return false;
    }

    /// <summary>
    /// StdOut after structured blocks often contains Fluent Assertions license text starting with "Warning:".
    /// </summary>
    private static bool IsFluentAssertionsNoise(string trimmedLine) =>
        trimmedLine.StartsWith("Warning:", StringComparison.OrdinalIgnoreCase);

    private enum SectionKind
    {
        Precondition,
        Step,
        SharedStep,
        ExpectedResult,
        ActualResult,
    }

    private readonly record struct Section(SectionKind Kind, string Body);

    private sealed class StepDraft
    {
        public string Action { get; set; } = string.Empty;
        public string Expected { get; set; } = string.Empty;
        public string? Actual { get; set; }
    }

    private readonly struct MarkerSet
    {
        public MarkerSet(
            string preconditionMarker,
            string stepMarker,
            string? sharedStepMarker,
            string expectedResultMarker,
            string actualResultMarker)
        {
            PreconditionMarker = preconditionMarker;
            StepMarker = stepMarker;
            SharedStepMarker = sharedStepMarker;
            ExpectedResultMarker = expectedResultMarker;
            ActualResultMarker = actualResultMarker;
        }

        public string PreconditionMarker { get; }
        public string StepMarker { get; }
        public string? SharedStepMarker { get; }
        public string ExpectedResultMarker { get; }
        public string ActualResultMarker { get; }

        public static MarkerSet Resolve(TestLogParserOptions o)
        {
            string? shared = null;
            if (!string.IsNullOrWhiteSpace(o.SharedStepPattern))
            {
                string candidate = ExtractHeaderLine(o.SharedStepPattern, string.Empty);
                shared = string.IsNullOrWhiteSpace(candidate) ? null : candidate;
            }

            return new MarkerSet(
                ExtractHeaderLine(o.PreconditionPattern, "PRECONDITION:"),
                ExtractHeaderLine(o.StepPattern, "STEP:"),
                shared,
                ExtractHeaderLine(o.ExpectedResultPattern, "EXPECTED RESULT:"),
                ExtractHeaderLine(o.ActualResultPattern, "ACTUAL RESULT:"));
        }

        public bool IsSectionHeader(string trimmedLine)
        {
            if (trimmedLine == PreconditionMarker
                || trimmedLine == StepMarker
                || trimmedLine == ExpectedResultMarker
                || trimmedLine == ActualResultMarker)
            {
                return true;
            }

            return SharedStepMarker != null && trimmedLine == SharedStepMarker;
        }

        /// <summary>
        /// Header line is the last non-empty line in the substring before the first <c>{0}</c> placeholder.
        /// </summary>
        private static string ExtractHeaderLine(string? pattern, string fallbackWhenMissingOrInvalid)
        {
            if (string.IsNullOrWhiteSpace(pattern))
            {
                return fallbackWhenMissingOrInvalid;
            }

            int idx = pattern.IndexOf("{0}", StringComparison.Ordinal);
            ReadOnlySpan<char> prefix = idx >= 0 ? pattern.AsSpan(0, idx) : pattern.AsSpan();
            while (prefix.Length > 0 && (prefix[^1] == '\r' || prefix[^1] == '\n' || prefix[^1] == ' '))
            {
                prefix = prefix[..^1];
            }

            int lastNl = prefix.LastIndexOf('\n');
            int lastCr = prefix.LastIndexOf('\r');
            int cut = Math.Max(lastNl, lastCr);
            ReadOnlySpan<char> line = cut >= 0 ? prefix[(cut + 1)..] : prefix;
            line = line.Trim();
            if (line.IsEmpty)
            {
                return string.IsNullOrEmpty(fallbackWhenMissingOrInvalid)
                    ? pattern.Trim()
                    : fallbackWhenMissingOrInvalid;
            }

            return line.ToString();
        }
    }
}
