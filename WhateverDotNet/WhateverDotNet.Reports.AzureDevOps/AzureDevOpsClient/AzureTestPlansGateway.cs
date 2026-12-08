using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.Services.TestManagement.TestPlanning.WebApi;
using Microsoft.VisualStudio.Services.WebApi;

using WhateverDotNet.Reporting.AzureDevOps.Exceptions;

using TestConfiguration = Microsoft.VisualStudio.Services.TestManagement.TestPlanning.WebApi.TestConfiguration;
using TestPlan = Microsoft.VisualStudio.Services.TestManagement.TestPlanning.WebApi.TestPlan;
using TestPoint = Microsoft.VisualStudio.Services.TestManagement.TestPlanning.WebApi.TestPoint;
using TestSuite = Microsoft.VisualStudio.Services.TestManagement.TestPlanning.WebApi.TestSuite;
using TestVariable = Microsoft.VisualStudio.Services.TestManagement.TestPlanning.WebApi.TestVariable;

namespace WhateverDotNet.Reporting.AzureDevOps.AzureDevOpsClient;

public class AzureTestPlansGateway(AzureDevOpsService azureDevOpsService, ILoggerFactory? loggerFactory)
    : BaseAzureDevOpsGateway<TestPlanHttpClient>(azureDevOpsService)
{
    private readonly ILogger<AzureTestPlansGateway>? _logger = loggerFactory?.CreateLogger<AzureTestPlansGateway>();

    public async Task AddTestCasesToTestSuiteAsync(
        string projectName,
        int testPlanId,
        int testSuiteId,
        IEnumerable<int> testCaseIds,
        int? configurationId = null,
        CancellationToken cancellationToken = default)
    {
        int[] ids = testCaseIds as int[] ?? testCaseIds.ToArray();
        if (ids.Length == 0)
        {
            return;
        }

        await Client
            .AddTestCasesToSuiteAsync(
                ids
                    .Select(tci => CreateSuiteTestCaseParameters(tci, configurationId is null ? null : [configurationId.Value]))
                    .ToList(),
                projectName,
                testPlanId,
                testSuiteId,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task UpdateSuiteTestCaseConfigurationsAsync(
        string projectName,
        int testPlanId,
        int testSuiteId,
        IEnumerable<(int TestCaseId, IReadOnlyCollection<int> ConfigurationIds)> assignments,
        CancellationToken cancellationToken = default)
    {
        (int TestCaseId, IReadOnlyCollection<int> ConfigurationIds)[] payload =
            assignments as (int, IReadOnlyCollection<int>)[] ?? assignments.ToArray();
        if (payload.Length == 0)
        {
            return;
        }

        await Client
            .UpdateSuiteTestCasesAsync(
                payload
                    .Select(a => CreateSuiteTestCaseParameters(a.TestCaseId, a.ConfigurationIds))
                    .ToList(),
                projectName,
                testPlanId,
                testSuiteId,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    private static SuiteTestCaseCreateUpdateParameters CreateSuiteTestCaseParameters(
        int testCaseId,
        IEnumerable<int>? configurationIds)
    {
        var parameters = new SuiteTestCaseCreateUpdateParameters
        {
            workItem = new WorkItem { Id = testCaseId },
        };

        if (configurationIds is null)
        {
            return parameters;
        }

        int[] ids = configurationIds as int[] ?? configurationIds.ToArray();
        if (ids.Length == 0)
        {
            return parameters;
        }

        parameters.PointAssignments = ids
            .Distinct()
            .Select(id => new Configuration { ConfigurationId = id })
            .ToList();

        return parameters;
    }
    
    public async Task<TestConfiguration> CreateTestConfigurationAsync(
        string projectName,
        string configurationName,
        string? description = null,
        bool isDefault = false,
        IReadOnlyDictionary<string, string>? values = null,
        CancellationToken cancellationToken = default)
    {
        return await Client
            .CreateTestConfigurationAsync(
                new TestConfigurationCreateUpdateParameters
                {
                    Name = configurationName,
                    Description = description,
                    IsDefault = isDefault,
                    State = Microsoft.TeamFoundation.TestManagement.WebApi.TestConfigurationState.Active,
                    Values = values
                        ?.Select(v =>
                            new Microsoft.TeamFoundation.TestManagement.WebApi.NameValuePair(v.Key, v.Value))
                        .ToList(),
                },
                projectName,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }
    
    public async Task<TestVariable> CreateTestVariableAsync(
        string projectName,
        string variableName,
        string? description = null,
        IEnumerable<string>? values = null,
        CancellationToken cancellationToken = default)
    {
        return await Client
            .CreateTestVariableAsync(
                new TestVariableCreateUpdateParameters
                {
                    Name = variableName,
                    Description = description,
                    Values = values?.ToList(),
                },
                projectName,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IEnumerable<TestConfiguration>> GetTestConfigurationsAsync(
        string projectName,
        CancellationToken cancellationToken = default)
    {
        string? continuationToken = null;
        var result = new List<TestConfiguration>();

        do
        {
            PagedList<TestConfiguration> response = await Client
                .GetTestConfigurationsAsync(
                    project: projectName,
                    continuationToken: continuationToken,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            result.AddRange(response);
            continuationToken = response.ContinuationToken;
        }
        while (!string.IsNullOrEmpty(continuationToken));

        return result;
    }

    public async Task<IEnumerable<TestVariable>> GetTestVariablesAsync(
        string projectName,
        CancellationToken cancellationToken = default)
    {
        string? continuationToken = null;
        var result = new List<TestVariable>();

        do
        {
            PagedList<TestVariable> response = await Client
                .GetTestVariablesAsync(
                    project: projectName,
                    continuationToken: continuationToken,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            result.AddRange(response);
            continuationToken = response.ContinuationToken;
        }
        while (!string.IsNullOrEmpty(continuationToken));

        return result;
    }
    
    public async Task<IEnumerable<TestCase>> GetTestCasesByTestSuiteAsync(
        string projectName,
        int testPlanId,
        int testSuiteId,
        CancellationToken cancellationToken = default)
    {
        string? continuationToken = null;
        var result = new List<TestCase>();

        do
        {
            PagedList<TestCase> response = await Client
                .GetTestCaseListAsync(
                    project: projectName,
                    planId: testPlanId,
                    suiteId: testSuiteId,
                    returnIdentityRef: true,
                    continuationToken: continuationToken,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            result.AddRange(response);
            continuationToken = response.ContinuationToken;
        }
        while (!string.IsNullOrEmpty(continuationToken));

        return result;
    }

    public async Task<TestPlan> GetTestPlanByNameAsync(
        string projectName,
        string testPlanName,
        CancellationToken cancellationToken = default)
    {
        PagedList<TestPlan>? testPlans = await Client
            .GetTestPlansAsync(
                project: projectName,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        TestPlan? result = testPlans.FirstOrDefault(tp => tp.Name.Equals(testPlanName, StringComparison.OrdinalIgnoreCase));

        if (result == null)
        {
            var ex = new TestPlanNotFoundException(projectName, testPlanName);
            _logger?.LogError(ex, ex.Message);
            throw ex;
        }
        
        return result;
    }
    
    public async Task<IEnumerable<TestPlan>> GetTestPlansAsync(
        string projectName,
        CancellationToken cancellationToken = default)
    {
        string? continuationToken = null;
        var result = new List<TestPlan>();

        do
        {
            PagedList<TestPlan> response = await Client
                .GetTestPlansAsync(
                    project: projectName,
                    continuationToken: continuationToken,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            result.AddRange(response);
            continuationToken = response.ContinuationToken;
        }
        while (!string.IsNullOrEmpty(continuationToken));

        return result;
    }
    
    public async Task<IEnumerable<TestPoint>> GetTestPointsAsync(
        string projectName,
        int testPlanId,
        int testSuiteId,
        CancellationToken cancellationToken = default)
    {
        string? continuationToken = null;
        var result = new List<TestPoint>();

        do
        {
            PagedList<TestPoint> response = await Client
                .GetPointsListAsync(
                    project: projectName,
                    planId: testPlanId,
                    suiteId: testSuiteId,
                    includePointDetails: true,
                    isRecursive: true,
                    continuationToken: continuationToken,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            result.AddRange(response);
            continuationToken = response.ContinuationToken;
        }
        while (!string.IsNullOrEmpty(continuationToken));

        return result;
    }

    public async Task<TestSuite> GetTestSuiteByNameAsync(
        string projectName,
        int testPlanId,
        string testSuiteName,
        CancellationToken cancellationToken = default)
    {
        var result = (await GetTestSuitesAsync(projectName, testPlanId, cancellationToken)
            .ConfigureAwait(false))
            .FirstOrDefault(ts => ts.Name.Equals(testSuiteName, StringComparison.OrdinalIgnoreCase));

        if (result == null)
        {
            var ex = new TestSuiteNotFoundException(projectName, testPlanId, testSuiteName);
            _logger?.LogError(ex, ex.Message);
            throw ex;
        }
        
        return result;
    }

    public async Task<IEnumerable<TestSuite>> GetTestSuitesAsync(
        string projectName,
        int testPlanId,
        CancellationToken cancellationToken = default)
    {
        string? continuationToken = null;
        var result = new List<TestSuite>();

        do
        {
            PagedList<TestSuite> response = await Client
                .GetTestSuitesForPlanAsync(
                    project: projectName,
                    planId: testPlanId,
                    continuationToken: continuationToken,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            result.AddRange(response);
            continuationToken = response.ContinuationToken;
        }
        while (!string.IsNullOrEmpty(continuationToken));

        return result;
    }

    public async Task<TestVariable> UpdateTestVariableAsync(
        string projectName,
        int testVariableId,
        string variableName,
        string? description = null,
        IEnumerable<string>? values = null,
        CancellationToken cancellationToken = default)
    {
        return await Client
            .UpdateTestVariableAsync(
                new TestVariableCreateUpdateParameters
                {
                    Name = variableName,
                    Description = description,
                    Values = values?.ToList(),
                },
                projectName,
                testVariableId,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }
}