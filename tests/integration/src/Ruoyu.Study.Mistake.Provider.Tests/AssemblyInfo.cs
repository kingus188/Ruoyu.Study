using Xunit;

// Consumer host factories mutate process-wide environment read by Program and
// inherited by subprocess fixtures. Preserve their original sequential isolation.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
