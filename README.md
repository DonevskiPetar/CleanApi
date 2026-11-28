# CleanApi: Clean Architecture Web API template

ASP.NET Core (.NET 10 LTS) Web API starter with a layered architecture, CQRS-style handlers,
compile-time mapping, validation, EF Core repositories and unit tests.

## Quick start

```bash
dotnet tool restore                 # installs dotnet-ef (local tool)
dotnet run --project src/CleanApi.Api # applies migrations in Development, opens /swagger
dotnet test --solution CleanApi.slnx
```

- Swagger UI: `http://localhost:5128/swagger`
- OpenAPI document: `/openapi/v1.json`
- Health checks: `/health/live` (process up) and `/health/ready` (database and Redis reachable)
- Sample requests: `src/CleanApi.Api/CleanApi.Api.http`

## Use it as a template for new projects

```bash
# once, from this folder
dotnet new install .

# for every new project: "CleanApi" is replaced with your name in namespaces, projects and files
dotnet new cleanapi -n MyShop
cd MyShop && dotnet tool restore && dotnet run --project src/MyShop.Api
```

After changing the template source, run `dotnet new install . --force` to refresh it.
To remove it: `dotnet new uninstall <full path to this folder>`.

`dotnet new install .` also picks up templates in subfolders. A copy of this repository inside it, such as a git
worktree under `.claude/worktrees/`, can be installed in place of the real template. Remove such worktrees first
(`git worktree remove <path>`).

## Continuous integration

GitHub Actions, in `.github/workflows/`:

- **`ci.yml`** runs on every push to `main` and on every pull request: restore, build (warnings and code style are
  errors), `dotnet format --verify-no-changes`, tests, a check that the EF Core migrations match the model
  (`dotnet ef migrations has-pending-model-changes`, so a forgotten migration fails the build), and a check for known
  vulnerable NuGet packages, including transitive ones. Generated projects get this workflow too.
- **`template.yml`** (this repository only, not copied into generated projects) installs the template, generates a
  project, checks that no `CleanApi` text was left behind, and builds and tests the generated project.

To run the same checks locally:

```bash
dotnet build CleanApi.slnx -c Release
dotnet format CleanApi.slnx --verify-no-changes
dotnet test --solution CleanApi.slnx -c Release --no-build
dotnet ef migrations has-pending-model-changes --project src/CleanApi.Infrastructure --startup-project src/CleanApi.Api
dotnet list CleanApi.slnx package --vulnerable --include-transitive
```

## Solution layout

```
src/
  CleanApi.Domain          Entities with their invariants, Result/Error types, domain errors. Depends on nothing.
  CleanApi.Application     Use cases: commands/queries + handlers, validators, read models (DTOs), mappers,
                         and the interfaces (repositories, read context, unit of work) Infrastructure implements.
  CleanApi.Infrastructure  EF Core DbContext, entity configurations, migrations, repositories, caching.
                         No ASP.NET Core reference.
  CleanApi.Api             Controllers, request/response contracts, exception handling, security,
                         Program.cs (composition root).
tests/
  CleanApi.Domain.UnitTests        Entities and Result type.
  CleanApi.Application.UnitTests   Handlers (NSubstitute mocks), validators, mapper, handler pipeline.
  CleanApi.Api.UnitTests           Global exception handler, Error → HTTP status mapping.
  CleanApi.Infrastructure.UnitTests HybridCache-backed cache service (in-memory, no Redis needed).
```

## Environments

| Environment   | Settings file                   | Swagger | Migrate on startup | Auth (JWT) | Connection string from        |
|---------------|---------------------------------|---------|--------------------|------------|-------------------------------|
| Development   | `appsettings.Development.json`  | yes     | yes                | off        | the file (LocalDB)            |
| Test          | `appsettings.Test.json`         | yes     | yes                | on         | `ConnectionStrings__Database` |
| Acceptance    | `appsettings.Acceptance.json`   | yes     | no (pipeline)      | on         | `ConnectionStrings__Database` |
| Production    | `appsettings.Production.json`   | no      | no (pipeline)      | on         | `ConnectionStrings__Database` |

