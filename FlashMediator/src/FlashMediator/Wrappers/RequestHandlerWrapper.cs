namespace FlashMediator;
internal abstract class RequestHandlerWrapper
{
    public abstract ValueTask Handle(object request, IServiceProvider serviceProvider, CancellationToken cancellationToken);
}

internal abstract class RequestHandlerWrapper<TResponse>
{
    public abstract ValueTask<TResponse> Handle(object request, IServiceProvider serviceProvider, CancellationToken cancellationToken);
}
