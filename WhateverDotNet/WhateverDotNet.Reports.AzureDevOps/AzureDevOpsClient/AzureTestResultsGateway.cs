using Microsoft.Extensions.Logging;
using Microsoft.TeamFoundation.TestManagement.WebApi;
using Microsoft.VisualStudio.Services.TestResults.WebApi;

namespace WhateverDotNet.Reporting.AzureDevOps.AzureDevOpsClient;

public class AzureTestResultsGateway(AzureDevOpsService azureDevOpsService, ILoggerFactory? loggerFactory)
    : BaseAzureDevOpsGateway<TestResultsHttpClient>(azureDevOpsService)
{
    private readonly ILogger<AzureTestPlansGateway>? _logger = loggerFactory?.CreateLogger<AzureTestPlansGateway>();
    
    public async Task<IEnumerable<TestCaseResult>> AddTestResultsAsync(
        string projectName,
        int testRunId,
        IEnumerable<TestCaseResult> testResults,
        CancellationToken cancellationToken = default)
    {
        TestCaseResult[] testCaseResults = testResults as TestCaseResult[] ?? testResults.ToArray();
        if (testCaseResults.Length == 0)
        {
            return Array.Empty<TestCaseResult>();
        }

        List<TestCaseResult> results = new(testCaseResults.Length);

        const int batchSize = 200;
        int currentTestResultIndex = 0;
        do
        {
            int currentBatchSize = Math.Min(batchSize, testCaseResults.Length - currentTestResultIndex);
            List<TestCaseResult>? response = await Client
                .AddTestResultsToTestRunAsync(
                    testCaseResults[currentTestResultIndex..(currentTestResultIndex + currentBatchSize)],
                    projectName,
                    testRunId,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            currentTestResultIndex += currentBatchSize;
            results.AddRange(response);
        } while (currentTestResultIndex < testCaseResults.Length);

        return results;
    }

    public async Task<TestAttachmentReference> CreateTestResultAttachmentAsync(
        string projectName,
        int testRunId,
        int testCaseResultId,
        string attachmentName,
        Byte[] content,
        CancellationToken cancellationToken = default)
    {
        return await Client
            .CreateTestResultAttachmentAsync(
                new TestAttachmentRequestModel
                {
                    AttachmentType = "GeneralAttachment",
                    FileName = attachmentName,
                    Comment = "Attachment added by WhateverDotNet AzureDevOps Sync Tool",
                    Stream = await Task.Run(() => Convert.ToBase64String(content), cancellationToken),
                },
                projectName,
                testRunId,
                testCaseResultId,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public Task<TestRun> CreateTestRunAsync(
        string projectName,
        string testRunName,
        int testPlanId,
        int? releaseId,
        int? releaseEnvironmentId,
        CancellationToken cancellationToken = default)
        => CreateTestRunAsync(
            projectName,
            testRunName,
            testPlanId,
            releaseId?.ToString(),
            releaseEnvironmentId?.ToString(),
            cancellationToken);
    
    public async Task<TestRun> CreateTestRunAsync(
        string projectName,
        string testRunName,
        int testPlanId,
        string? releaseId = null,
        string? environmentId = null,
        CancellationToken cancellationToken = default)
    {
        return await Client
            .CreateTestRunAsync(
                new RunCreateModel(
                    name: testRunName,
                    isAutomated: true,
                    plan: new ShallowReference(id: testPlanId.ToString()),
                    releaseUri: 
                        string.IsNullOrWhiteSpace(releaseId)
                            ? null
                            : $"vstfs:///Release/Release/{releaseId}",
                    releaseEnvironmentUri:
                        string.IsNullOrWhiteSpace(environmentId)
                            ? null
                            : $"vstfs:///ReleaseManagement/Environment/{environmentId}"),
                projectName,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IEnumerable<TestCaseResult>> GetTestResultsAsync(
        string projectName,
        int testRunId,
        CancellationToken cancellationToken = default)
    {
        return await Client
            .GetTestResultsAsync(
                projectName,
                testRunId,
                detailsToInclude: ResultDetails.Iterations
                                  | ResultDetails.WorkItems
                                  | ResultDetails.SubResults
                                  | ResultDetails.Point,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IEnumerable<TestCaseResult>> UpdateTestResultAsync(
        string projectName,
        int testRunId,
        IEnumerable<TestCaseResult> testResults,
        CancellationToken cancellationToken = default)
    {
        return await Client
            .UpdateTestResultsAsync(
                testResults.ToArray(),
                projectName,
                testRunId,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }
}