using Microsoft.Extensions.DependencyInjection;
namespace FlashMediator;
internal sealed class VoidRequestHandlerWrapper<TRequest> : RequestHandlerWrapper
    where TRequest : IRequest
{
    public override async ValueTask Handle(object request, IServiceProvider serviceProvider, CancellationToken cancellationToken)
    {
        var typedRequest = (TRequest)request;

        async ValueTask<Unit> Handler()
        {
            await serviceProvider.GetRequiredService<IRequestHandler<TRequest>>()
                .Handle(typedRequest, cancellationToken);
            return Unit.Value;
        }

        await serviceProvider
            .GetServices<IPipelineBehavior<TRequest, Unit>>()
            .Reverse()
            .Aggregate((RequestHandlerDelegate<Unit>)Handler,
                (next, pipeline) => () => pipeline.Handle(typedRequest, next, cancellationToken))();
    }
}
