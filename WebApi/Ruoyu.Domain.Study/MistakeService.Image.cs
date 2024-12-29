using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Input;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using Ruoyu.Infrastructure.Study.Model;
using Ruoyu.Infrastructure.Study.Tools;
using System;
using System.Linq;

namespace Ruoyu.Domain.Study;

partial class MistakeService
{
    public static string RotateImage(StudentDbEngine dbEngine, string mistakeId, bool clockwise)
    {
        return dbEngine.Executor.Execute(con =>
        {
            var mistake = dbEngine.Select<MistakeEntity>(mistakeId, con).FirstOrDefault();
            if (mistake == null || mistake.Archived())
            {
                return string.Empty;
            }

            var image = ImageTool.Rotate(mistake.Source, clockwise, 90);

            var input = new InputValues();
            input.Add(MistakeTable.Source, image);
            var where = new WhereConditions();
            where.Add(MistakeTable.Id, mistake.Id);
            dbEngine.Update(MistakeTable.TableName, input, where, con);
            return ImageTool.ToBase64(image);
        });
    }

    public static string EnhanceImage(StudentDbEngine dbEngine, string mistakeId, string processLogId)
    {
        return ProcessImage(dbEngine, mistakeId, processLogId,
            EnumImageAction.Enhance, bytes => TextIn.Enhance(bytes).Result.Images[0].Image);
    }

    public static string EraseHandWrite(StudentDbEngine dbEngine, string mistakeId, string processLogId)
    {
        return ProcessImage(dbEngine, mistakeId, processLogId,
            EnumImageAction.Erase, bytes => TextIn.HandWrittenErase(bytes).Result.Image);
    }

    private static string ProcessImage(StudentDbEngine dbEngine, string mistakeId, string processLogId,
        EnumImageAction actionType, Func<byte[], string> action)
    {
        return dbEngine.Executor.Execute(con =>
        {
            var mistake = dbEngine.Select<MistakeEntity>(mistakeId, con).FirstOrDefault();
            if (mistake == null || mistake.Archived())
            {
                return string.Empty;
            }

            // 如果没有使用以前的处理log，就采用错题原图
            MistakeProcessLogEntity processLog = null;
            if (string.IsNullOrEmpty(processLogId) == false)
            {
                processLog = dbEngine.Select<MistakeProcessLogEntity>(processLogId, con).FirstOrDefault();
            }
            var sourceData = processLog == null ? mistake.Source : processLog.Image;
            var imageBase64 = action(sourceData);

            var newProcessLog = new MistakeProcessLogEntity
            {
                Id = dbEngine.GenerateUtcTimeId(MistakeProcessLogTable.TableName, MistakeProcessLogTable.Id, con),
                Action = (int)actionType,
                Date = DateTime.UtcNow,
                MistakeId = mistakeId,
                Image = ImageTool.FromBase64(imageBase64)
            };
            dbEngine.Insert(newProcessLog, con);

            return imageBase64;
        });
    }
}