- Select the environment with `ASPNETCORE_ENVIRONMENT` (defaults to `Production` when not set).
- `appsettings.json` holds the shared defaults; the environment file overrides it; environment variables override both.
- Real connection strings and secrets never go in these files. Set them on the host (environment variable,
  Azure App Settings / Key Vault, ...). The app fails at startup with a clear message if the connection string is missing.
- The switches are `OpenApi:Enabled`, `Database:ApplyMigrationsOnStartup` and `Authentication:Enabled`.
  EF Core locks the database while migrating, so several instances starting at once are safe.
- **Authentication** is on everywhere except Development, and every endpoint then requires a valid JWT bearer token
  (health checks and the OpenAPI document stay anonymous). Set `Authentication__Authority` (your identity provider)
  and `Authentication__Audience` on the host; the app refuses to start when authentication is on but not configured.
- **CORS**: list browser origins in `Cors:AllowedOrigins` (none by default). `ETag` and `Location` are exposed.
- **Rate limiting**: `RateLimiting:PermitLimit` requests per `RateLimiting:Window`, per user (`sub` claim, else name)
  or else per client IP (429 above it). Health checks are exempt.
- **Behind a reverse proxy / load balancer**: set `ForwardedHeaders:Enabled` and list the proxies to trust in
  `ForwardedHeaders:KnownProxies` (IPs) or `KnownNetworks` (CIDR, e.g. `10.0.0.0/8`). Otherwise every request seems
  to come from the proxy: all clients share one rate-limit bucket and HTTPS redirection can loop. Headers from
  untrusted addresses are ignored, so clients cannot spoof their IP. Only if the app is reachable exclusively through
  the proxy (e.g. App Service) trust everything: `[ "0.0.0.0/0", "::/0" ]`.
- **Swagger with authentication**: when authentication is on, the OpenAPI document declares the bearer scheme, so
  Swagger UI has an **Authorize** button: paste an access token and every call sends it.
- **Request timeout**: `RequestTimeout` (30 s); longer requests are cancelled with 504.
- To deploy migrations from a pipeline, generate an idempotent script:
  `dotnet ef migrations script --idempotent --project src/CleanApi.Infrastructure --startup-project src/CleanApi.Api -o migrate.sql`

Dependency direction: `Api → Application → Domain` and `Infrastructure → Application`. `Api` references
`Infrastructure` only to wire it up in `Program.cs`.

### CQRS

Writes and reads take separate paths through the layers:

```
Command (write side)
HTTP POST/PUT/DELETE → ProductsController → ICommandHandler<UpdateProductCommand>.Handle(command)
     → LoggingBehavior → ValidationBehavior → CacheInvalidationBehavior → UpdateProductCommandHandler
     → IProductRepository (tracked aggregate) → Product.Update(...) (domain invariants) → IUnitOfWork.SaveChangesAsync
     ← Result / Result<Guid> → 201 + Location / 204, or ProblemDetails

Query (read side)
HTTP GET → ProductsController → IQueryHandler<GetProductByIdQuery, ProductDto>.Handle(query)
     → LoggingBehavior → ValidationBehavior → CachingBehavior → GetProductByIdQueryHandler
     → its own LINQ on IReadDbContext.Products (no tracking) + Mapperly projection: SELECT of the DTO columns only
     ← Result<ProductDto> → mapped to the API's ProductResponse → 200 + ETag, or ProblemDetails
```

- **Commands** (`ICommand` / `ICommand<TId>`) change state through repositories and the unit of work. They return
  nothing, or the id of what they created; never a read model. Clients read the new state with a GET.
- **Queries** (`IQuery<T>`): the handler writes its own query against `IReadDbContext`, which exposes the data as
  no-tracking `IQueryable`s, and projects straight into its DTO. There is no read repository or read service in
  between. Queries never load aggregates for changing, never track entities and never touch a repository or the
  unit of work. (Application references the EF Core base package for `ToListAsync` and the like, but not SQL Server.)
- **Controllers** only translate HTTP: each action injects the one handler it needs and calls it.
- **Domain invariants** live in the entities (`Product.Create` / `Update` return a `Result`), so no code path can
  create an invalid product. The FluentValidation validators mirror them so clients get every field error at once.
