# FlashMediator

[![NuGet Version](https://img.shields.io/nuget/v/FlashMediator?style=for-the-badge)](https://www.nuget.org/packages/FlashMediator)
[![NuGet Downloads](https://img.shields.io/nuget/dt/FlashMediator?style=for-the-badge)](https://www.nuget.org/packages/FlashMediator)
[![License](https://img.shields.io/badge/license-MIT-green?style=for-the-badge)](https://opensource.org/licenses/MIT)

FlashMediator is a lightweight mediator library for CQRS-style .NET applications. It works with the built-in .NET dependency injection container.

It provides:
- request/response dispatching
- commands without responses
- pipeline behaviors
- automatic handler discovery
- optional two-level caching through Microsoft HybridCache

The whole pipeline runs on `ValueTask`. Since 2.0.3, the pipeline is built with fewer allocations: with a single behavior, each request allocates less than half as much memory as in 2.0.1.

## Features

- Request/response messaging
- Commands without response values
- Automatic request handler registration
- Open generic pipeline behaviors
- `ValueTask` based pipeline
- Low-allocation pipeline execution
- Cancellation token propagation
- Reflection-cached request dispatching
- Optional HybridCache integration
- In-memory L1 caching by default
- Optional Redis or another `IDistributedCache` provider as L2
- Tag-based cache invalidation
- Redis is not required
- Native .NET dependency injection support

## What's New in 2.0.3

- The pipeline chain is built without `Reverse()` and `Aggregate()`, so no copied list and no extra delegates are allocated per request.
- With a single pipeline behavior, the behavior calls the handler directly. No wrapper link is created.
- With no behaviors, the handler is called directly.
- With several behaviors, a simple loop builds the chain. Behaviors that call `next()` more than once, such as retry behaviors, keep working.
- Commands without a response share the same pipeline path as requests with a response.
- The public API is unchanged. Upgrading from 2.0.1 needs no code changes.

### Benchmark (2.0.1 vs 2.0.3)

| Scenario | 2.0.1 | 2.0.3 |
|---|---|---|
| One behavior, L1 cache hit | 333 ns, 544 B | 174 ns, 296 B |
| One behavior, query | 282 ns, 432 B | 93 ns, 184 B |
| One behavior, void command | 325 ns, 488 B | 119 ns, 184 B |
| No behaviors, query | 154 ns, 192 B | 80 ns, 128 B |
| Three behaviors, query | 374 ns, 720 B | 169 ns, 592 B |

Measured with BenchmarkDotNet on .NET 10 on one machine. Your numbers will differ.

## What Changed in 2.0.1

- `IMediator.Send` returns `ValueTask` / `ValueTask<TResponse>`.
- `IPipelineBehavior.Handle` and `RequestHandlerDelegate` return `ValueTask<TResponse>`.
- `HybridCacheBehavior` returns cache results directly. An L1 cache hit completes synchronously through the whole pipeline.
- Request handlers (`IRequestHandler`) are unchanged and still return `Task`.

## Requirements

- .NET 10.0 or later
- Microsoft.Extensions.DependencyInjection

## Installation

```bash
dotnet add package FlashMediator --version 2.0.3
```

```powershell
Install-Package FlashMediator -Version 2.0.3
```

Do not use 2.0.0. It was published without the `ValueTask` changes and still exposes the 1.x `Task` signatures.

## Registration

Register FlashMediator and pass the assemblies that contain your request handlers:

```csharp
using FlashMediator;

builder.Services.AddFlashMediator(typeof(Program).Assembly);
```

You can register several assemblies at once:

```csharp
builder.Services.AddFlashMediator(
    typeof(Program).Assembly,
    typeof(ApplicationAssemblyMarker).Assembly);
```

FlashMediator scans these assemblies and registers every implementation of:

- `IRequestHandler<TRequest>`
- `IRequestHandler<TRequest, TResponse>`

## Request with a Response

```csharp
public sealed record GetProductQuery(Guid ProductId)
    : IRequest<ProductDto>;
```

```csharp
public sealed class GetProductQueryHandler
    : IRequestHandler<GetProductQuery, ProductDto>
{
    private readonly IProductRepository _products;

    public GetProductQueryHandler(IProductRepository products)
    {
        _products = products;
    }

    public async Task<ProductDto> Handle(
        GetProductQuery request,
        CancellationToken cancellationToken)
    {
        return await _products.GetByIdAsync(
            request.ProductId,
            cancellationToken);
    }
}
```

```csharp
var product = await mediator.Send(
    new GetProductQuery(productId),
    cancellationToken);
```

## Command without a Response

```csharp
public sealed record DeleteProductCommand(Guid ProductId)
    : IRequest;
```

```csharp
public sealed class DeleteProductCommandHandler
    : IRequestHandler<DeleteProductCommand>
{
    private readonly IProductRepository _products;

    public DeleteProductCommandHandler(IProductRepository products)
    {
        _products = products;
    }

    public async Task Handle(
        DeleteProductCommand request,
        CancellationToken cancellationToken)
    {
        await _products.DeleteAsync(
            request.ProductId,
            cancellationToken);
    }
}
```

```csharp
await mediator.Send(
    new DeleteProductCommand(productId),
    cancellationToken);
```

## Pipeline Behaviors

Pipeline behaviors run logic before and after request handlers. Typical uses are logging, validation, authorization, transactions, performance monitoring, exception handling and caching.

```csharp
public sealed class LoggingBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
{
    private readonly ILogger<LoggingBehavior<TRequest, TResponse>> _logger;

    public LoggingBehavior(
        ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    {
        _logger = logger;
    }

    public async ValueTask<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "Handling request {RequestType}",
            typeof(TRequest).Name);

        var response = await next();

        _logger.LogInformation(
            "Handled request {RequestType}",
            typeof(TRequest).Name);

        return response;
    }
}
```

```csharp
builder.Services.AddPipelineBehavior(typeof(LoggingBehavior<,>));
```

Behaviors run in registration order before the handler, then unwind in reverse order after it.

If a behavior has nothing to do asynchronously, make it non-async and return `next()` directly:

```csharp
public ValueTask<TResponse> Handle(
    TRequest request,
    RequestHandlerDelegate<TResponse> next,
    CancellationToken cancellationToken)
{
    return next();
}
```

## HybridCache Integration

FlashMediator can cache every request that implements `ICacheableQuery`.

```csharp
builder.Services
    .AddFlashMediator(typeof(Program).Assembly)
    .AddFlashMediatorHybridCache();
```

Without a distributed cache provider, HybridCache uses in-memory L1 only.

## Cacheable Queries

```csharp
public sealed record GetProductByIdQuery(Guid ProductId)
    : IRequest<ProductDto>, ICacheableQuery
{
    public string CacheKey => $"products:{ProductId}";

    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);

    public TimeSpan? LocalCacheExpiration => TimeSpan.FromMinutes(1);

    public IReadOnlyCollection<string> CacheTags =>
        ["products", $"product:{ProductId}"];
}
```

| Property | Description |
|---|---|
| `CacheKey` | Unique key used to store and read the response |
| `Expiration` | Total cache lifetime, including the distributed cache |
| `LocalCacheExpiration` | Lifetime in the local in-memory cache |
| `CacheTags` | Tags attached to the cached response |

- On a cache hit, the handler does not run.
- On a cache miss, the handler runs and its response is stored in HybridCache.

## Redis as L2 Cache

```bash
dotnet add package Microsoft.Extensions.Caching.StackExchangeRedis
```

```csharp
builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration =
        builder.Configuration.GetConnectionString("Redis");
});

builder.Services
    .AddFlashMediator(typeof(Program).Assembly)
    .AddFlashMediatorHybridCache();
```

L1 belongs to a single application instance. L2 is shared by every instance connected to the same distributed cache.

## Tag-Based Cache Invalidation

Commands can clear cached queries by implementing `ICacheInvalidator`:

```csharp
public sealed record UpdateProductCommand(Guid ProductId, string Name)
    : IRequest, ICacheInvalidator
{
    public IReadOnlyCollection<string> CacheTags =>
        ["products", $"product:{ProductId}"];
}
```

After the handler completes successfully, FlashMediator removes the matching entries with `HybridCache.RemoveByTagAsync`. If the handler throws, nothing is invalidated.

## Cache Key Recommendations

A cache key must include every value that can change the result:

```csharp
public string CacheKey =>
    $"tenant:{TenantId}:products:{ProductId}";
```

Values to consider:
- tenant or organization id
- user id, for user-specific data
- entity id
- page number and page size
- filters and sorting
- language or culture

## ValueTask Usage Rules

A `ValueTask` must be consumed exactly once.

- Await the result of `Send` directly.
- Do not await the same `ValueTask` twice.
- Do not read `.Result` before it completes.
- To use it with `Task.WhenAll`, or to store it and await it later, convert it first with `.AsTask()`.

## Migrating from 1.x

| API | 1.x | 2.x |
|---|---|---|
| `IMediator.Send(IRequest)` | `Task` | `ValueTask` |
| `IMediator.Send<TResponse>(...)` | `Task<TResponse>` | `ValueTask<TResponse>` |
| `IPipelineBehavior.Handle` | `Task<TResponse>` | `ValueTask<TResponse>` |
| `RequestHandlerDelegate<TResponse>` | `Task<TResponse>` | `ValueTask<TResponse>` |
| `IRequestHandler.Handle` | `Task` | unchanged |

- Code that already does `await mediator.Send(...)` needs no change.
- Methods that return `mediator.Send(...)` as a `Task` must either change their return type to `ValueTask` or call `.AsTask()`.
- Custom pipeline behaviors must change `Task<TResponse> Handle` to `ValueTask<TResponse> Handle`.
- Test mocks must return a value or a `ValueTask` instead of a `Task`:

```csharp
mediator.Send(Arg.Any<GetProductQuery>(), Arg.Any<CancellationToken>())
    .Returns(product);
```

Upgrading from 2.0.1 to 2.0.3 needs no code changes.

## Public API Overview

| Type | Purpose |
|---|---|
| `IMediator` | Sends requests to their registered handlers |
| `IRequest<TResponse>` | Defines a request that returns a response |
| `IRequest` | Defines a request without a response |
| `IRequestHandler<TRequest, TResponse>` | Handles a request with a response |
| `IRequestHandler<TRequest>` | Handles a request without a response |
| `IPipelineBehavior<TRequest, TResponse>` | Adds cross-cutting behavior around handlers |
| `RequestHandlerDelegate<TResponse>` | Represents the next step in the pipeline |
| `ICacheableQuery` | Marks a request as cacheable |
| `ICacheInvalidator` | Marks a request as a cache invalidator |

## Notes

- Register `AddFlashMediatorHybridCache` only if you need query caching.
- Cache invalidation happens only after the handler succeeds.
- Keep `LocalCacheExpiration` short when you run several application instances.
- Cached response types must be serializable if you use a distributed cache.
- HybridCache reuses the same instance on L1 hits only for types that are `sealed` and marked `[ImmutableObject(true)]`. Every other type is deserialized again on each hit.

## License

FlashMediator is licensed under the MIT License.
