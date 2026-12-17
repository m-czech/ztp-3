# ZTP Lab 3: Shopping cart (CQRS, Clean Architecture, .NET 10, Docker)

A shopping-cart system built from three independent microservices:

| Service | Responsibility |
|---|---|
| **Carts** | Cart lifecycle: create, add/remove products, view, checkout (generates an *order request*), expiry |
| **Products** | Product catalog and **product locks** (reservations), purchase confirmation |
| **Orders** | Turns order requests into orders and **notifies the user** that fulfillment has started |

```mermaid
flowchart LR
    client([Client / devices]) -->|HTTP, X-User-Id| gw[nginx gateway :8080]
    gw -->|round-robin| c1[cart-service #1]
    gw --> c2[cart-service #2]
    gw --> c3[cart-service #3]
    gw -->|GET only| ps[product-service]
    gw --> os[order-service]
    c1 & c2 & c3 -->|HTTP: lock / release / purchase| ps
    c1 & c2 & c3 -->|outbox -> cart.checked-out| mq[(RabbitMQ)]
    mq --> os
    c1 & c2 & c3 --- db1[(PostgreSQL: carts)]
    ps --- db2[(PostgreSQL: products)]
    os --- db3[(PostgreSQL: orders)]
```

## Running

Requirements: Docker (Docker Desktop on Windows/macOS).

```bash
docker compose up -d --build     # postgres, rabbitmq, 3x cart-service, product-service, order-service, gateway
./scripts/demo.sh                # end-to-end walkthrough of every user story (bash: Linux/macOS/Git Bash)
docker compose down -v           # stop and delete data
```

* Gateway (the only API entry point): <http://localhost:8080>
* RabbitMQ management UI: <http://localhost:15673> (guest / guest)
* PostgreSQL: `localhost:15432` (shop / shop; databases `carts`, `products`, `orders`)

Ports can be changed with `GATEWAY_PORT` and `RABBITMQ_UI_PORT`. To see the 15-minute lock expiry without waiting 15 minutes:

```bash
LOCK_DURATION=00:01:00 docker compose up -d
DEMO_EXPIRY=1 ./scripts/demo.sh
```

Manual requests: [requests.http](requests.http) (VS Code REST Client / Rider / Visual Studio).

Tests (no server needed; the PostgreSQL concurrency test starts a throw-away container and is skipped without Docker):

```bash
dotnet test Shop.slnx
```

## API

Every cart, order and notification request must carry the user's unique identifier in the `X-User-Id` header (GUID).

| Method | Path | CQRS | Use case |
|---|---|---|---|
| `POST` | `/api/carts` | command | Create a new cart → `201 {cartId}` |
| `POST` | `/api/carts/{cartId}/items` `{productId}` | command | Add a product (locks it) |
| `DELETE` | `/api/carts/{cartId}/items/{productId}` | command | Remove a product (releases the lock) |
| `POST` | `/api/carts/{cartId}/checkout` | command | Approve the cart → `202 {orderRequestId}` |
| `GET` | `/api/carts/{cartId}` | query | Cart contents and total value |
| `GET` | `/api/carts/current` | query | The user's active cart (e.g. when switching devices) |
| `GET` | `/api/products`, `/api/products/{id}` | query | Catalog with availability (`Available` / `Locked` / `Sold`) |
| `GET` | `/api/orders`, `/api/orders/{id}` | query | The user's orders |
| `GET` | `/api/notifications` | query | The user's notifications |

Internal endpoints of the product service (used only by the cart service; the gateway blocks them):
`PUT/DELETE /api/products/{productId}/locks/{cartId}`, `POST /api/purchases`.

Errors use RFC 7807 problem details: `404` (not found / not yours), `409` (business rule violated, product unavailable), `400` (missing `X-User-Id`).

## How the requirements are met

### Grade 3.0

