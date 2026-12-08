using System.Xml.Linq;

namespace WhateverDotNet.Reports.Parser.CSharp.Trx;

public class TrxParser
{
    private static readonly XNamespace Ns = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";

    public IReadOnlyList<TrxTestResult> Parse(string trxFilePath)
    {
        XDocument doc = XDocument.Load(trxFilePath);
        Dictionary<string, IReadOnlyDictionary<string, string>> definitionsByTestId = LoadUnitTestPropertiesById(doc);

        XElement? results = doc.Root?.Element(Ns + "Results");

        if (results == null)
        {
            return Array.Empty<TrxTestResult>();
        }

        List<TrxTestResult> list = new();
        foreach (XElement unit in results.Elements(Ns + "UnitTestResult"))
        {
            string testName = (string?)unit.Attribute("testName") ?? string.Empty;
            string? durationStr = (string?)unit.Attribute("duration");
            
            TimeSpan? duration = durationStr is not null ? TimeSpan.Parse(durationStr) : null;
            string outcome = (string?)unit.Attribute("outcome") ?? string.Empty;
            string stdOut = unit.Element(Ns + "Output")?.Element(Ns + "StdOut")?.Value ?? string.Empty;
            string? stdErr = unit.Element(Ns + "Output")?.Element(Ns + "ErrorInfo")?.Value;
            string trxTestId = (string?)unit.Attribute("testId") ?? string.Empty;

            definitionsByTestId.TryGetValue(trxTestId, out IReadOnlyDictionary<string, string>? rawProps);
            (string? workItemId, string? workItemTitle, Dictionary<string, object>? attributes) =
                rawProps != null
                    ? ClassifyTrxProperties(rawProps)
                    : (null, null, null);

            list.Add(
                new TrxTestResult
                {
                    TestName = testName,
                    Duration = duration,
                    Outcome = outcome,
                    StdOut = stdOut,
                    StdErr = stdErr,
                    WorkItemTestId = workItemId,
                    WorkItemTestTitle = workItemTitle,
                    PropertyAttributes = attributes,
                });
        }

        return list;
    }

    /// <summary>
    /// Loads <c>TestDefinitions/UnitTest/Properties</c> keyed by unit test <c>id</c> (matches <c>UnitTestResult@testId</c>).
    /// </summary>
    private static Dictionary<string, IReadOnlyDictionary<string, string>> LoadUnitTestPropertiesById(XDocument doc)
    {
        Dictionary<string, IReadOnlyDictionary<string, string>> map = new(StringComparer.OrdinalIgnoreCase);
        XElement? testDefinitions = doc.Root?.Element(Ns + "TestDefinitions");
        if (testDefinitions == null)
        {
            return map;
        }

        foreach (XElement unitTest in testDefinitions.Elements(Ns + "UnitTest"))
        {
            string? id = (string?)unitTest.Attribute("id");
            if (string.IsNullOrWhiteSpace(id))
            {
                continue;
            }

            Dictionary<string, string> props = new(StringComparer.OrdinalIgnoreCase);
            XElement? propertiesEl = unitTest.Element(Ns + "Properties");
            if (propertiesEl != null)
            {
                foreach (XElement property in propertiesEl.Elements(Ns + "Property"))
                {
                    string key = property.Element(Ns + "Key")?.Value.Trim() ?? string.Empty;
                    if (key.Length == 0)
                    {
                        continue;
                    }

                    string value = property.Element(Ns + "Value")?.Value ?? string.Empty;
                    props[key] = value;
                }
            }

            map[id] = props;
        }

        return map;
    }

    private static (string? WorkItemId, string? WorkItemTitle, Dictionary<string, object>? Attributes) ClassifyTrxProperties(
        IReadOnlyDictionary<string, string> properties)
    {
        string? workItemId = null;
        string? workItemTitle = null;
        Dictionary<string, object> attributes = new(StringComparer.OrdinalIgnoreCase);

        foreach (KeyValuePair<string, string> pair in properties)
        {
            string key = pair.Key;
            string value = pair.Value;

            if (IsWorkItemTestIdKey(key))
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    workItemId = value.Trim();
                }

                continue;
            }

            if (IsWorkItemTestNameKey(key))
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    workItemTitle = value.Trim();
                }

                continue;
            }

            attributes[key] = string.IsNullOrEmpty(value) ? true : value;
        }

        return (workItemId, workItemTitle, attributes.Count > 0 ? attributes : null);
    }

    private static bool IsWorkItemTestIdKey(string key)
    {
        ReadOnlySpan<char> k = key.AsSpan().Trim();
        return k.Equals("Test Id", StringComparison.OrdinalIgnoreCase)
            || k.Equals("TestId", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsWorkItemTestNameKey(string key)
    {
        ReadOnlySpan<char> k = key.AsSpan().Trim();
        return k.Equals("TestName", StringComparison.OrdinalIgnoreCase)
            || k.Equals("Test Name", StringComparison.OrdinalIgnoreCase);
    }
}
