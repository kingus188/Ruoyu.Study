using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Domain.Services;

/// <summary>计划范围的词库快照结果：范围内去重单词数（多书段时同一单词只计一次）。</summary>
public sealed record VocabularyPlanScope(int WordCount);

/// <summary>
/// 计划范围读取端口（IKKT4U）。实现负责访问词库（Lexarbor）：
/// 校验每个书段的书存在且启用、校验单元属于该书、按去重口径计算全部书段的范围词数。
/// 词库错误（书不存在/停用/单元不存在/暂时不可用）由实现以 LexarborCatalogException 抛出。
/// </summary>
public interface IVocabularyPlanScopeReader
{
    Task<VocabularyPlanScope> ReadScopeAsync(IReadOnlyList<VocabPlanSegment> segments, CancellationToken cancellationToken = default);
}
