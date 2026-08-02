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
            var response = await next();

            if (request is ICacheInvalidator cacheInvalidator)
            {
                await _hybridCache.RemoveByTagAsync(
                    cacheInvalidator.CacheTags,
                    cancellationToken);
            }

            return response;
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
            tags: cacheableQuery.CacheTags,
            cancellationToken: cancellationToken);
    }
}
