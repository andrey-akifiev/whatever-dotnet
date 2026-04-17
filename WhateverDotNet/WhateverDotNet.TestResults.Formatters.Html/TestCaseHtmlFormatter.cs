using System.Text.Json;
using Humanizer;
using WhateverDotNet.Reports.Abstractions;

namespace WhateverDotNet.TestResults.Formatters.Html;

public class TestCaseHtmlFormatter
{
    // TODO: Should return a new instance of WhateverTestCase
    // with formatted values of all the properties of the original test case
    public WhateverTestCase FormatTestCase(WhateverTestCase testCase)
    {
        throw new NotImplementedException();
    }

    protected string? FormatDescription(string? description)
    {
        if (string.IsNullOrEmpty(description))
        {
            return description;
        }
        
        return description.Humanize(LetterCasing.Sentence);
    }

    protected string FormatStepAction(string stepAction)
    {
        throw new NotImplementedException();
    }
    
    protected string FormatStepExpectedResult(string expectedResult)
    {
        throw new NotImplementedException();
    }

    protected string FormatTitle(string sourceTitle, string[]? titleTags)
    {
        string tags = titleTags is null || titleTags.Length == 0
            ? string.Empty
            : string.Join("", titleTags.Select(FormatTitleTag));
        
        return $"{tags} {sourceTitle.Humanize(LetterCasing.Title)}";
    }

    protected string FormatTitleTag(string titleTag)
    {
        return $"[{titleTag}]";
    }
}