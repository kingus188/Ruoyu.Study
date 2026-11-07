using Xunit;

// Several factories set process-wide environment variables that Program.cs reads while the
// host builds, so test classes must not run in parallel.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