- **Handlers** return `Result` / `Result<T>` for every expected failure: validation, not found, conflict.
  `ApiController.Problem(Error)` maps `ErrorType` to 400/401/403/404/409 problem details with an `errorCode`.
  Every 400 has the `ValidationProblemDetails` shape (`errors` per field). Unexpected exceptions are logged by
  `GlobalExceptionHandler` and become a generic 500.
- **Optimistic concurrency**: every entity has a `Version` (an EF Core concurrency token, incremented on each save).
  GET returns it as `ETag: "3"`. Send `If-Match: "3"` with PUT/DELETE to change only that version; a newer version
  returns 409 `Products.ConcurrencyConflict`. Without `If-Match` the last write wins, but two saves racing on the
  same loaded version are still detected.
- **There is no separate service layer.** Each command handler is the application service for one use case: it
  loads, calls the domain, saves and translates failures. A `ProductService` in between would only forward calls.
- **Uniqueness**: handlers pre-check product names for a clear error, and the unique index is the real guarantee.
  `AppDbContext` translates a duplicate-key error into `UniqueConstraintViolationException`, and the handler turns it
  into a 409 instead of a 500.
- **Handlers** are injected straight into controller actions (`[FromServices]`); no mediator, no MediatR
  dependency. Each handler interface resolves to a decorator (`Application/Abstractions/Messaging/HandlerPipeline.cs`)
  that runs the pipeline behaviors in registration order.
