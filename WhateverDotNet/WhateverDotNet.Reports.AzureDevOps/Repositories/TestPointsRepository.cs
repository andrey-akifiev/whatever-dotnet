using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.Services.TestManagement.TestPlanning.WebApi;
using WhateverDotNet.Reporting.AzureDevOps.AzureDevOpsClient;

namespace WhateverDotNet.Reporting.AzureDevOps.Repositories;

public class TestPointsRepository(
    AzureTestPlansGateway azureTestPlansGateway,
    AzureDevOpsOptions azureDevOpsOptions,
    ILoggerFactory? loggerFactory = null)
{
    private readonly AzureTestPlansGateway _azureTestPlansGateway = azureTestPlansGateway
        ?? throw new ArgumentNullException(nameof(azureTestPlansGateway));
    private readonly AzureDevOpsOptions _azureDevOpsOptions = azureDevOpsOptions
        ?? throw new ArgumentNullException(nameof(azureDevOpsOptions));

    public Task<IEnumerable<TestPoint>> GetTestPointsAsync(
        int testPlanId,
        int testSuiteId,
        CancellationToken cancellationToken = default)
        => _azureTestPlansGateway!
            .GetTestPointsAsync(
                _azureDevOpsOptions.ProjectName!,
                testPlanId,
                testSuiteId,
                cancellationToken: cancellationToken);
}