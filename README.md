# FlashMediator

[![NuGet Version](https://img.shields.io/nuget/v/FlashMediator?style=for-the-badge)](https://www.nuget.org/packages/FlashMediator)
[![NuGet Downloads](https://img.shields.io/nuget/dt/FlashMediator?style=for-the-badge)](https://www.nuget.org/packages/FlashMediator)
[![License](https://img.shields.io/badge/license-MIT-green?style=for-the-badge)](https://opensource.org/licenses/MIT)

FlashMediator is a lightweight mediator library for building CQRS-style .NET applications. It works with the built-in .NET dependency injection container.

It provides:
- request/response dispatching
- commands without responses
- pipeline behaviors
- automatic handler discovery
- optional two-level caching through Microsoft HybridCache

Since 2.0.1, the whole pipeline runs on `ValueTask`. A response served from the in-memory cache reaches the caller without allocating a `Task`.

## Features

- Request/response messaging
- Commands without response values
- Automatic request handler registration
- Open generic pipeline behaviors
- `ValueTask` based pipeline
- Cancellation token propagation
- Reflection-cached request dispatching
- Optional HybridCache integration
- In-memory L1 caching by default
- Optional Redis or another `IDistributedCache` provider as L2
- Tag-based cache invalidation
- Redis is not required
- Native .NET dependency injection support

## What's New in 2.0.1

- `IMediator.Send` returns `ValueTask` / `ValueTask<TResponse>`.
- `IPipelineBehavior.Handle` and `RequestHandlerDelegate` return `ValueTask<TResponse>`.
- `HybridCacheBehavior` returns cache results directly, with no async state machine and no closure. An L1 cache hit completes synchronously through the whole pipeline.
- A void request whose pipeline finishes synchronously returns `ValueTask.CompletedTask`.
- Request handlers (`IRequestHandler`) are unchanged and still return `Task`.

### Benchmark (1.x vs 2.0.1)

| Scenario | 1.x | 2.0.1 |
|---|---|---|
| L1 cache hit | 239 ns, 640 B | 116 ns, 480 B |
| Query without cache | 159 ns, 392 B | 164 ns, 368 B |
| Void command | 141 ns, 392 B | 136 ns, 368 B |

Measured with BenchmarkDotNet on .NET 10 on one machine. Your numbers will differ.

## Requirements

- .NET 10.0 or later
- Microsoft.Extensions.DependencyInjection

## Installation

```bash
dotnet add package FlashMediator --version 2.0.1
```

```powershell
Install-Package FlashMediator -Version 2.0.1
```

Use 2.0.1 or later. Version 2.0.0 was published without the `ValueTask` changes and still exposes the 1.x `Task` signatures.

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

Define the request:

```csharp
public sealed record GetProductQuery(Guid ProductId)
    : IRequest<ProductDto>;
```

Write its handler:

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

Send it through `IMediator`:

```csharp
var product = await mediator.Send(
    new GetProductQuery(productId),
    cancellationToken);
```

Or return the result directly from a method:

```csharp
public ValueTask<ProductDto> GetProductAsync(
    Guid productId,
    CancellationToken cancellationToken)
{
    return _mediator.Send(
        new GetProductQuery(productId),
        cancellationToken);
}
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

If a behavior has nothing to do asynchronously, make it non-async and return `next()` directly. That keeps the synchronous path allocation-free:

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

Without a distributed cache provider, HybridCache uses in-memory L1 only:

```text
Request
   ↓
L1 Memory Cache
   ↓ cache miss
Request Handler
   ↓
Store response in L1
```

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

```text
Request
   ↓
L1: Local Memory Cache
   ↓ cache miss
L2: Redis
   ↓ cache miss
Request Handler
   ↓
Store response in L1 and L2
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

```text
UpdateProductCommand
   ↓
Command Handler
   ↓ success
Invalidate "products"
Invalidate "product:{id}"
```

## Cache Key Recommendations

A cache key must include every value that can change the result. For example:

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

Never share a cache key between results that belong to different tenants or authorization scopes.

## ValueTask Usage Rules

A `ValueTask` must be consumed exactly once.

- Await the result of `Send` directly.
- Do not await the same `ValueTask` twice.
- Do not read `.Result` before it completes.
- To use it with `Task.WhenAll`, or to store it and await it later, convert it first with `.AsTask()`.

## Migrating from 1.x

| API | 1.x | 2.0.1 |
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

## Complete Registration Example

```csharp
using FlashMediator;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration =
        builder.Configuration.GetConnectionString("Redis");
});

builder.Services
    .AddFlashMediator(typeof(Program).Assembly)
    .AddPipelineBehavior(typeof(LoggingBehavior<,>))
    .AddFlashMediatorHybridCache();

var app = builder.Build();

app.Run();
```

Redis registration is optional. Remove `AddStackExchangeRedisCache` to use only local in-memory caching.

## Notes

- Register `AddFlashMediatorHybridCache` only if you need query caching.
- Cache invalidation happens only after the handler succeeds.
- Cache tags should name the resources a command affects.
- Keep `LocalCacheExpiration` short when you run several application instances.
- Cached response types must be serializable if you use a distributed cache.
- HybridCache reuses the same instance on L1 hits only for types that are `sealed` and marked `[ImmutableObject(true)]`. Every other type is deserialized again on each hit.
- Your application must stay correct when cached data expires or is missing.

## License

FlashMediator is licensed under the MIT License.
