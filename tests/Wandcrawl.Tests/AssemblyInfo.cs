// Arch keeps process-wide static registries (world ids, component types) that are not safe to
// mutate from parallel tests. The simulation itself is single-threaded.
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]
