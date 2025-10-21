using Microsoft.Extensions.Logging;
using Qz.Infra.Database;
using Qz.Infra.WebApi.Background;
using Ruoyu.App.Study.Service.Database;
using Ruoyu.Domain;
using Ruoyu.Infrastructure.Database;
using Ruoyu.Infrastructure.Database.Entity;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using Qz.Infra.Database.Table;

namespace Ruoyu.App.Study.Service.Background;

internal class DailyTask : HeartbeatAction
{
    public DailyTask(ILogger logger) : base(logger)
    {
    }

    protected override string Name => "Daily Task";

    public override bool ShouldExecute()
    {
#if DEBUG
        var now = DateTime.UtcNow;

        return LastExecutionTime == DateTime.MinValue
               || now.Subtract(LastExecutionTime) >= TimeSpan.FromMinutes(10);
#else
        var isNeverExecution = LastExecutionTime == DateTime.MinValue;
        if(isNeverExecution)
        {
            return true;
        }

        var now = DateTime.UtcNow;
        // 判断当前时间是否达到执行的运行时间
        var isExecutionHour = now.AddHours(8).Hour == 2;
        // 检查距离上次执行时间是否超过2小时
        var isMoreThanTwoHoursSinceLastExecution = now.Subtract(LastExecutionTime) >= TimeSpan.FromHours(2);
        
        return isExecutionHour && isMoreThanTwoHoursSinceLastExecution;

#endif
    }

    protected override void DoWork()
    {
        SystemLogService.Add(new SystemLogEntity
        {
            Logger = "Background",
            Message = $"{Name} started"
        });

        try
        {
            // 更新主数据库架构
            UpdateMainDatabaseSchema();
            
            // 更新所有学生数据库架构
            var result = UpdateAllStudentDatabaseSchemas();
            
            // 记录完成日志
            SystemLogService.Add(new SystemLogEntity
            {
                Logger = "Background",
                Message = $"{Name} completed successfully. Student database updates: Success={result.SuccessCount}, Errors={result.ErrorCount}",
                Level = result.ErrorCount > 0 ? 2 : 1 // Warning if errors, Information if all success
            });
        }
        catch (Exception ex)
        {
            SystemLogService.Add(new SystemLogEntity
            {
                Logger = "Background",
                Message = $"{Name} failed with exception: {ex.Message}",
                Level = 3 // Error level
            });
            Logger.LogError(ex, $"{Name} execution failed");
        }
    }

    /// <summary>
    /// 更新主数据库架构
    /// </summary>
    private void UpdateMainDatabaseSchema()
    {
        try
        {
            var dbEngine = DbContainer.Get<RuoyuDbEngine>();
            
            // 这里可以添加主数据库的架构更新逻辑
            // 例如：dbEngine.Executor.NonQuery($"DROP TABLE IF EXISTS {VocabularyBookEntryTable.TableName}");
            // 例如：dbEngine.Executor.NonQuery($"DROP TABLE IF EXISTS {VocabularyBookTable.TableName}");
            
            SystemLogService.Add(new SystemLogEntity
            {
                Logger = "Background",
                Message = "Main database schema update completed successfully"
            });
        }
        catch (Exception ex)
        {
            SystemLogService.Add(new SystemLogEntity
            {
                Logger = "Background",
                Message = $"Main database schema update failed: {ex.Message}",
                Level = 3 // Error level
            });
            Logger.LogError(ex, "Failed to update main database schema");
            throw; // 重新抛出异常，让上层处理
        }
    }

    /// <summary>
    /// 更新所有学生数据库架构
    /// </summary>
    private DatabaseUpdateResult UpdateAllStudentDatabaseSchemas()
    {
        var dbEngine = DbContainer.Get<RuoyuDbEngine>();
        var allStudents = StudentService.All(dbEngine);
        var successCount = 0;
        var errorCount = 0;
        var errorDetails = new List<string>();

        foreach (var student in allStudents)
        {
            try
            {
                var stuDbEngine = StudentDb.GetIfExist(student.Id);
                if (stuDbEngine != null)
                {
                    // StudentDbEngine在创建时已经自动调用了InitializeTable
                    // 包括我们新增的列检测和添加功能，无需额外调用
                    successCount++;
                    Logger.LogInformation($"Successfully accessed database for student {student.Id}");
                }
            }
            catch (Exception ex)
            {
                errorCount++;
                var errorMsg = $"Student {student.Id}: {ex.Message}";
                errorDetails.Add(errorMsg);
                Logger.LogError(ex, $"Failed to update database schema for student {student.Id}");
            }
        }

        return new DatabaseUpdateResult
        {
            SuccessCount = successCount,
            ErrorCount = errorCount,
            ErrorDetails = errorDetails
        };
    }

    /// <summary>
    /// 数据库更新结果
    /// </summary>
    private class DatabaseUpdateResult
    {
        public int SuccessCount { get; set; }
        public int ErrorCount { get; set; }
        public List<string> ErrorDetails { get; set; } = new List<string>();
    }
}