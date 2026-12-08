using System.Net;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.TeamFoundation.TestManagement.WebApi;
using Microsoft.VisualStudio.Services.TestManagement.TestPlanning.WebApi;

using WhateverDotNet.Reporting.AzureDevOps.AzureDevOpsClient;
using WhateverDotNet.Reporting.AzureDevOps.Contracts;
using WhateverDotNet.Reporting.AzureDevOps.Exceptions;
using WhateverDotNet.Reporting.AzureDevOps.Formatters;
using WhateverDotNet.Reporting.AzureDevOps.Repositories;
using WhateverDotNet.Reports.Abstractions;

using TestConfiguration = Microsoft.VisualStudio.Services.TestManagement.TestPlanning.WebApi.TestConfiguration;
using TestPlan = Microsoft.VisualStudio.Services.TestManagement.TestPlanning.WebApi.TestPlan;
using TestPoint = Microsoft.VisualStudio.Services.TestManagement.TestPlanning.WebApi.TestPoint;
using TestSuite = Microsoft.VisualStudio.Services.TestManagement.TestPlanning.WebApi.TestSuite;
using WorkItem = Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models.WorkItem;

namespace WhateverDotNet.Reporting.AzureDevOps;

public class AzureDevOpsSink(
    AzureDevOpsOptions options,
    EnvironmentsRepository environmentsRepository,
    ReleasesRepository releasesRepository,
    TestCasesRepository testCasesRepository,
    TestConfigurationsRepository testConfigurationsRepository,
    TestPlansRepository testPlansRepository,
    TestPointsRepository testPointsRepository,
    TestRunRepository testRunRepository,
    TestSuitesRepository testSuitesRepository,
    WorkItemsRepository workItemsRepository,
    ILoggerFactory? loggerFactory = null)
    : IAlmSink
{
    private readonly AzureDevOpsOptions _options = options
        ?? throw new ArgumentNullException(nameof(options));
    private readonly EnvironmentsRepository _environmentsRepository = environmentsRepository
        ?? throw new ArgumentNullException(nameof(environmentsRepository));
    private readonly ReleasesRepository _releasesRepository = releasesRepository
        ?? throw new ArgumentNullException(nameof(releasesRepository));
    private readonly TestCasesRepository _testCasesRepository = testCasesRepository
        ?? throw new ArgumentNullException(nameof(testCasesRepository));
    private readonly TestConfigurationsRepository _testConfigurationsRepository = testConfigurationsRepository
        ?? throw new ArgumentNullException(nameof(testConfigurationsRepository));
    private readonly TestPlansRepository _testPlansRepository = testPlansRepository
        ?? throw new ArgumentNullException(nameof(testPlansRepository));
    private readonly TestPointsRepository _testPointsRepository = testPointsRepository
        ?? throw new ArgumentNullException(nameof(testPointsRepository));
    private readonly TestRunRepository _testRunRepository = testRunRepository
        ?? throw new ArgumentNullException(nameof(testRunRepository));
    private readonly TestSuitesRepository _testSuitesRepository = testSuitesRepository
        ?? throw new ArgumentNullException(nameof(testSuitesRepository));
    private readonly WorkItemsRepository _workItemsRepository = workItemsRepository
        ?? throw new ArgumentNullException(nameof(workItemsRepository));
    
    private readonly ILogger? _logger = loggerFactory?.CreateLogger<AzureDevOpsSink>();
    
    public async Task SyncTestCasesAsync(
        WhateverTestCaseSpecification testCaseSpecification,
        IEnumerable<WhateverTestCase> testCases,
        CancellationToken cancellationToken = default)
    {
        string[] testCaseFields = TestCasesRepository
            .DefaultFields
            .Union(testCaseSpecification.StandardFields)
            .Union(testCaseSpecification.CustomFields)
            .Distinct()
            .ToArray();
        
        IEnumerable<int> existingTestCaseIds =
            (await _testCasesRepository
                .GetTestCasesAsync(
                    _options.ProjectName!,
                    _options.AreaPath,
                    testCaseFields,
                    cancellationToken)
                .ConfigureAwait(false))
            .Select(tc => tc.Id!.Value);

        IEnumerable<int> testCaseIdsToUpdate =
            existingTestCaseIds
                .Intersect(
                    // ReSharper disable once PossibleMultipleEnumeration
                    testCases
                        .Where(tc => tc.Id != null && int.TryParse(tc.Id, out _))
                        .Select(tc => int.Parse(tc.Id!)));

        await Parallel.ForEachAsync(
            testCaseIdsToUpdate,
            new ParallelOptions
            {
                CancellationToken = cancellationToken,
                MaxDegreeOfParallelism = Environment.ProcessorCount,
            },
            async (testCaseId, ct) =>
            {
                WhateverTestCase? testCase = testCases.FirstOrDefault(tc => tc.Id == testCaseId.ToString());

                if (testCase is null) return;

                try
                {
                    WorkItem workItem = await _testCasesRepository
                        .UpdateTestCaseAsync(
                            _options.ProjectName!,
                            testCase,
                            testCaseFields,
                            ct)
                        .ConfigureAwait(false);

                    _logger?.LogInformation(
                        "Updated test case with ID {TestCaseId} and title '{TestCaseTitle}'",
                        workItem.Id,
                        workItem.Fields["System.Title"]);
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                }
            });

        await Parallel.ForEachAsync(
            testCases
                .Where(tc => !testCaseIdsToUpdate.Contains(int.Parse(tc.Id ?? "-1"))),
            new ParallelOptions
            {
                CancellationToken = cancellationToken,
                MaxDegreeOfParallelism = Environment.ProcessorCount,
            },
        async (testCase, ct) =>
            {
                WorkItem workItem = await _testCasesRepository
                    .CreateTestCaseAsync(
                        _options.ProjectName!,
                        testCase,
                        testCaseFields,
                        ct)
                    .ConfigureAwait(false);
                
                testCase.Id = workItem.Id.ToString();
                
                _logger?.LogInformation(
                    "Created test case with ID {TestCaseId} and title '{TestCaseTitle}'",
                    workItem.Id,
                    workItem.Fields["System.Title"]);
            });
    }

    public async Task SyncTestResultsAsync(
        IEnumerable<WhateverTestCase> testCases,
        WhateverTestRunSpecification options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(testCases, nameof(testCases));
        ArgumentException.ThrowIfNullOrWhiteSpace(options.ConfigurationName, nameof(options.ConfigurationName));
        ArgumentException.ThrowIfNullOrWhiteSpace(options.TestPlanName, nameof(options.TestPlanName));
        ArgumentException.ThrowIfNullOrWhiteSpace(options.TestRunName, nameof(options.TestRunName));
        ArgumentException.ThrowIfNullOrWhiteSpace(options.TestSuiteName, nameof(options.TestSuiteName));
        
        TestPlan testPlan = await _testPlansRepository
            .GetTestPlanByNameAsync(options.TestPlanName, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new TestPlanNotFoundException(_options.ProjectName!, options.TestPlanName);

        TestSuite testSuite = await _testSuitesRepository
            .GetTestSuiteByNameAsync(options.TestPlanName, options.TestSuiteName, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new TestSuiteNotFoundException(_options.ProjectName!, testPlan.Id, options.TestSuiteName);
        
        TestConfiguration testConfiguration = await _testConfigurationsRepository
            .GetTestConfigurationByNameAsync(options.ConfigurationName, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new TestConfigurationNotFoundException(_options.ProjectName!, options.ConfigurationName);

        int? releaseId = null;
        if (!string.IsNullOrWhiteSpace(options.ReleaseName))
        {
            releaseId = (await _releasesRepository
                    .GetReleaseAsync(options.ReleaseName, cancellationToken)
                    .ConfigureAwait(false))
                ?.Id;
        }
        
        int? environmentId = null;
        if (!string.IsNullOrWhiteSpace(options.ReleaseName)
            && !string.IsNullOrWhiteSpace(options.EnvironmentName))
        {
            environmentId = (await _environmentsRepository
                    .GetEnvironmentAsync(options.ReleaseName, options.EnvironmentName, cancellationToken)
                    .ConfigureAwait(false))
                ?.Id;
        }
        
        TestRun testRun = await _testRunRepository
            .CreateTestRunAsync(
                testPlan.Id,
                options.TestRunName,
                releaseId,
                environmentId,
                cancellationToken)
            .ConfigureAwait(false);
        
        int[] testCaseIdsToPublish = testCases
            .Where(tc => tc.Id is not null && int.TryParse(tc.Id, out _))
            .Select(tc => int.Parse(tc.Id!))
            .Distinct()
            .ToArray();

        TestPoint[] allTestPoints = await EnsureTestPointsForConfigurationAsync(
                testPlan.Id,
                testSuite.Id,
                testCaseIdsToPublish,
                testConfiguration,
                cancellationToken)
            .ConfigureAwait(false);

        TestPoint[] testPoints = allTestPoints
            .Where(tp => tp.Configuration.Id == testConfiguration.Id)
            .ToArray();

        List<TestCaseResult> testCaseResults = new();

        foreach (WhateverTestCase testCase in testCases)
        {
            if (testCase.Id is null) continue;
            
            int lastRevision = (await _workItemsRepository
                .GetWorkItemAsync(int.Parse(testCase.Id), cancellationToken: cancellationToken)
                .ConfigureAwait(false))
                .Rev
                !.Value;
            
            IEnumerable<TestCaseResult> results = testPoints
                .Where(tp => tp.testCaseReference.Id == int.Parse(testCase.Id))
                .Select(tp => Generate(
                    testRun,
                    testCase,
                    testPlan,
                    testSuite,
                    tp,
                    tp.Configuration,
                    lastRevision));
            
            testCaseResults.AddRange(results);
        }

        if (testCaseResults.Count == 0)
        {
            string configurationNames = string.Join(
                ", ",
                allTestPoints
                    .Select(tp => tp.Configuration.Name)
                    .Distinct(StringComparer.OrdinalIgnoreCase));

            throw new InvalidOperationException(
                "No test results could be mapped to test points for this run. "
                + $"Test cases with IDs: {testCaseIdsToPublish.Length}, "
                + $"test points in suite '{options.TestSuiteName}': {allTestPoints.Length}, "
                + $"test points for configuration '{options.ConfigurationName}' (id {testConfiguration.Id}): {testPoints.Length}. "
                + (configurationNames.Length > 0
                    ? $"Configurations present on suite test points: {configurationNames}. "
                    : string.Empty)
                + "Ensure the test cases are in the suite and the configuration name matches the test plan.");
        }
        
        await _testRunRepository
            .AddTestResultsToTestRunAsync(
                testRun,
                testCaseResults,
                cancellationToken)
            .ConfigureAwait(false);

        TestCaseResult[] addedTestResults = (await _testRunRepository
            .GetTestResultsAsync(testRun, cancellationToken)
            .ConfigureAwait(false))
            .ToArray();

        foreach (TestCaseResult testCaseResult in addedTestResults)
        {
            testCaseResult.State = "Completed";
            WhateverTestCase testCase = testCases?.FirstOrDefault(tc => tc.Id == testCaseResult.TestCase.Id);
            
            WorkItem workItem = await _workItemsRepository
                .GetWorkItemAsync(
                    int.Parse(testCaseResult.TestCase.Id),
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            
            workItem.Fields.TryGetValue(TestCaseStandardFields.Steps, out object? stepsRawField);

            List<TestIterationDetailsModel> iterations = [
                new TestIterationDetailsModel
                {
                    Id = 1,
                    Outcome = testCase.TestOutcome,
                }
            ];
            
            testCaseResult.IterationDetails = iterations;
            
            if (stepsRawField is null) continue;
            
            string? stepsXml = stepsRawField as string;
            
            if (stepsXml is null) continue;
            
            IReadOnlyList<AzureTestStep> actualTestSteps = ParseActualTestSteps(stepsXml);
            
            if (testCase.TestSteps is not null)
            {
                WhateverTestStep[] testSteps = testCase.TestSteps.ToArray();
            
                List<TestActionResultModel> actionResults = new();
                for (int idx = 0; idx < testSteps.Length; idx++)
                {
                    actionResults.Add(new TestActionResultModel
                    {
                        ActionPath = actualTestSteps[idx].AzureStepId.ToString("x8"),
                        IterationId = 1,
                        StepIdentifier = actualTestSteps[idx].AzureStepId.ToString(),
                        Outcome = "Passed",
                    });
                }
            
                if (testCase.TestOutcome == "Failed")
                {
                    // Mark the last step as failed if the overall test case failed
                    var lastAction = actionResults.Last();
                    lastAction.Comment = testSteps.Last().ActualResult ?? testCase.Error;
                    lastAction.ErrorMessage = testCase.Error;
                    lastAction.Outcome = "Failed";
                }
            
                testCaseResult.IterationDetails[0].ActionResults = actionResults;
            }
        }
        
        await _testRunRepository.UpdateTestResultsAsync(
                testRun,
                addedTestResults,
                cancellationToken)
            .ConfigureAwait(false);
        
        IEnumerable<TestCaseResult> updatedTestResults = await _testRunRepository
            .GetTestResultsAsync(testRun, cancellationToken)
            .ConfigureAwait(false);

        foreach (TestCaseResult testCaseResult in updatedTestResults)
        {
            string? testCaseId = testCaseResult.TestCase?.Id;
            if (testCaseId is null)
            {
                continue;
            }

            WhateverTestCase? testCase = testCases?.FirstOrDefault(tc => tc.Id == testCaseId);
            if (testCase is null || testCase.TestOutcome != "Failed")
            {
                continue;
            }

            await AttachFailedTestCaseReportAsync(
                    testRun,
                    testCaseResult,
                    testCase,
                    cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private async Task AttachFailedTestCaseReportAsync(
        TestRun testRun,
        TestCaseResult testCaseResult,
        WhateverTestCase testCase,
        CancellationToken cancellationToken)
    {
        string attachmentName = FailedTestCaseReportBuilder.GetAttachmentFileName(testCase);
        string tempDirectory = Path.Combine(Path.GetTempPath(), "whatever-dotnet", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDirectory);
        string filePath = Path.Combine(tempDirectory, attachmentName);

        try
        {
            string report = FailedTestCaseReportBuilder.Build(testCase);
            await File.WriteAllTextAsync(filePath, report, cancellationToken).ConfigureAwait(false);
            byte[] content = await File.ReadAllBytesAsync(filePath, cancellationToken).ConfigureAwait(false);

            await _testRunRepository
                .CreateTestResultAttachmentAsync(
                    testRun,
                    testCaseResult.Id,
                    attachmentName,
                    content,
                    cancellationToken)
                .ConfigureAwait(false);

            _logger?.LogInformation(
                "Attached failed test report '{AttachmentName}' to test result {TestResultId} for test case {TestCaseId}.",
                attachmentName,
                testCaseResult.Id,
                testCase.Id);
        }
        catch (Exception ex)
        {
            _logger?.LogError(
                ex,
                "Failed to attach report '{AttachmentName}' to test result {TestResultId} for test case {TestCaseId}.",
                attachmentName,
                testCaseResult.Id,
                testCase.Id);
        }
        finally
        {
            if (Directory.Exists(tempDirectory))
            {
                Directory.Delete(tempDirectory, recursive: true);
            }
        }
    }
    
    private async Task<TestPoint[]> EnsureTestPointsForConfigurationAsync(
        int testPlanId,
        int testSuiteId,
        IReadOnlyCollection<int> testCaseIds,
        TestConfiguration testConfiguration,
        CancellationToken cancellationToken)
    {
        if (testCaseIds.Count == 0)
        {
            return [];
        }

        TestPoint[] allTestPoints = (await _testPointsRepository
                .GetTestPointsAsync(testPlanId, testSuiteId, cancellationToken)
                .ConfigureAwait(false))
            .ToArray();

        HashSet<int> testCaseIdsInSuite = allTestPoints
            .Select(tp => tp.testCaseReference.Id)
            .ToHashSet();

        int[] missingFromSuite = testCaseIds
            .Where(id => !testCaseIdsInSuite.Contains(id))
            .ToArray();

        if (missingFromSuite.Length > 0)
        {
            await _testSuitesRepository
                .AddTestCasesToTestSuiteAsync(
                    testPlanId,
                    testSuiteId,
                    missingFromSuite,
                    testConfiguration.Id,
                    cancellationToken)
                .ConfigureAwait(false);

            allTestPoints = (await _testPointsRepository
                    .GetTestPointsAsync(testPlanId, testSuiteId, cancellationToken)
                    .ConfigureAwait(false))
                .ToArray();
        }

        int[] missingConfiguration = testCaseIds
            .Where(id => !allTestPoints.Any(
                tp => tp.testCaseReference.Id == id && tp.Configuration.Id == testConfiguration.Id))
            .ToArray();

        if (missingConfiguration.Length > 0)
        {
            var assignments = missingConfiguration
                .Select(id =>
                {
                    int[] configurationIds = allTestPoints
                        .Where(tp => tp.testCaseReference.Id == id)
                        .Select(tp => tp.Configuration.Id)
                        .Append(testConfiguration.Id)
                        .Distinct()
                        .ToArray();

                    return (TestCaseId: id, ConfigurationIds: (IReadOnlyCollection<int>)configurationIds);
                })
                .ToArray();

            await _testSuitesRepository
                .UpdateSuiteTestCaseConfigurationsAsync(
                    testPlanId,
                    testSuiteId,
                    assignments,
                    cancellationToken)
                .ConfigureAwait(false);

            allTestPoints = (await _testPointsRepository
                    .GetTestPointsAsync(testPlanId, testSuiteId, cancellationToken)
                    .ConfigureAwait(false))
                .ToArray();
        }

        return allTestPoints;
    }

    private TestCaseResult Generate(
        TestRun testRun,
        WhateverTestCase testCase,
        TestPlan testPlan,
        TestSuite testSuite,
        TestPoint testPoint,
        TestConfigurationReference configuration,
        int? testRevision)
    {
        string normalizedProjectName = Uri.EscapeDataString(_options.ProjectName!);
        string attachmentNote = testCase.TestOutcome == "Failed"
            ? $"\n###For test execution details please see the attached file: \"{FailedTestCaseReportBuilder.GetAttachmentFileName(testCase)}\"\n"
            : string.Empty;
        
        var testCaseResult = new TestCaseResult
        {
            //Area = new ShallowReference(name: _options.Area),
            AutomatedTestName = testCase.Title,
            AutomatedTestType = "Cucumber",
            Comment = @$"
##Feature: {testCase.FeatureName} 
##Scenario: {testCase.Title}
### Links:
 - [Test Suite]({_options.BaseUrl}/{normalizedProjectName}/_testPlans/execute?planId={testPlan.Id}&suiteId={testSuite.Id})
 - [Test Case Details]({_options.BaseUrl}/{normalizedProjectName}/_workitems/edit/{testCase.Id})

###Execution history:
- [Test Case]({_options.BaseUrl}/{normalizedProjectName}/_testPlans/_results?testCaseId={testCase.Id})
- [Test Point]({_options.BaseUrl}/{normalizedProjectName}/_testPlans/_results?testCaseId={testCase.Id}&contextPointId={testPoint.Id})
{attachmentNote}",
            Configuration = new ShallowReference(
                id: configuration.Id.ToString(),
                name: configuration.Name),
            DurationInMs = (double)(testCase.DurationInMs ?? 0),
            ErrorMessage = testCase.Error,
            Outcome = testCase.TestOutcome,
            Owner = testRun.Owner,
            State = "Completed",
            TestCase = new ShallowReference(id: testCase.Id),
            TestCaseTitle = testCase.Title ?? string.Empty,
            TestPoint = new ShallowReference(id: testPoint.Id.ToString()),
        };

        if (testRevision != null)
        {
            testCaseResult.TestCaseRevision = (int)testRevision;
        }

        return testCaseResult;
    }

    private static IReadOnlyList<AzureTestStep> ParseActualTestSteps(string actualStepsXml)
    {
        XDocument doc = XDocument.Parse(actualStepsXml);
        List<AzureTestStep> steps = doc
            .Descendants("step")
            .Select((step, index) =>
            {
                string text = step
                                  .Elements("parameterizedString")
                                  .FirstOrDefault()
                                  ?.Value
                              ?? string.Empty;
                return new AzureTestStep(
                    DisplayNumber: index + 1,
                    AzureStepId: int.TryParse(step.Attribute("id")?.Value, out int id) ? id : 0,
                    Type: step.Attribute("type")?.Value ?? string.Empty,
                    Text: text);
            })
            .ToList();
        return steps;
    }

    private sealed record AzureTestStep(
        int DisplayNumber,
        int AzureStepId,
        string Type,
        string Text);
}