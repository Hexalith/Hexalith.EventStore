using Xunit.Sdk;
using Xunit.v3;

// Process-global mutators (Console.SetOut, env vars, shared static pools) are isolated
// in [CollectionDefinition(..., DisableParallelization = true)] collections.
[assembly: Parallelization(Mode = ParallelMode.Collections)]
