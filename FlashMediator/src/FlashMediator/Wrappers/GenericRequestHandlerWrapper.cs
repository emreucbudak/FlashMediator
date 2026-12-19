using Microsoft.Extensions.DependencyInjection;
namespace FlashMediator;
internal sealed class GenericRequestHandlerWrapper<TRequest, TResponse> : RequestHandlerWrapper<TResponse>
    where TRequest : IRequest<TResponse>
{
    public override ValueTask<TResponse> Handle(object request, IServiceProvider serviceProvider, CancellationToken cancellationToken)
    {
        var typedRequest = (TRequest)request;

        return PipelineRunner.Run<TRequest, TResponse>(
            typedRequest,
            () => new ValueTask<TResponse>(serviceProvider.GetRequiredService<IRequestHandler<TRequest, TResponse>>()
                .Handle(typedRequest, cancellationToken)),
            serviceProvider,
            cancellationToken);
    }
}
