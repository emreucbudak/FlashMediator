namespace FlashMediator;

public interface ICacheInvalidator
{
    IReadOnlyCollection<string> CacheTags { get; }
}
