using Microsoft.Extensions.Caching.Hybrid;

namespace FlashMediator;

public sealed class HybridCacheBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
{
    private readonly HybridCache _hybridCache;

    public HybridCacheBehavior(HybridCache hybridCache)
    {
        _hybridCache = hybridCache;
    }

    public ValueTask<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (request is ICacheableQuery cacheableQuery)
        {
            var options = new HybridCacheEntryOptions
            {
                Expiration = cacheableQuery.Expiration,
                LocalCacheExpiration = cacheableQuery.LocalCacheExpiration
            };

            return _hybridCache.GetOrCreateAsync(
                cacheableQuery.CacheKey,
                next,
                static (handler, _) => handler(),
                options,
                cacheableQuery.CacheTags,
                cancellationToken);
        }

        if (request is ICacheInvalidator cacheInvalidator)
        {
            return HandleAndInvalidate(cacheInvalidator, next, cancellationToken);
        }

        return next();
    }

    private async ValueTask<TResponse> HandleAndInvalidate(
        ICacheInvalidator cacheInvalidator,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var response = await next();

        await _hybridCache.RemoveByTagAsync(
            cacheInvalidator.CacheTags,
            cancellationToken);

        return response;
    }
}
