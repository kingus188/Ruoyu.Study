using Google.Protobuf;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Input;
using Ruoyu.Domain.Study.QuestionBank;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Student;
using Ruoyu.Infrastructure.Study.Database.Tables.Student;
using Ruoyu.Infrastructure.Study.Model;
using Ruoyu.Infrastructure.Study.Tools;
using System;
using System.Data;
using ImageOperator = Qz.GrpcImage.Contract.Protos.ImageService.ImageServiceClient;

namespace Ruoyu.Domain.Study;

partial class MistakeService
{
    public static byte[] RotateImage(StudentDbEngine dbEngine, ImageOperator imageOperator, 
        string mistakeId, bool clockwise)
    {
        return dbEngine.Executor.Execute(con =>
        {
            var mistake = dbEngine.SelectById<MistakeEntity>(mistakeId, con);
            if (mistake == null || mistake.Archived())
            {
                return null;
            }

            var image = imageOperator.Rotate(new Qz.GrpcImage.Contract.Protos.RotateRequest
            {
                Image = ByteString.CopyFrom(mistake.Source),
                Clockwise = clockwise,
                Angle = 90
            }).Value.ToByteArray();

            var input = new InputValues();
            input.Add(MistakeTable.Source, image);
            var where = new WhereConditions();
            where.Add(MistakeTable.Id, mistake.Id);
            dbEngine.Update(MistakeTable.TableName, input, where, con);
            return image;
        });
    }

    public static MistakeProcessLogEntity EnhanceImage(StudentDbEngine dbEngine, string mistakeId, string processLogId)
    {
        return ProcessImage(dbEngine, mistakeId, processLogId,
            EnumImageAction.Enhance, bytes => TextIn.Enhance(bytes).Result.Images[0].Image);
    }

    public static MistakeProcessLogEntity EraseHandWrite(StudentDbEngine dbEngine, string mistakeId, string processLogId)
    {
        return ProcessImage(dbEngine, mistakeId, processLogId,
            EnumImageAction.Erase, bytes => TextIn.HandWrittenErase(bytes).Result.Image);
    }

    public static MistakeProcessLogEntity UploadImageLog(StudentDbEngine dbEngine, string mistakeId, string imgBase64)
    {
        return dbEngine.Executor.Execute(con =>
        {
            var mistake = dbEngine.SelectById<MistakeEntity>(mistakeId, con);
            if (mistake == null || mistake.Archived())
            {
                return null;
            }

            var newProcessLog = new MistakeProcessLogEntity
            {
                Id = dbEngine.GenerateUtcTimeId(MistakeProcessLogTable.TableName, MistakeProcessLogTable.Id, con),
                Action = (int)EnumImageAction.Upload,
                Date = DateTime.UtcNow,
                MistakeId = mistakeId,
                Image = ImageTool.FromBase64(imgBase64)
            };
            dbEngine.Insert(newProcessLog, con);
            return newProcessLog;
        });
    }

    public static bool AcceptImage(StudentDbEngine dbEngine, string userId, string studentId, string mistakeId, string processLogId)
    {
        return UpdateLogStatus(dbEngine, mistakeId, processLogId,
            (tran, mistake, processLog) =>
            {
                var input = new InputValues();
                input.AddNull(MistakeProcessLogTable.Comments);
                input.Add(MistakeProcessLogTable.Pass, true);
                var where = new WhereConditions();
                where.Add(MistakeProcessLogTable.Id, processLog.Id);
                dbEngine.Update(MistakeProcessLogTable.TableName, input, where, null, tran);

                // add to library
                var question = new QuestionService(mistake.Subject, mistake.Grade).Add(userId, studentId, processLog);

                // update mistake library id.
                MistakeService.UpdateLibraryId(dbEngine, mistakeId, question.Id, null, tran);
            });
    }

    public static bool DeclineImage(StudentDbEngine dbEngine, string mistakeId, string processLogId)
    {
        return UpdateLogStatus(dbEngine, mistakeId, processLogId,
            (tran, _, processLog) =>
            {
                var input = new InputValues();
                input.Add(MistakeProcessLogTable.Comments, "User Decline");
                var where = new WhereConditions();
                where.Add(MistakeProcessLogTable.Id, processLog.Id);
                dbEngine.Update(MistakeProcessLogTable.TableName, input, where, null, tran);
            });
    }

    #region Private method

    private static bool UpdateLogStatus(StudentDbEngine dbEngine, string mistakeId, string processLogId, 
        Action<IDbTransaction, MistakeEntity, MistakeProcessLogEntity> action)
    {
        if (string.IsNullOrEmpty(mistakeId) || string.IsNullOrEmpty(processLogId))
        {
            return false;
        }

        return dbEngine.Executor.Transaction(tran =>
        {
            var mistake = dbEngine.SelectById<MistakeEntity>(mistakeId, null, tran);
            if(mistake == null)
            {
                return false;
            }

            var processLog = dbEngine.SelectById<MistakeProcessLogEntity>(processLogId, null, tran);
            if(processLog == null || processLog.MistakeId != mistakeId)
            {
                return false;
            }

            action(tran, mistake, processLog);
            return true;
        });
    }

    private static MistakeProcessLogEntity ProcessImage(StudentDbEngine dbEngine, string mistakeId, string processLogId,
        EnumImageAction actionType, Func<byte[], string> action)
    {
        return dbEngine.Executor.Execute(con =>
        {
            var mistake = dbEngine.SelectById<MistakeEntity>(mistakeId, con);
            if (mistake == null || mistake.Archived())
            {
                return null;
            }

            // 如果没有使用以前的处理log，就采用错题原图
            MistakeProcessLogEntity processLog = null;
            if (string.IsNullOrEmpty(processLogId) == false)
            {
                processLog = dbEngine.SelectById<MistakeProcessLogEntity>(processLogId, con);
                if (processLog == null || processLog.MistakeId != mistake.Id)
                {
                    return null;
                }
            }
            var imageResultBase64 = action(processLog == null ? mistake.Source : processLog.Image);

            var newProcessLog = new MistakeProcessLogEntity
            {
                Id = dbEngine.GenerateUtcTimeId(MistakeProcessLogTable.TableName, MistakeProcessLogTable.Id, con),
                Action = (int)actionType,
                Date = DateTime.UtcNow,
                MistakeId = mistakeId,
                Image = ImageTool.FromBase64(imageResultBase64)
            };
            dbEngine.Insert(newProcessLog, con);
            return newProcessLog;
        });
    }

    #endregion
}