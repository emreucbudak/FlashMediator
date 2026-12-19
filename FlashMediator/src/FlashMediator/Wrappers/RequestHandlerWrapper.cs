namespace FlashMediator;
internal abstract class RequestHandlerWrapper : RequestHandlerBase
{
    public abstract ValueTask Handle(object request, IServiceProvider serviceProvider, CancellationToken cancellationToken);
}

internal abstract class RequestHandlerWrapper<TResponse> : RequestHandlerBase
{
    public abstract ValueTask<TResponse> Handle(object request, IServiceProvider serviceProvider, CancellationToken cancellationToken);
}
