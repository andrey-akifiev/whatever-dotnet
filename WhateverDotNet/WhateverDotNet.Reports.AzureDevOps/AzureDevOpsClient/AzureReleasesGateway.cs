using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.Services.ReleaseManagement.WebApi;
using Microsoft.VisualStudio.Services.ReleaseManagement.WebApi.Clients;

namespace WhateverDotNet.Reporting.AzureDevOps.AzureDevOpsClient;

public class AzureReleasesGateway(AzureDevOpsService azureDevOpsService, ILoggerFactory? loggerFactory)
    : BaseAzureDevOpsGateway<ReleaseHttpClient>(azureDevOpsService)
{
    private readonly ILogger? _logger = loggerFactory?.CreateLogger<AzureReleasesGateway>();

    public async Task<IEnumerable<Release>> GetAllReleasesAsync(
        string projectName,
        CancellationToken cancellationToken = default)
    {
        _logger?.LogTrace("Getting all releases for project '{ProjectName}'", projectName);
        return await Client
            .GetReleasesAsync(project: projectName, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IEnumerable<ReleaseEnvironment>?> GetAllEnvironmentsAsync(
        string projectName,
        int releaseId,
        CancellationToken cancellationToken = default)
    {
        _logger?.LogTrace(
            "Getting all environments for release with ID '{ReleaseId}' in project '{ProjectName}'",
            releaseId,
            projectName);
        return (await Client
            .GetReleaseAsync(
                project: projectName,
                releaseId: releaseId,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false))
            ?.Environments;
    }
}