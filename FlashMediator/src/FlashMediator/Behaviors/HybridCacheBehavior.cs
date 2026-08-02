using Microsoft.Extensions.Caching.Hybrid;

namespace FlashMediator;

public sealed class HybridCacheBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
{
    private readonly HybridCache _hybridCache;

    public HybridCacheBehavior(HybridCache hybridCache)
    {
        _hybridCache = hybridCache;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (request is not ICacheableQuery cacheableQuery)
        {
            return await next().ConfigureAwait(false);
        }

        var options = new HybridCacheEntryOptions
        {
            Expiration = cacheableQuery.Expiration,
            LocalCacheExpiration = cacheableQuery.LocalCacheExpiration
        };

        return await _hybridCache.GetOrCreateAsync(
            cacheableQuery.CacheKey,
            _ => new ValueTask<TResponse>(next()),
            options,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }
}
