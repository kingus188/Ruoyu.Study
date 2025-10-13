using System;
using System.Collections.Concurrent;

namespace Ruoyu.Study.Vocabulary.Domain;

/// <summary>
/// 题目会话管理服务：负责智能控制题目类型比例
/// </summary>
public static class QuestionSessionService
{
    private static readonly ConcurrentDictionary<string, QuestionSession> _sessions = new();

    /// <summary>
    /// 智能决定是否使用中文题目（确保10次中3-5次是中文题目）
    /// </summary>
    /// <param name="wordId">单词ID</param>
    /// <param name="bookId">书籍ID</param>
    /// <returns>true=中文选英语, false=英语选中文</returns>
    public static bool ShouldUseChineseQuestion(string wordId, string bookId)
    {
        var sessionKey = GetSessionKey(wordId, bookId);
        var session = GetOrCreateSession(sessionKey);
        
        // 如果已经达到10题，重置会话
        if (session.TotalQuestions >= 10)
        {
            session.Reset();
        }
        
        // 计算当前中文题目比例
        var chineseRatio = session.TotalQuestions > 0 ? (double)session.ChineseQuestions / session.TotalQuestions : 0;
        var remainingQuestions = 10 - session.TotalQuestions;
        var remainingChineseSlots = Math.Max(0, 5 - session.ChineseQuestions);
        
        // 决策逻辑：
        // 1. 如果中文题目比例 < 30% 且还有中文题目配额，优先出中文题
        // 2. 如果中文题目比例 >= 50%，优先出英文题
        // 3. 其他情况随机决定，但偏向英文题
        bool shouldUseChinese;
        if (chineseRatio < 0.3 && remainingChineseSlots > 0)
        {
            shouldUseChinese = true; // 出中文题
        }
        else if (chineseRatio >= 0.5)
        {
            shouldUseChinese = false; // 出英文题
        }
        else
        {
            // 随机决定，但偏向英文题
            shouldUseChinese = new Random().NextDouble() < 0.3;
        }
        
        // 记录题目类型
        session.RecordQuestion(shouldUseChinese);
        
        return shouldUseChinese;
    }

    private static string GetSessionKey(string wordId, string bookId)
    {
        return $"question_session_{wordId}_{bookId}";
    }

    private static QuestionSession GetOrCreateSession(string sessionKey)
    {
        return _sessions.GetOrAdd(sessionKey, _ => new QuestionSession());
    }
}

/// <summary>
/// 题目会话信息
/// </summary>
public class QuestionSession
{
    public int TotalQuestions { get; set; }

    public int ChineseQuestions { get; set; }
    
    public void RecordQuestion(bool isChinese)
    {
        TotalQuestions++;
        if (isChinese) ChineseQuestions++;
    }
    
    public void Reset()
    {
        TotalQuestions = 0;
        ChineseQuestions = 0;
    }
}

