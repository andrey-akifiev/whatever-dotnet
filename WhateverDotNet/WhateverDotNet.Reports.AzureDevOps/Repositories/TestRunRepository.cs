using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.TeamFoundation.TestManagement.WebApi;

using WhateverDotNet.Reporting.AzureDevOps.AzureDevOpsClient;

namespace WhateverDotNet.Reporting.AzureDevOps.Repositories;

public class TestRunRepository(
    AzureTestResultsGateway azureTestResultsGateway,
    AzureDevOpsOptions azureDevOpsOptions,
    IMemoryCache cache,
    ILoggerFactory? loggerFactory = null)
    : BaseAzureDevOpsRepository<TestRun>(cache, loggerFactory)
{
    private const string CacheKeyPrefix = "TestResult_";
    
    private readonly AzureTestResultsGateway _azureTestResultsGateway = azureTestResultsGateway 
        ?? throw new ArgumentNullException(nameof(azureTestResultsGateway));
    private readonly AzureDevOpsOptions _azureDevOpsOptions = azureDevOpsOptions
        ?? throw new ArgumentNullException(nameof(azureDevOpsOptions));
    
    private readonly ILogger<WorkItemsRepository>? _logger = loggerFactory?.CreateLogger<WorkItemsRepository>();

    public async Task<IEnumerable<TestCaseResult>> AddTestResultsToTestRunAsync(
        TestRun testRun,
        IEnumerable<TestCaseResult> testResults,
        CancellationToken cancellationToken = default)
    {
        return await _azureTestResultsGateway
            .AddTestResultsAsync(
                _azureDevOpsOptions.ProjectName!,
                testRun.Id,
                testResults,
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<TestRun> CreateTestRunAsync(
        int testPlanId,
        string testRunName,
        int? releaseId,
        int? environmentId,
        CancellationToken cancellationToken = default)
    {
        await LockObject
            .WaitAsync(cancellationToken)
            .ConfigureAwait(false);

        try
        {
            TestRun testRun = await _azureTestResultsGateway
                .CreateTestRunAsync(
                    _azureDevOpsOptions.ProjectName!,
                    testRunName,
                    testPlanId,
                    releaseId,
                    environmentId,
                    cancellationToken)
                .ConfigureAwait(false);;
            
            _logger?.LogDebug(
                "Created test run '{TestRunId}' for test plan '{TestPlanId}' with name '{TestRunName}'.",
                testRun.Id,
                testPlanId,
                testRunName);

            return testRun;
        }
        finally
        {
            LockObject.Release();
        }
    }

    public async Task<IEnumerable<TestCaseResult>> GetTestResultsAsync(
        TestRun testRun,
        CancellationToken cancellationToken = default)
    {
        return await _azureTestResultsGateway
            .GetTestResultsAsync(
                _azureDevOpsOptions.ProjectName!,
                testRun.Id,
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task UpdateTestResultsAsync(
        TestRun testRun,
        IEnumerable<TestCaseResult> testResults,
        CancellationToken cancellationToken = default)
    {
        await _azureTestResultsGateway
            .UpdateTestResultAsync(
                _azureDevOpsOptions.ProjectName!,
                testRun.Id,
                testResults,
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task CreateTestResultAttachmentAsync(
        TestRun testRun,
        int testResultId,
        string attachmentName,
        byte[] content,
        CancellationToken cancellationToken = default)
    {
        await _azureTestResultsGateway
            .CreateTestResultAttachmentAsync(
                _azureDevOpsOptions.ProjectName!,
                testRun.Id,
                testResultId,
                attachmentName,
                content,
                cancellationToken)
            .ConfigureAwait(false);
    }

    protected override string GetCacheKey(string itemName)
        => $"{CacheKeyPrefix}{itemName}";

    protected override string GetCacheKey(TestRun item)
        => GetCacheKey(item.Name);

    protected override Task<IEnumerable<TestRun>> LoadItemsAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(Enumerable.Empty<TestRun>());
}