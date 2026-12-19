using Microsoft.Extensions.DependencyInjection;
namespace FlashMediator;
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
