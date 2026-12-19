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
        var services = serviceProvider.GetServices<IPipelineBehavior<TRequest, TResponse>>();
        var behaviors = services as IPipelineBehavior<TRequest, TResponse>[] ?? services.ToArray();

        if (behaviors.Length == 0)
        {
            return handler();
        }

        if (behaviors.Length == 1)
        {
            return behaviors[0].Handle(request, handler, cancellationToken);
        }

        return BuildChain(behaviors, request, handler, cancellationToken)();
    }

    private static RequestHandlerDelegate<TResponse> BuildChain<TRequest, TResponse>(
        IPipelineBehavior<TRequest, TResponse>[] behaviors,
        TRequest request,
        RequestHandlerDelegate<TResponse> handler,
        CancellationToken cancellationToken)
    {
        var next = handler;

        for (var i = behaviors.Length - 1; i >= 0; i--)
        {
            var behavior = behaviors[i];
            var current = next;
            next = () => behavior.Handle(request, current, cancellationToken);
        }

        return next;
    }
}
