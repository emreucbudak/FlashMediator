using Microsoft.Extensions.DependencyInjection;
namespace FlashMediator;
internal sealed class VoidRequestHandlerWrapper<TRequest> : RequestHandlerWrapper
    where TRequest : IRequest
{
    public override async ValueTask Handle(object request, IServiceProvider serviceProvider, CancellationToken cancellationToken)
    {
        var typedRequest = (TRequest)request;

        await PipelineRunner.Run<TRequest, Unit>(
            typedRequest,
            async () =>
            {
                await serviceProvider.GetRequiredService<IRequestHandler<TRequest>>()
                    .Handle(typedRequest, cancellationToken);
                return Unit.Value;
            },
            serviceProvider,
            cancellationToken);
    }
}
