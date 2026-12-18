namespace FlashMediator;

    public interface IMediator
    {
        ValueTask Send(IRequest request, CancellationToken cancellationToken = default);

 
        ValueTask<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default);
    }

