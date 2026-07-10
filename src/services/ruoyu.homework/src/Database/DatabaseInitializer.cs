using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Common.Database;

namespace Ruoyu.Study.Homework.Database;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(HomeworkDbContext context, Microsoft.Extensions.Logging.ILoggerFactory loggerFactory)
    {
        await Common.Database.DatabaseInitializer.InitializeAsync(context, loggerFactory, GetTableCreationSql);
        await EnsureHomeworkColumnsAsync(context, loggerFactory);
    }

    private static async Task EnsureHomeworkColumnsAsync(
        HomeworkDbContext context, Microsoft.Extensions.Logging.ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("DatabaseInitializer");
        var isPostgreSql = context.Database.ProviderName == "Npgsql.EntityFrameworkCore.PostgreSQL";

        if (!isPostgreSql) return; // SQLite uses EnsureCreated which auto-includes all columns

        var columns = new (string Name, string Definition)[]
        {
            ("homework_type", "VARCHAR(30) NOT NULL DEFAULT 'Normal'"),
            ("period_mode", "VARCHAR(30) NULL"),
            ("period_days", "INT NULL"),
            ("window_days", "INT NULL"),
            ("start_date", "DATE NULL"),
            ("scoring_model", "VARCHAR(30) NOT NULL DEFAULT 'completion_rate'"),
            ("teacher_id", "UUID NULL"),
        };

        foreach (var (name, definition) in columns)
        {
            await context.Database.OpenConnectionAsync();
            try
            {
                await using var cmd = context.Database.GetDbConnection().CreateCommand();
                cmd.CommandText = @"
                    SELECT EXISTS (
                        SELECT 1 FROM information_schema.columns
                        WHERE table_schema = 'public'
                        AND table_name = 'homework'
                        AND column_name = @columnName
                    )";
                var param = cmd.CreateParameter();
                param.ParameterName = "@columnName";
                param.Value = name;
                cmd.Parameters.Add(param);

                var exists = (bool)(await cmd.ExecuteScalarAsync())!;
                if (!exists)
                {
                    await using var alterCmd = context.Database.GetDbConnection().CreateCommand();
                    alterCmd.CommandText = $"ALTER TABLE homework ADD COLUMN {name} {definition}";
                    await alterCmd.ExecuteNonQueryAsync();
                    logger.LogInformation("Added column {Column} to homework table", name);
                }
            }
            finally
            {
                await context.Database.CloseConnectionAsync();
            }
        }
    }

    private static string? GetTableCreationSql(string tableName)
    {
        return tableName switch
        {
            "homework" => @"
                CREATE TABLE IF NOT EXISTS homework (
                    id uuid NOT NULL,
                    student_id character varying(36) NOT NULL,
                    subject integer NOT NULL,
                    grade integer NOT NULL,
                    title character varying(200) NULL,
                    status integer NOT NULL,
                    deadline timestamp with time zone NULL,
                    created_at timestamp with time zone NOT NULL,
                    updated_at timestamp with time zone NULL,
                    homework_type character varying(30) NOT NULL DEFAULT 'Normal',
                    period_mode character varying(30) NULL,
                    period_days integer NULL,
                    window_days integer NULL,
                    start_date date NULL,
                    scoring_model character varying(30) NOT NULL DEFAULT 'completion_rate',
                    teacher_id uuid NULL,
                    CONSTRAINT PK_homework PRIMARY KEY (id)
                );
                CREATE INDEX IF NOT EXISTS IX_homework_student_id ON homework (student_id);
                CREATE INDEX IF NOT EXISTS IX_homework_student_id_subject_grade_status ON homework (student_id, subject, grade, status);
                CREATE INDEX IF NOT EXISTS IX_homework_status ON homework (status);
                CREATE INDEX IF NOT EXISTS IX_homework_created_at ON homework (created_at);
                CREATE INDEX IF NOT EXISTS IX_homework_homework_type ON homework (homework_type);
                CREATE INDEX IF NOT EXISTS IX_homework_teacher_id ON homework (teacher_id);",

            "homework_detail" => @"
                CREATE TABLE IF NOT EXISTS homework_detail (
                    id uuid NOT NULL,
                    homework_id uuid NOT NULL,
                    image_paths text NOT NULL DEFAULT '[]',
                    comments text NULL,
                    CONSTRAINT PK_homework_detail PRIMARY KEY (id),
                    CONSTRAINT FK_homework_detail_homework_homework_id 
                        FOREIGN KEY (homework_id) REFERENCES homework(id) ON DELETE CASCADE
                );
                CREATE INDEX IF NOT EXISTS IX_homework_detail_homework_id ON homework_detail (homework_id);",

            "homework_process_log" => @"
                CREATE TABLE IF NOT EXISTS homework_process_log (
                    id uuid NOT NULL,
                    homework_id uuid NOT NULL,
                    action integer NOT NULL,
                    details text NULL,
                    created_at timestamp with time zone NOT NULL,
                    CONSTRAINT PK_homework_process_log PRIMARY KEY (id),
                    CONSTRAINT FK_homework_process_log_homework_homework_id
                        FOREIGN KEY (homework_id) REFERENCES homework(id) ON DELETE CASCADE
                );
                CREATE INDEX IF NOT EXISTS IX_homework_process_log_homework_id_created_at ON homework_process_log (homework_id, created_at);
                CREATE INDEX IF NOT EXISTS IX_homework_process_log_created_at ON homework_process_log (created_at);",

            "homework_daily_submission" => @"
                CREATE TABLE IF NOT EXISTS homework_daily_submission (
                    id uuid NOT NULL,
                    homework_id uuid NOT NULL,
                    student_id uuid NOT NULL,
                    sub_date date NOT NULL,
                    image_paths jsonb NOT NULL DEFAULT '[]',
                    status character varying(20) NOT NULL DEFAULT 'submitted',
                    score real NULL,
                    penalty real NOT NULL DEFAULT 0,
                    submitted_at timestamp with time zone NULL,
                    reviewed_by uuid NULL,
                    reviewed_at timestamp with time zone NULL,
                    created_at timestamp with time zone NOT NULL DEFAULT now(),
                    CONSTRAINT PK_homework_daily_submission PRIMARY KEY (id),
                    CONSTRAINT FK_homework_daily_submission_homework
                        FOREIGN KEY (homework_id) REFERENCES homework(id) ON DELETE CASCADE,
                    CONSTRAINT UQ_hds_homework_student_date
                        UNIQUE (homework_id, student_id, sub_date)
                );
                CREATE INDEX IF NOT EXISTS idx_hds_calendar
                    ON homework_daily_submission (homework_id, student_id, sub_date);",

            _ => null
        };
    }
}
