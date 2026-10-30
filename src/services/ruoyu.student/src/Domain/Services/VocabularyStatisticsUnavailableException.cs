namespace Ruoyu.Study.Student.Domain.Services;

public sealed class VocabularyStatisticsUnavailableException() : Exception("Vocabulary statistics changed during the read.");
