using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Ruoyu.Study.Common.Database;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync<TDbContext>(
        TDbContext context,
        ILogger logger,
        Func<string, string?>? getTableCreationSql = null)
        where TDbContext : DbContext
    {
        var pendingMigrations = (await context.Database.GetPendingMigrationsAsync()).ToList();

        if (!pendingMigrations.Any())
        {
            logger.LogInformation("数据库已是最新状态，无需迁移");
            if (getTableCreationSql != null)
            {
                await EnsureSchemaIntegrityAsync(context, logger, getTableCreationSql);
            }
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
                if (getTableCreationSql != null)
                {
                    await EnsureSchemaIntegrityAsync(context, logger, getTableCreationSql);
                }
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

    private static async Task StampMigrationsAsync<TDbContext>(
        TDbContext context, List<string> pendingMigrations, ILogger logger)
        where TDbContext : DbContext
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

    private static async Task EnsureSchemaIntegrityAsync<TDbContext>(
        TDbContext context, ILogger logger, Func<string, string?> getTableCreationSql)
        where TDbContext : DbContext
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
            var sql = getTableCreationSql(tableName);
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
}
