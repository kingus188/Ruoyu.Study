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
    /// 智能决定是否使用中文题目（确保10次中3-4次是中文题目，且分布均匀）
    /// </summary>
    /// <param name="bookId">书籍ID</param>
    /// <returns>true=中文选英语, false=英语选中文</returns>
    public static bool ShouldUseChineseQuestion(string bookId)
    {
        var sessionKey = GetSessionKey(bookId);
        var session = GetOrCreateSession(sessionKey);
        
        // 如果已经达到10题，重置会话
        if (session.TotalQuestions >= 10)
        {
            session.Reset();
        }
        
        var totalQuestions = session.TotalQuestions;
        var chineseQuestions = session.ChineseQuestions;
        var remainingQuestions = 10 - totalQuestions;
        var remainingChineseSlots = 4 - chineseQuestions; // 最多4次中文题
        
        bool shouldUseChinese;
        
        // 决策逻辑：确保10次中有3-4次中文题，且分布均匀
        if (totalQuestions == 0)
        {
            // 第一题：随机决定，但避免固定模式
            shouldUseChinese = new Random().Next(100) < 35; // 35%概率中文题
        }
        else if (chineseQuestions >= 4)
        {
            // 已经有4次中文题了，剩下的都是英文题
            shouldUseChinese = false;
        }
        else if (remainingChineseSlots > remainingQuestions)
        {
            // 剩余题目不足以完成中文题配额，必须出中文题
            shouldUseChinese = true;
        }
        else if (chineseQuestions < 3 && remainingQuestions <= 3)
        {
            // 还没到3次中文题，但剩余题目不多了，必须出中文题
            shouldUseChinese = true;
        }
        else
        {
            // 根据当前进度动态调整概率，避免前几题都是中文
            var targetRatio = 0.35; // 目标比例35% (3.5/10)
            var currentRatio = (double)chineseQuestions / totalQuestions;
            
            // 如果当前比例低于目标，增加中文题概率；否则降低
            var probability = currentRatio < targetRatio ? 0.45 : 0.25;
            shouldUseChinese = new Random().NextDouble() < probability;
        }
        
        // 记录题目类型
        session.RecordQuestion(shouldUseChinese);
        
        return shouldUseChinese;
    }

    private static string GetSessionKey(string bookId)
    {
        return $"question_session_{bookId}";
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