| Requirement | Implementation |
|---|---|
| Create / add / remove / view (with total) / checkout | `src/Services/Carts/Carts.Application/UseCases/*`, checkout generates an **order request** (`CartCheckedOutIntegrationEvent`) |
| CQRS | Every state change is an `ICommand`, every read is an `IQuery` (`BuildingBlocks.Application/Cqrs.cs`), dispatched via MediatR. Queries use a separate read model (`ICartReadModel`: non-tracking projections) and never load aggregates. |
| Unique user identifier | `X-User-Id` (GUID) → `CurrentUser` binder; every command/query carries `UserId` |
| HTTP to product service | `Carts.Infrastructure/Products/ProductServiceClient.cs` (typed `HttpClient` + resilience handler) |
| **Horizontal scalability** | Cart instances are stateless (all state in PostgreSQL), 3 replicas behind nginx (`deploy.replicas`, or `--scale cart-service=N`). Background jobs are safe to run on every replica (idempotent delete, `FOR UPDATE SKIP LOCKED` outbox). |
| **Concurrency and user isolation** | Each cart belongs to one user. Every handler loads the cart through `GetOwnedAsync`, which returns *404* for other users' carts, and every query filters by `UserId`. Users never share mutable state, so they don't block each other. |
| **Operational consistency** (no add/remove lost across devices) | Optimistic concurrency + automatic retry. **Documented in code:** `Carts.Application/Behaviors/OptimisticConcurrencyRetryBehavior.cs` (see also `Cart.Version`, `CartsDbContext`, `EfUnitOfWork`). Verified by `ConcurrencyTests` (40 parallel operations against real PostgreSQL). |

### +0.5: product locks and 15-minute expiry

* Adding a product **locks** it for the cart; a second cart gets `409`.
* Locks and the cart share one expiry: **15 minutes after the last product was added** (sliding). After that the
  cart is deleted by `ExpiredCartsCleanupJob` and the products become free again.
* The analysis of where the lock belongs is in the next section.

### +0.25: orders and notifications, independent domains

* Checkout writes the order request to a **transactional outbox** in the same DB transaction as the cart status. A
  background publisher sends it to RabbitMQ (at-least-once delivery), so a checked-out cart can never lose its order.
* The **Orders** service consumes it, creates the order (idempotently: the order id is the order request id) and
  stores a notification *"Your order … is being processed"* (`GET /api/notifications`).
* The cart and order domains share **no code**: separate projects, databases and deployments. The only contract
  is the JSON message.

### +0.25: Clean Architecture, DRY, testability

Every service has four layers (dependencies point inwards only):

```
Api  ──▶  Infrastructure  ──▶  Application  ──▶  Domain
(HTTP)    (EF Core, HTTP        (use cases =       (aggregates,
           clients, RabbitMQ,    commands/queries,   business rules)
           background jobs)      ports/interfaces)
```

* One use case = one command/query + handler (`UseCases/*.cs`).
* DRY: shared technical code lives in `src/BuildingBlocks` (CQRS abstractions, error mapping, DB initialization,
  periodic jobs, RabbitMQ). There is also a single parameterized `Dockerfile` for all services.
* Use cases depend only on interfaces (`ICartRepository`, `IProductCatalog`, `TimeProvider`, …), so they are tested
  without a web server, with fakes and an in-memory database (`tests/`), and with a fake clock for expiry.

## Operational consistency (summary)

The same user adds and removes products from several devices at once. Different cart-service instances serve
those requests. The risk is a *lost update*: two requests read the same cart and the later write overwrites the
earlier one.

1. The `Cart` aggregate has a `Version` that **every** change increments, including item-only changes.
2. Saving runs `UPDATE "Carts" ... WHERE "Id" = @id AND "Version" = @loadedVersion`, together with the item rows and
   outbox messages in **one transaction**. If another request committed first, 0 rows match, everything rolls back
   and a `ConcurrencyConflictException` is raised. The database is the arbiter, so this works for any number of
   instances, without distributed locks or sticky sessions.
3. A MediatR pipeline behavior re-runs the whole use case on fresh data. The competing change is already there,
   and this request's change is applied on top. **Both operations end up in the cart.**