- **Mapping** uses [Mapperly](https://mapperly.riok.app/) (source-generated, no reflection).
- **Dependency injection**: each layer has its own `DependencyInjection.cs` (`AddPresentation`,
  `AddApplication`, `AddInfrastructure`). Handlers and validators are discovered automatically.
- **Auditing**: `CreatedAtUtc` / `UpdatedAtUtc` / `Version` are set by `AuditableEntityInterceptor`.
  They have private setters, so only persistence can change them.
- **Package versions** live in `Directory.Packages.props`; shared build settings live in `Directory.Build.props`
  (warnings are treated as errors).
- **Code style** lives in `.editorconfig` and is enforced on build: file-scoped namespaces, braces, `_camelCase`
  private fields, no unused usings, and more. `dotnet format` fixes most findings, and
  `dotnet format --verify-no-changes` is the check to run in CI.
- **Local secrets**: the Api project has a `UserSecretsId`, so `dotnet user-secrets set "<key>" "<value>" --project src/CleanApi.Api`
  works out of the box. Secrets are stored outside the repository and load in Development.

## Adding a feature (e.g. Orders)

1. **Domain**: `Domain/Orders/Order.cs` (inherit `Entity`; private setters, a `Create` factory and methods that
   enforce the invariants and return a `Result`) and `OrderErrors.cs`.
2. **Application**:
   - Write side: `Abstractions/Persistence/IOrderRepository.cs : IRepository<Order>`.
   - Read side: add `IQueryable<Order> Orders { get; }` to `Abstractions/Persistence/IReadDbContext.cs`, and
     `Features/Orders/OrderDto.cs`.
   - `Features/Orders/OrderMapper.cs` (`[Mapper]`) with an `IQueryable<Order> → IQueryable<OrderDto>` projection.
   - `Features/Orders/Commands/CreateOrder/` → `CreateOrderCommand : ICommand<Guid>`,
     `CreateOrderCommandValidator`, `CreateOrderCommandHandler : ICommandHandler<CreateOrderCommand, Guid>`
     (injects `IOrderRepository` + `IUnitOfWork`).
   - `Features/Orders/Queries/GetOrderById/` → `GetOrderByIdQuery : IQuery<OrderDto>` (or `ICachedQuery<OrderDto>`),
     `GetOrderByIdQueryHandler` (injects `IReadDbContext` only and queries `db.Orders` itself).
   - Handlers and validators are registered automatically.
3. **Infrastructure**:
   - `Persistence/Configurations/OrderConfiguration.cs` (picked up automatically; `Version` is a concurrency token
     for every entity).
   - `Persistence/Repositories/OrderRepository.cs : Repository<Order>`, registered in `Infrastructure/DependencyInjection.cs`.
   - In `AppDbContext`: `public DbSet<Order> Orders => Set<Order>();` and
     `IQueryable<Order> IReadDbContext.Orders => Orders.AsNoTracking();`.
   - Add a migration:
     ```bash
     dotnet ef migrations add AddOrders --project src/CleanApi.Infrastructure --startup-project src/CleanApi.Api --output-dir Persistence/Migrations
     ```
4. **Api**: `Contracts/Orders/...Request.cs` / `...Response.cs` (map from the DTO) and
   `Controllers/OrdersController.cs : ApiController`.

## Database

SQL Server via **LocalDB** (installed with Visual Studio). The database is created and migrated
automatically on the first run in Development. LocalDB starts on demand; nothing needs to be running beforehand.

- Connect with SSMS: server `(localdb)\MSSQLLocalDB`, Windows Authentication, database `CleanApi`.
- Connection string: `ConnectionStrings:Database` in `src/CleanApi.Api/appsettings.json`.
- Using a full SQL Server instead (Developer/Express/Docker/Azure SQL): change only the connection string,
  e.g. `Server=localhost;Database=CleanApi;Trusted_Connection=True;TrustServerCertificate=True`.
- For secrets (passwords) don't edit appsettings.json; use user secrets:
  `dotnet user-secrets set "ConnectionStrings:Database" "<connection string>" --project src/CleanApi.Api`.
- PostgreSQL: swap the provider package for `Npgsql.EntityFrameworkCore.PostgreSQL`, replace `UseSqlServer`,
  delete `Persistence/Migrations` and add a new initial migration.

## Caching (Redis)

Queries are cached with [HybridCache](https://learn.microsoft.com/aspnet/core/performance/caching/hybrid): an in-memory
L1 in each instance and Redis as the shared L2. Redis is optional. When `ConnectionStrings:Redis` is empty, each
instance uses its own in-memory cache, which is fine for local development and single-instance hosting.

```bash
docker run -d --name redis -p 6379:6379 redis:7-alpine
dotnet user-secrets set "ConnectionStrings:Redis" "localhost:6379" --project src/CleanApi.Api
# other environments: ConnectionStrings__Redis="<host>:6380,password=<key>,ssl=True"
```

- **Cache a query**: implement `ICachedQuery<T>` instead of `IQuery<T>` and give it a `CacheKey` and `CacheTags`
  (optionally a `CacheExpiration`). `CachingBehavior` runs after validation, and only successful results are cached
  (a `NotFound` is never cached).
- **Bound the key space**: return `false` from `IsCacheable` for parameters with unbounded variety. The product list
  caches only the first `ProductCacheKeys.MaxCachedPage` pages without a search; searches always go to the database.
- **Shared fills**: concurrent misses on one key share a single fill. If the request that started it fails or is
  cancelled, the others run their own query instead of inheriting its failure.
- **Invalidate**: implement `ICacheInvalidatingCommand` on the command and list the tags it makes stale.
  `CacheInvalidationBehavior` evicts them after the handler succeeds. For products, keys and tags live in
  `ProductCacheKeys`: `GetProductById` is tagged `products:{id}`, and every list page is tagged `products:list`.
- **Settings** (`Caching` section): `DefaultExpiration` (Redis TTL, 5 min), `LocalExpiration` (in-memory TTL, 1 min),
  `InstanceName` (Redis key prefix) and `Version` (part of every key: `CleanApi:v1:...`).
- **Changing a cached type**: when a deployment changes the shape of something that is cached (e.g. a property added to
  or renamed on `ProductDto`), increase `Caching:Version`. The new code then uses fresh keys instead of reading JSON
  written by the old code, which would come back with missing values. The old keys expire on their own.
- **Redis outages**: the app keeps running on L1 and the database, and reconnects in the background. Requests don't wait
  for Redis: the connection is opened while the app boots (`RedisConnectionWarmup`), and while it is down every cache
  call fails at once and counts as a miss. `AbortOnConnectFail` is forced off in code, so connection strings don't need
  `abortConnect=False`. `/health/ready` reports Degraded, which still returns 200.
- **Multiple instances**: tag invalidation reaches Redis and the instance that handled the write. Other instances keep
  their in-memory copy until `LocalExpiration`, so keep that value short.
- Values are serialized with System.Text.Json, so cached response types must round-trip through JSON.

## Ideas for next steps

API versioning, integration tests with `Microsoft.AspNetCore.Mvc.Testing`, architecture tests,
Docker support, OpenTelemetry.
