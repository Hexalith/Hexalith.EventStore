# BCP-2026-0324: Remove MediatR Pipeline Dependency (Story 3.24 / OR30)

- **Proposal ID:** `BCP-2026-0324`
- **Status:** `draft` (transitions to `approved` with `approval_pr_url` upon maintainer PR approval and merge)
- **Target Major Version:** `8` (`8.0.0`, SemVer-major under NFR12 / Story 3.18)
- **Requirements Trace:** PRD §12 `OR30`, NFR11, NFR12 (`R18`, `R19`), Story `3.24`
- **Affected Inventory Surfaces:**
    - `api:Hexalith.EventStore.Server`
    - `api:Hexalith.EventStore.Gateway`
    - `nuget:Hexalith.EventStore.Server`
    - `nuget:Hexalith.EventStore.Gateway`

## Rationale

`MediatR` `15.0.0` carries a dual RPL-1.5 / Lucky Penny Software commercial license. Removing `MediatR` from `Hexalith.EventStore.Server`, `Hexalith.EventStore.Gateway`, and the `Hexalith.EventStore` host ensures all 14 MIT-licensed release packages declared in [`tools/release-packages.json`](../../../tools/release-packages.json) carry zero `MediatR` or `MediatR.Contracts` dependencies and zero RPL-1.5 / commercial license obligations.

## Breaking Surface Summary

1. **NuGet dependencies removed (`nuget:Hexalith.EventStore.Server`, `nuget:Hexalith.EventStore.Gateway`):**
    - Removed `<PackageReference Include="MediatR" />` from `Hexalith.EventStore.Server`, `Hexalith.EventStore.Gateway`, and host `Hexalith.EventStore`.
    - Removed `"LuckyPennySoftware.MediatR.License"` log filter entries from host and sample `appsettings.json` files.
2. **Public `.NET` API changes (`api:Hexalith.EventStore.Server`):**
    - Added EventStore-owned pipeline abstractions in `Hexalith.EventStore.Server.Pipeline`:
        - `IRequest<out TResponse>`
        - `IRequestHandler<in TRequest, TResponse>` (`Handle(TRequest, CancellationToken)`)
        - `IPipelineBehavior<in TRequest, TResponse>` (`Handle(TRequest, RequestHandlerDelegate<TResponse>, CancellationToken)`)
        - `RequestHandlerDelegate<TResponse>` (`Task<TResponse>(CancellationToken = default)`)
        - `IRequestDispatcher` (`SendAsync<TResponse>(IRequest<TResponse>, CancellationToken = default)`)
        - `RequestDispatcher`, `RequestPipelineBuilder`, and `RequestPipelineServiceCollectionExtensions.AddEventStoreRequestPipeline(...)`
    - `SubmitCommand` now implements `Hexalith.EventStore.Server.Pipeline.IRequest<SubmitCommandResult>` (no longer `MediatR.IRequest<SubmitCommandResult>`).
    - `SubmitQuery` now implements `Hexalith.EventStore.Server.Pipeline.IRequest<SubmitQueryResult>` (no longer `MediatR.IRequest<SubmitQueryResult>`).
    - `SubmitCommandHandler` and `SubmitQueryHandler` now implement `Hexalith.EventStore.Server.Pipeline.IRequestHandler<,>`.
3. **Public `.NET` API changes (`api:Hexalith.EventStore.Gateway`):**
    - `AuthorizationBehavior<TRequest, TResponse>`, `RouteCatalogEligibilityBehavior<TRequest, TResponse>`, `LoggingBehavior<TRequest, TResponse>`, `ValidationBehavior<TRequest, TResponse>`, and internal `OwnerCommandRefusalBehavior` now implement `Hexalith.EventStore.Server.Pipeline.IPipelineBehavior<,>` and accept `Hexalith.EventStore.Server.Pipeline.RequestHandlerDelegate<TResponse>`.
    - `CommandsController`, `QueriesController`, and `ReplayController` constructors now accept `Hexalith.EventStore.Server.Pipeline.IRequestDispatcher` instead of `MediatR.IMediator`.
4. **Structured log message and `FailureLayer` updates:**
    - `LoggingBehavior` templates (preserving `EventId` `1000`–`1003` and all structured fields/stages) changed prefix from `"MediatR pipeline ..."` to `"Request pipeline ..."`.
    - `AuthorizationBehavior` failure audit `FailureLayer` default changed from `"MediatR.AuthorizationBehavior"` to `"Pipeline.AuthorizationBehavior"`.

## Preserved Runtime Behavior

- The live five-behavior gateway pipeline order is preserved verbatim:
    1. `AuthorizationBehavior<,>` (outermost — unauthorized requests fail before pipeline entry/exit logs)
    2. `RouteCatalogEligibilityBehavior<,>`
    3. `LoggingBehavior<,>`
    4. `ValidationBehavior<,>`
    5. `OwnerCommandRefusalBehavior` (`SubmitCommand` only)
    6. Terminal handler (`SubmitCommandHandler` / `SubmitQueryHandler`)
- `AddEventStoreServer` and `AddEventStore` continue to compose in either registration order while preserving custom concrete `SubmitCommandHandler` and custom `IRequestHandler<,>` DI overrides.
- All HTTP routes, OpenAPI schemas, Problem Details types, headers, wire envelopes, DAPR actor contracts, CloudEvents 1.0 bindings, SignalR contracts, and REST generator outputs remain unchanged.

## Consumer Migration Steps (v7.x to v8.0.0)

1. Remove any transitive reliance on `MediatR` previously brought in by `Hexalith.EventStore.Server` or `Hexalith.EventStore.Gateway`. If your own application code still uses `MediatR`, reference it explicitly in your project.
2. Replace `using MediatR;` with `using Hexalith.EventStore.Server.Pipeline;` in any code referencing EventStore pipeline handlers, behaviors, or controller constructors.
3. Replace `IMediator` constructor arguments or DI overrides for `CommandsController`, `QueriesController`, and `ReplayController` with `IRequestDispatcher`, and update `.Send(...)` calls to `.SendAsync(...)`.
4. Replace custom `services.AddMediatR(...)` test or host wiring for EventStore pipeline handlers/behaviors with `services.AddEventStoreRequestPipeline(pipeline => ...)`.
5. Remove `"LuckyPennySoftware.MediatR.License"` entries from `appsettings*.json`.
6. Update log queries or alert rules matching `"MediatR pipeline "` or `FailureLayer=MediatR.AuthorizationBehavior` to match `"Request pipeline "` and `FailureLayer=Pipeline.AuthorizationBehavior` (or match the unchanged `Stage=PipelineEntry`/`PipelineExit`/`PipelineError`/`PipelineRejection`/`AuthorizationFailed` structured fields).
