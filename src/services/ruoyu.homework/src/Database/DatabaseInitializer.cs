using Ruoyu.Study.Common.Database;

namespace Ruoyu.Study.Homework.Database;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(HomeworkDbContext context, Microsoft.Extensions.Logging.ILoggerFactory loggerFactory)
    {
        await Common.Database.DatabaseInitializer.InitializeAsync(context, loggerFactory, GetTableCreationSql);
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
                    CONSTRAINT PK_homework PRIMARY KEY (id)
                );
                CREATE INDEX IF NOT EXISTS IX_homework_student_id ON homework (student_id);
                CREATE INDEX IF NOT EXISTS IX_homework_student_id_subject_grade_status ON homework (student_id, subject, grade, status);
                CREATE INDEX IF NOT EXISTS IX_homework_status ON homework (status);
                CREATE INDEX IF NOT EXISTS IX_homework_created_at ON homework (created_at);",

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

            _ => null
        };
    }
}
