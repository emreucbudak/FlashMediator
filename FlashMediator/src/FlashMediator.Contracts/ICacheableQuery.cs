namespace FlashMediator;

public interface ICacheableQuery
{
    string CacheKey { get; }
    TimeSpan? Expiration { get; }
    TimeSpan? LocalCacheExpiration { get; }
    IReadOnlyCollection<string> CacheTags { get; }
}
