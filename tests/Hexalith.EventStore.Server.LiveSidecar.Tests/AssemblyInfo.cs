using Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

using Microsoft.AspNetCore.Hosting;

using Xunit.Sdk;
using Xunit.v3;

// Independent live-sidecar collections each own isolated ports, app IDs, and configuration
// without mutating process-wide DAPR_HTTP_PORT/DAPR_GRPC_PORT environment variables.
// Tests sharing one mutable sidecar host stay serialized within their [Collection(...)], and
// process-global environment-mutating tests run in DisableParallelization = true collections.
[assembly: Parallelization(Mode = ParallelMode.Collections)]
[assembly: HostingStartup(typeof(Oq8HostingStartup))]
