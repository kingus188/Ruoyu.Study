namespace Ruoyu.Study.Student.Domain.Models;

/// <summary>
/// 词汇学习计划状态（IKKT4U）。状态规则唯一权威位置是 ADR-0019 统一语义模型；
/// Active 期间每个学生至多一个（数据库部分唯一索引兜底），Completed/Ended 不可再修改。
/// Completed 只存在于历史数据：计划不再自动结束，只有「结束计划」使其 Ended（「持续计划」节）。
/// </summary>
public enum VocabPlanStatus
{
    Active = 1,
    Completed = 2,
    Ended = 3,
}

/// <summary>计划控制权归属：学生自建且未被教师调整为 Student；教师指派、调整或接管后为 Teacher。</summary>
public enum VocabPlanController
{
    Student = 1,
    Teacher = 2,
}

/// <summary>发起计划操作的主体：学生（计划归属学生本人）或教师。</summary>
public enum VocabPlanActorType
{
    Student = 1,
    Teacher = 2,
}