4. Calls to the product service are idempotent (lock = "lock or refresh my own lock", release = "release if mine",
   purchase = "already bought by me counts"), so re-running a use case is safe.

## Product locking: where and why

The lock could live in the **cart domain** ("a product is locked if it is in some active cart") or in the
**product domain** ("the product itself records which cart holds it until when").

| | Lock in the cart domain | Lock in the product domain (**chosen**) |
|---|---|---|
| Detecting a conflict | Must check *all other users' carts* for the product, so it needs a global constraint across every cart (e.g. a unique index on the item table) | Single row: one atomic `UPDATE "Products" SET lock … WHERE <product is free or my lock or lock expired>` |
| Scaling carts | The global constraint ties all carts to one database or table, so carts can't be partitioned by user | Carts stay fully independent per user and can be partitioned freely |
| Source of truth for availability | Split: "sold" lives in products, "reserved" in carts, so the catalog can't show reservations without asking carts | One place knows *available / locked / sold*. The catalog, other sales channels and the purchase step all see the same state |
| Purchase (lock → sold) | Two services must agree | Same row, same database, one all-or-nothing transaction |
| Expiry | The lock disappears when the cart is deleted, but only if the cleanup job runs | **Lazy:** an expired lock simply counts as free. Nothing must run at minute 15, and a crashed cart service can never leave a product locked forever |
| Network cost | None (local) | One HTTP call per add/remove/checkout |
| Failure coupling | Cart works when products is down (but it needs products for name/price anyway) | Adding needs the product service (mitigated by retries; all operations idempotent) |
| Cross-service consistency | One transaction | Cart row and lock are in different databases, so they are not covered by one transaction |

**Decision: product domain.** Availability of a product is the product's responsibility (SRP, high cohesion).
Placing it there turns the race "two users add the last item at the same time" into a single atomic database
statement, and lets cart instances and cart storage scale independently. The downsides are handled explicitly:

* **Ordering:** a product is locked *before* it is written into the cart, and released only *after* its removal is
  committed. A product is never in a cart without having been locked.
* **One shared deadline:** the product service grants the expiry (`now + 15 min`, refreshed for every lock of the
  cart on each add) and the cart stores the same timestamp as its `ExpiresAt`, so both sides expire together.
* **Final safety net:** checkout turns the locks into a purchase **all-or-nothing** and fails with `409` if any lock
  was lost. An order never contains a product that wasn't reserved for the buyer.
* **Self-healing:** if a request dies between locking and saving, the orphaned lock just expires.

## Project layout

```
src/
  BuildingBlocks/           technical shared kernel (no business logic)
    BuildingBlocks.Domain           DomainException
    BuildingBlocks.Application      ICommand / IQuery / handlers, NotFound/Conflict exceptions
    BuildingBlocks.Infrastructure   error -> ProblemDetails, CurrentUser, DB init, periodic jobs, RabbitMQ
  Services/
    Carts/     Carts.Domain | Carts.Application | Carts.Infrastructure | Carts.Api
    Products/  Products.Domain | Products.Application | Products.Infrastructure | Products.Api
    Orders/    Orders.Domain | Orders.Application | Orders.Infrastructure | Orders.Api
tests/
  Carts.Tests      domain, use cases (in-memory), retry behavior, concurrency (PostgreSQL container)
  Products.Tests   lock rules, use cases
  Orders.Tests     use cases (idempotency, notification)
gateway/nginx.conf   load balancer / API gateway
scripts/demo.sh      end-to-end demo
```

## Assumptions and simplifications

* Each product is a single, unique item, so a lock covers the whole product (there are no stock quantities).
* Authentication is out of scope. The user is identified by the `X-User-Id` GUID header; in production it would
  come from a validated token, and only `CurrentUser` would change.
* A user has at most one active cart. Per the assignment, creating and closing a cart happen on one device at a
  time, so that check is not race-proof by design.
* Schemas are created with `EnsureCreated` on startup (no migrations), which is enough for a lab.
* A "notification" is stored in the user's inbox (`GET /api/notifications`) and logged. Email or push delivery would
  be another adapter behind the same use case.
