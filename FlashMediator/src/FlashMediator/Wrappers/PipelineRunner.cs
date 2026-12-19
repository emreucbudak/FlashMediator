using Microsoft.Extensions.DependencyInjection;
namespace FlashMediator;
internal static class PipelineRunner
{
    public static ValueTask<TResponse> Run<TRequest, TResponse>(
        TRequest request,
        RequestHandlerDelegate<TResponse> handler,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
    {
        return serviceProvider
            .GetServices<IPipelineBehavior<TRequest, TResponse>>()
            .Reverse()
            .Aggregate(handler,
                (next, pipeline) => () => pipeline.Handle(request, next, cancellationToken))();
    }
}
