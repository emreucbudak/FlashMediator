using Microsoft.Extensions.DependencyInjection;

namespace FlashMediator;

internal abstract class RequestHandlerBase
{
}

internal abstract class RequestHandlerWrapper : RequestHandlerBase
{
    public abstract ValueTask Handle(object request, IServiceProvider serviceProvider, CancellationToken cancellationToken);
}

internal abstract class RequestHandlerWrapper<TResponse> : RequestHandlerBase
{
    public abstract ValueTask<TResponse> Handle(object request, IServiceProvider serviceProvider, CancellationToken cancellationToken);
}

internal class VoidRequestHandlerWrapperImpl<TRequest> : RequestHandlerWrapper
    where TRequest : IRequest
{
    public override ValueTask Handle(object request, IServiceProvider serviceProvider, CancellationToken cancellationToken)
    {
        async ValueTask<Unit> Handler()
        {
            await serviceProvider.GetRequiredService<IRequestHandler<TRequest>>()
                .Handle((TRequest)request, cancellationToken);
            return Unit.Value;
        }

        var result = serviceProvider
            .GetServices<IPipelineBehavior<TRequest, Unit>>()
            .Reverse()
            .Aggregate((RequestHandlerDelegate<Unit>)Handler,
                (next, pipeline) => () => pipeline.Handle((TRequest)request, next, cancellationToken))();

        if (result.IsCompletedSuccessfully)
        {
            _ = result.Result;
            return ValueTask.CompletedTask;
        }

        return AwaitResult(result);
    }

    private static async ValueTask AwaitResult(ValueTask<Unit> result)
    {
        await result;
    }
}

internal class GenericRequestHandlerWrapperImpl<TRequest, TResponse> : RequestHandlerWrapper<TResponse>
    where TRequest : IRequest<TResponse>
{
    public override ValueTask<TResponse> Handle(object request, IServiceProvider serviceProvider, CancellationToken cancellationToken)
    {
        ValueTask<TResponse> Handler()
        {
            return new ValueTask<TResponse>(serviceProvider.GetRequiredService<IRequestHandler<TRequest, TResponse>>()
                .Handle((TRequest)request, cancellationToken));
        }

        return serviceProvider
            .GetServices<IPipelineBehavior<TRequest, TResponse>>()
            .Reverse()
            .Aggregate((RequestHandlerDelegate<TResponse>)Handler,
                (next, pipeline) => () => pipeline.Handle((TRequest)request, next, cancellationToken))();
    }
}
