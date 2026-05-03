using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Ruoyu.Study.Student.Database;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(StudentDbContext context, ILogger logger)
    {
        var pendingMigrations = (await context.Database.GetPendingMigrationsAsync()).ToList();

        if (!pendingMigrations.Any())
        {
            logger.LogInformation("数据库已是最新状态，无需迁移");
            await EnsureSchemaIntegrityAsync(context, logger);
            return;
        }

        var canConnect = await context.Database.CanConnectAsync();
        if (!canConnect)
        {
            logger.LogInformation("数据库不存在，将通过迁移自动创建");
            await context.Database.MigrateAsync();
            logger.LogInformation("数据库创建并迁移完成");
            return;
        }

        var appliedMigrations = (await context.Database.GetAppliedMigrationsAsync()).ToList();

        if (appliedMigrations.Count == 0)
        {
            logger.LogInformation("检测到遗留数据库（由 EnsureCreated 创建），正在迁移到 Migrations 模式");

            try
            {
                await context.Database.MigrateAsync();
                logger.LogInformation("遗留数据库迁移完成");
            }
            catch (PostgresException ex) when (ex.SqlState == "42P07")
            {
                logger.LogWarning("遗留数据库中已存在部分表，切换到兼容模式");
                await StampMigrationsAsync(context, pendingMigrations, logger);
                await EnsureSchemaIntegrityAsync(context, logger);
            }
        }
        else
        {
            logger.LogInformation("发现 {Count} 个待应用的数据库迁移：{Migrations}",
                pendingMigrations.Count, string.Join(", ", pendingMigrations));
            await context.Database.MigrateAsync();
            logger.LogInformation("数据库迁移完成");
        }
    }

    private static async Task StampMigrationsAsync(
        StudentDbContext context, List<string> pendingMigrations, ILogger logger)
    {
        await context.Database.OpenConnectionAsync();
        try
        {
            await using var cmd = context.Database.GetDbConnection().CreateCommand();
            cmd.CommandText = @"
                CREATE TABLE IF NOT EXISTS ""__EFMigrationsHistory"" (
                    ""MigrationId"" character varying(150) NOT NULL,
                    ""ProductVersion"" character varying(32) NOT NULL,
                    CONSTRAINT ""PK___EFMigrationsHistory"" PRIMARY KEY (""MigrationId"")
                )";
            await cmd.ExecuteNonQueryAsync();

            var productVersion = typeof(DbContext).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
                .InformationalVersion ?? "8.0.4";

            foreach (var migration in pendingMigrations)
            {
                await using var insertCmd = context.Database.GetDbConnection().CreateCommand();
                insertCmd.CommandText = @"
                    INSERT INTO ""__EFMigrationsHistory"" (""MigrationId"", ""ProductVersion"")
                    VALUES (@MigrationId, @ProductVersion)";

                var migrationIdParam = insertCmd.CreateParameter();
                migrationIdParam.ParameterName = "@MigrationId";
                migrationIdParam.Value = migration;
                insertCmd.Parameters.Add(migrationIdParam);

                var versionParam = insertCmd.CreateParameter();
                versionParam.ParameterName = "@ProductVersion";
                versionParam.Value = productVersion;
                insertCmd.Parameters.Add(versionParam);

                await insertCmd.ExecuteNonQueryAsync();
            }

            logger.LogInformation("遗留数据库已标记所有迁移为已应用");
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    private static async Task EnsureSchemaIntegrityAsync(StudentDbContext context, ILogger logger)
    {
        var entityTypes = context.Model.GetEntityTypes();
        var missingTables = new List<string>();

        await context.Database.OpenConnectionAsync();
        try
        {
            foreach (var entityType in entityTypes)
            {
                var tableName = entityType.GetTableName();
                if (string.IsNullOrEmpty(tableName)) continue;

                await using var cmd = context.Database.GetDbConnection().CreateCommand();
                cmd.CommandText = @"
                    SELECT EXISTS (
                        SELECT FROM information_schema.tables 
                        WHERE table_schema = 'public' 
                        AND table_name = @tableName
                    )";
                var param = cmd.CreateParameter();
                param.ParameterName = "@tableName";
                param.Value = tableName;
                cmd.Parameters.Add(param);

                var exists = (bool)(await cmd.ExecuteScalarAsync())!;
                if (!exists)
                {
                    missingTables.Add(tableName);
                }
            }
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }

        if (!missingTables.Any())
        {
            return;
        }

        logger.LogWarning("检测到缺失的数据库表：{Tables}，正在自动修复", string.Join(", ", missingTables));

        foreach (var tableName in missingTables)
        {
            var sql = GetTableCreationSql(tableName);
            if (sql != null)
            {
                await context.Database.ExecuteSqlRawAsync(sql);
                logger.LogInformation("已创建缺失的表：{Table}", tableName);
            }
            else
            {
                logger.LogError("无法自动创建表 {Table}：缺少建表SQL定义，请手动创建", tableName);
            }
        }
    }

    private static string? GetTableCreationSql(string tableName)
    {
        return tableName switch
        {
            "student_profile" => @"
                CREATE TABLE IF NOT EXISTS student_profile (
                    id uuid NOT NULL,
                    name character varying(100) NOT NULL,
                    grade integer NOT NULL,
                    created_at timestamp with time zone NOT NULL,
                    updated_at timestamp with time zone NOT NULL,
                    CONSTRAINT PK_student_profile PRIMARY KEY (id)
                );
                CREATE INDEX IF NOT EXISTS IX_student_profile_name ON student_profile (name);",

            "check_in" => @"
                CREATE TABLE IF NOT EXISTS check_in (
                    id uuid NOT NULL,
                    student_id character varying(36) NOT NULL,
                    date character varying(10) NOT NULL,
                    is_completed boolean NOT NULL,
                    created_at timestamp with time zone NOT NULL,
                    CONSTRAINT PK_check_in PRIMARY KEY (id)
                );
                CREATE UNIQUE INDEX IF NOT EXISTS IX_check_in_student_id_date ON check_in (student_id, date);",

            "check_in_item" => @"
                CREATE TABLE IF NOT EXISTS check_in_item (
                    id uuid NOT NULL,
                    check_in_id uuid NOT NULL,
                    type integer NOT NULL,
                    is_completed boolean NOT NULL,
                    completed_at timestamp with time zone NULL,
                    CONSTRAINT PK_check_in_item PRIMARY KEY (id),
                    CONSTRAINT FK_check_in_item_check_in_check_in_id 
                        FOREIGN KEY (check_in_id) REFERENCES check_in(id) ON DELETE CASCADE
                );
                CREATE INDEX IF NOT EXISTS IX_check_in_item_check_in_id ON check_in_item (check_in_id);",

            "student_user_mapping" => @"
                CREATE TABLE IF NOT EXISTS student_user_mapping (
                    student_id uuid NOT NULL,
                    user_id character varying(36) NOT NULL,
                    CONSTRAINT PK_student_user_mapping PRIMARY KEY (student_id, user_id),
                    CONSTRAINT FK_student_user_mapping_student_profile_student_id 
                        FOREIGN KEY (student_id) REFERENCES student_profile(id) ON DELETE CASCADE
                );
                CREATE INDEX IF NOT EXISTS IX_student_user_mapping_user_id ON student_user_mapping (user_id);",

            "student_open_subjects" => @"
                CREATE TABLE IF NOT EXISTS student_open_subjects (
                    id uuid NOT NULL,
                    student_id uuid NOT NULL,
                    subject integer NOT NULL,
                    open_start_date date NOT NULL,
                    open_end_date date NULL,
                    created_at timestamp with time zone NOT NULL,
                    updated_at timestamp with time zone NOT NULL,
                    CONSTRAINT PK_student_open_subjects PRIMARY KEY (id),
                    CONSTRAINT FK_student_open_subjects_student_profile_student_id 
                        FOREIGN KEY (student_id) REFERENCES student_profile(id) ON DELETE CASCADE
                );
                CREATE UNIQUE INDEX IF NOT EXISTS IX_student_open_subjects_student_id_subject 
                    ON student_open_subjects (student_id, subject);
                CREATE INDEX IF NOT EXISTS IX_student_open_subjects_student_id_open_start_date_open_end_date 
                    ON student_open_subjects (student_id, open_start_date, open_end_date);",

            "image_upload_record" => @"
                CREATE TABLE IF NOT EXISTS image_upload_record (
                    id uuid NOT NULL,
                    student_id character varying(36) NOT NULL,
                    status integer NOT NULL,
                    image_paths text NOT NULL DEFAULT '[]',
                    comments text NULL,
                    created_at timestamp with time zone NOT NULL,
                    updated_at timestamp with time zone NULL,
                    CONSTRAINT PK_image_upload_record PRIMARY KEY (id)
                );
                CREATE INDEX IF NOT EXISTS IX_image_upload_record_student_id ON image_upload_record (student_id);
                CREATE INDEX IF NOT EXISTS IX_image_upload_record_student_id_status ON image_upload_record (student_id, status);",

            "image_fingerprint" => @"
                CREATE TABLE IF NOT EXISTS image_fingerprint (
                    id uuid NOT NULL,
                    hash character varying(64) NOT NULL,
                    student_id character varying(36) NOT NULL,
                    upload_record_id uuid NOT NULL,
                    image_index integer NOT NULL,
                    oss_path text NOT NULL,
                    created_at timestamp with time zone NOT NULL,
                    CONSTRAINT PK_image_fingerprint PRIMARY KEY (id),
                    CONSTRAINT FK_image_fingerprint_image_upload_record_upload_record_id 
                        FOREIGN KEY (upload_record_id) REFERENCES image_upload_record(id) ON DELETE CASCADE
                );
                CREATE INDEX IF NOT EXISTS IX_image_fingerprint_hash_student_id ON image_fingerprint (hash, student_id);
                CREATE INDEX IF NOT EXISTS IX_image_fingerprint_upload_record_id ON image_fingerprint (upload_record_id);",

            _ => null
        };
    }
}
