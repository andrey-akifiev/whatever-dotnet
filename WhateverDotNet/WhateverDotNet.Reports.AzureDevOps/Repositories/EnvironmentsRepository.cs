using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.Services.ReleaseManagement.WebApi;

using WhateverDotNet.Reporting.AzureDevOps.AzureDevOpsClient;

namespace WhateverDotNet.Reporting.AzureDevOps.Repositories;

public class EnvironmentsRepository(
    AzureReleasesGateway azureReleasesGateway,
    AzureDevOpsOptions azureDevOpsOptions,
    ReleasesRepository releasesRepository,
    IMemoryCache cache,
    ILoggerFactory? loggerFactory = null)
    : BaseAzureDevOpsRepository<ReleaseEnvironment>(cache, loggerFactory)
{
    private const string CacheKeyPrefix = "Environment_";
    
    private readonly ReleasesRepository _releasesRepository = releasesRepository
        ?? throw new ArgumentNullException(nameof(releasesRepository));
    
    public async Task<ReleaseEnvironment?> GetEnvironmentAsync(
        string releaseName,
        string environmentName,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(environmentName);
        
        string cacheKey = GetCacheKey(environmentName);
        
        if (Cache.TryGetValue(cacheKey, out ReleaseEnvironment? cachedItem))
        {
            return cachedItem;
        }
        
        await LockObject
            .WaitAsync(cancellationToken)
            .ConfigureAwait(false);

        int releaseId = (await _releasesRepository
            .GetReleaseAsync(releaseName, cancellationToken)
            .ConfigureAwait(false))
            !.Id;
        
        try
        {
            await UpdateCacheAsync(releaseId, cancellationToken).ConfigureAwait(false);
            return Cache.Get<ReleaseEnvironment?>(cacheKey);
        }
        finally
        {
            LockObject.Release();
        }
    }
    
    protected override string GetCacheKey(string itemName)
        => $"{CacheKeyPrefix}{itemName}";

    protected override string GetCacheKey(ReleaseEnvironment item)
        => GetCacheKey(item.Name);

    protected override Task<IEnumerable<ReleaseEnvironment>> LoadItemsAsync(CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
    
    protected virtual Task<IEnumerable<ReleaseEnvironment>?> LoadItemsAsync(
        int releaseId,
        CancellationToken cancellationToken = default)
        => azureReleasesGateway
            .GetAllEnvironmentsAsync(
                azureDevOpsOptions.ProjectName!,
                releaseId,
                cancellationToken);

    protected virtual async Task UpdateCacheAsync(int releaseId, CancellationToken cancellationToken = default)
    {
        Logger?.LogTrace($"{this.GetType().Name}.{nameof(UpdateCacheAsync)} called.");
        IEnumerable<ReleaseEnvironment> items = await LoadItemsAsync( releaseId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"No environments found for {this.GetType().Name}");
        UpdateCache(items);
    }
}