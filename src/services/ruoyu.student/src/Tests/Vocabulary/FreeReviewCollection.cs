using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

// The two HTTP/PG fixtures must not add database and server load to the existing 500ms HTTP checks.
[CollectionDefinition(FreeReviewCollection.Name, DisableParallelization = true)]
public sealed class FreeReviewCollection
{
    public const string Name = "VocabularyFreeReviews";
}
