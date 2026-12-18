namespace FlashMediator;

    public interface IPipelineBehavior<in TRequest, TResponse>
    {
        ValueTask<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken);
    }
    public delegate ValueTask<TResponse> RequestHandlerDelegate<TResponse>();

