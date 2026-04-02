using Ruoyu.Study.Student.Infra.Database;
using Ruoyu.Study.Student.Infra.Database.Entity;
using Ruoyu.Study.Student.Infra.Database.Table;

namespace Ruoyu.Study.Student.Domain;

/// <summary>
/// 学生档案领域服务
/// </summary>
public static class StudentProfileService
{
    /// <summary>
    /// 创建学生档案
    /// </summary>
    public static StudentProfileEntity Create(StudentDbEngine dbEngine, StudentProfileEntity entity)
    {
        return dbEngine.Executor.Transaction(tran =>
        {
            entity.Id = Guid.NewGuid().ToString();
            entity.Level = CalculateLevel(entity.CurrentScore);
            entity.CreatedAt = DateTime.UtcNow;
            entity.UpdatedAt = DateTime.UtcNow;

            dbEngine.Insert(entity, null, tran);
            return entity;
        });
    }

    /// <summary>
    /// 更新学生档案
    /// </summary>
    public static bool Update(StudentDbEngine dbEngine, StudentProfileEntity entity)
    {
        var exist = dbEngine.SelectById<StudentProfileEntity>(entity.Id);
        if (exist == null) return false;

        exist.Name = entity.Name;
        exist.Grade = entity.Grade;
        exist.CurrentScore = entity.CurrentScore;
        exist.Level = CalculateLevel(entity.CurrentScore);
        exist.UpdatedAt = DateTime.UtcNow;

        return dbEngine.Update(exist) > 0;
    }

    /// <summary>
    /// 获取学生档案
    /// </summary>
    public static StudentProfileEntity? GetById(StudentDbEngine dbEngine, string studentId)
    {
        return dbEngine.SelectById<StudentProfileEntity>(studentId);
    }

    /// <summary>
    /// 根据分数段计算学生等级
    /// </summary>
    public static StudentLevel CalculateLevel(int score)
    {
        return score switch
        {
            < 90 => StudentLevel.Low,
            >= 90 and < 120 => StudentLevel.Medium,
            >= 120 => StudentLevel.High,
            _ => StudentLevel.Low
        };
    }

    /// <summary>
    /// 获取等级名称
    /// </summary>
    public static string GetLevelName(StudentLevel level)
    {
        return level switch
        {
            StudentLevel.Low => "低分段",
            StudentLevel.Medium => "中分段",
            StudentLevel.High => "高分段",
            _ => "未知"
        };
    }
}

public enum StudentLevel
{
    Low = 0,      // 90分以下
    Medium = 1,   // 90-120分
    High = 2      // 120-140分
}
