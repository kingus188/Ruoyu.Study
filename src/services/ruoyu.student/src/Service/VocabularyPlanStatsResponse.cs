using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Service;

internal sealed record VocabularyPlanStatsResponse(bool Success, IReadOnlyList<VocabularyPlanStats> Data);
