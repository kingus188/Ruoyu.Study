using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using Ruoyu.Study.Common.Database;
using Ruoyu.Study.Student.Database;
using Xunit;
using DatabaseInitializer = Ruoyu.Study.Student.Database.DatabaseInitializer;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>StorageReferences is retired (ADR-0030 step 4): its snapshot table is dropped.</summary>
[Collection(FreeReviewCollection.Name)]
public sealed class StorageReferenceRemovalPostgresTests
{
    private const string Previous = "20261107000000_AddLoginQuotes";
    private const string Current = "20261107010000_DropStorageReferenceSnapshots";
    private const string TableExists = "SELECT (to_regclass('public.storage_reference_snapshot') IS NOT NULL)::text";
    private const string Insert = """
        INSERT INTO storage_reference_snapshot (snapshot_id,requester,provider,version,created_at,expires_at,coverage,keys,entry_count,sha256)
        VALUES (gen_random_uuid(),'ruoyu.admin.storage-audit','student','storage-references-v1',now(),now()+interval '1 hour','current','[]'::jsonb,0,'x')
        """;

    [Fact]
    public async Task MigrationDropsANonEmptyTable_AndDownRecreatesIt()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync(migrate: false);
        await using (var context = fixture.Context()) await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        await fixture.ExecuteAsync(Insert);

        await using (var context = fixture.Context()) await context.Database.MigrateAsync();
        Assert.Equal("false", await fixture.ScalarAsync(TableExists));
        Assert.Equal("0", await fixture.ScalarAsync("SELECT count(*) FROM pg_proc WHERE proname='guard_storage_reference_snapshot'"));

        await using (var context = fixture.Context()) await context.Database.GetService<IMigrator>().MigrateAsync(Previous);
        Assert.Equal("true", await fixture.ScalarAsync(TableExists));
        Assert.Equal("0", await fixture.ScalarAsync("SELECT count(*) FROM storage_reference_snapshot"));
    }

    [Fact]
    public async Task StartupDropsTheTable_WhenHistoryIsStampedButTheTableRemains()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        await fixture.ExecuteAsync(RetiredStorageReferenceSchema.Sql);
        await fixture.ExecuteAsync(Insert);
        Assert.Equal("1", await fixture.ScalarAsync($"SELECT count(*) FROM \"__EFMigrationsHistory\" WHERE \"MigrationId\"='{Current}'"));

        await using (var context = fixture.Context())
        {
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
            await DatabaseInitializer.InitializeAsync(context, NullLoggerFactory.Instance);
        }

        Assert.Equal("false", await fixture.ScalarAsync(TableExists));
    }
}
