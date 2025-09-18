namespace Ruoyu.Study.Client.Forms.Question;

/// <summary>
/// 题目知识点标签内部类
/// </summary>
public class QuestionKnowledgeTag
{
    public string KnowledgeId { get; set; }
    public string KnowledgeName { get; set; }
    public double Weight { get; set; }
    
    public string DisplayText => $"{KnowledgeName} (权重: {Weight:F1})";
    
    /// <summary>
    /// 重写ToString方法，确保ListBox正确显示
    /// </summary>
    public override string ToString()
    {
        return DisplayText;
    }
}
