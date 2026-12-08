using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.Services.ReleaseManagement.WebApi;

using WhateverDotNet.Reporting.AzureDevOps.AzureDevOpsClient;

namespace WhateverDotNet.Reporting.AzureDevOps.Repositories;

public class ReleasesRepository(
    AzureReleasesGateway azureReleasesGateway,
    AzureDevOpsOptions azureDevOpsOptions,
    IMemoryCache cache,
    ILoggerFactory? loggerFactory = null)
    : BaseAzureDevOpsRepository<Release>(cache, loggerFactory)
{
    private const string CacheKeyPrefix = "Release_";

    public async Task<Release?> GetReleaseAsync(string releaseName, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(releaseName);
        
        string cacheKey = GetCacheKey(releaseName);
        return await GetItemAsync(cacheKey, cancellationToken).ConfigureAwait(false);
    }

    protected override string GetCacheKey(string itemName)
        => $"{CacheKeyPrefix}{itemName}";

    protected override string GetCacheKey(Release item)
        => GetCacheKey(item.Name);

    protected override Task<IEnumerable<Release>> LoadItemsAsync(CancellationToken cancellationToken = default)
        => azureReleasesGateway.GetAllReleasesAsync(azureDevOpsOptions.ProjectName!, cancellationToken);
}