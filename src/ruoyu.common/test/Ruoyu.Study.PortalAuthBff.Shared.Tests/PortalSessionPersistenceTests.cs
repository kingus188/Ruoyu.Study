using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Protection;
using Ruoyu.Study.PortalAuthBff.Shared.Tests.TestInfrastructure;
using Xunit;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

[CollectionDefinition("Portal PostgreSQL", DisableParallelization = true)]
public sealed class PortalPostgresCollection;

[Collection("Portal PostgreSQL")]
public sealed class PortalSessionPersistenceTests : IAsyncLifetime
{
    private PortalPostgresDatabase _database = null!;
    private const string Migration = "20261020000100_InitialPortalRoots";
    private static readonly string[] AllMigrations = [Migration, "20261020000200_PortalRootOperations", "20261020000300_PortalBrowserBindings", "20261020000400_PortalHandoffs"];
    private static readonly DateTime Created = new(2026, 10, 20, 0, 0, 0, DateTimeKind.Utc);

    public async Task InitializeAsync() => _database = await PortalPostgresDatabase.CreateAsync();
    public async Task DisposeAsync() => await _database.DisposeAsync();

    private static PortalRoot Root() => new()
    {
        Id = RandomNumberGenerator.GetBytes(32), BrowserContextDigest = new byte[32],
        Issuer = "https://SCHEMA-IDENTITY-CANARY", Subject = "SCHEMA-SUBJECT-CANARY",
        OriginalApplication = "USER", AuthenticationEpoch = "epoch-1", CredentialVersion = 1,
        RefreshEnvelope = [1, 42], Status = PortalRootStatus.Active,
        CreatedAt = Created, UpdatedAt = Created, AbsoluteDeadline = Created.AddHours(1)
    };

    private async Task MigrateAsync()
    {
        await using var context = _database.Context();
        await context.Database.MigrateAsync();
    }

    private async Task MigrateInitialAsync()
    {
        await using var context = _database.Context();
        await context.GetService<IMigrator>().MigrateAsync(Migration);
    }

    private async Task InsertAsync(PortalRoot root)
    {
        await using var context = _database.Context();
        context.Roots.Add(root);
        await context.SaveChangesAsync();
    }

    private async Task RejectAsync(Action<PortalRoot> change)
    {
        var root = Root(); change(root);
        var count = await _database.ScalarAsync("SELECT count(*) FROM portal_auth.portal_roots");
        Assert.NotNull(await Record.ExceptionAsync(() => InsertAsync(root)));
        Assert.Equal(count, await _database.ScalarAsync("SELECT count(*) FROM portal_auth.portal_roots"));
    }

    private async Task SentinelsAsync() => await _database.ExecuteAsync("""
        CREATE SCHEMA unrelated;
        CREATE TABLE unrelated.portal_roots(value integer);
        INSERT INTO unrelated.portal_roots VALUES (73);
        CREATE TABLE public.portal_roots(value integer);
        INSERT INTO public.portal_roots VALUES (74);
        CREATE TABLE public."__EFMigrationsHistory"(value integer);
        INSERT INTO public."__EFMigrationsHistory" VALUES (75);
        """);

    private async Task AssertSentinelsAsync()
    {
        Assert.Equal(73, await _database.ScalarAsync("SELECT value FROM unrelated.portal_roots"));
        Assert.Equal(74, await _database.ScalarAsync("SELECT value FROM public.portal_roots"));
        Assert.Equal(75, await _database.ScalarAsync("SELECT value FROM public.\"__EFMigrationsHistory\""));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MigrationRequiresProvisionedDatabaseEvenWithCreateDatabasePermission(bool asynchronous)
    {
        Assert.Equal(true, await _database.ScalarAsync("SELECT rolcreatedb FROM pg_roles WHERE rolname=current_user"));
        var missingName = "portal_auth_test_" + Guid.NewGuid().ToString("N");
        var missingConnection = new NpgsqlConnectionStringBuilder(_database.Connection) { Database = missingName };
        var existsSql = $"SELECT EXISTS (SELECT 1 FROM pg_database WHERE datname='{missingName}')";
        Assert.Equal(false, await _database.ScalarAsync(existsSql));
        try
        {
            await using var context = _database.Context(missingConnection.ConnectionString);
            var failure = asynchronous
                ? await Record.ExceptionAsync(() => context.Database.MigrateAsync())
                : Record.Exception(() => context.Database.Migrate());
            Assert.Equal(false, await _database.ScalarAsync(existsSql));
            var refusal = Assert.IsType<InvalidOperationException>(failure);
            Assert.Equal("Portal persistence requires an already provisioned database.", refusal.Message);
        }
        finally
        {
            // Clean up only this generated test database if a regression accidentally provisions it.
            await _database.ExecuteAsync($"DROP DATABASE IF EXISTS {missingName} WITH (FORCE)");
        }

        await SentinelsAsync();
        await using var provisioned = _database.Context();
        if (asynchronous)
            await provisioned.Database.MigrateAsync();
        else
            provisioned.Database.Migrate();
        await InsertAsync(Root());
        if (asynchronous)
            await provisioned.Database.MigrateAsync();
        else
            provisioned.Database.Migrate();
        Assert.Equal(AllMigrations, await provisioned.Database.GetAppliedMigrationsAsync());
        Assert.Single(await provisioned.Roots.ToListAsync());
        await AssertSentinelsAsync();
    }

    [Fact]
    public async Task ActualMigrationHasExpectedIsolatedSchemaAndNoModelDelta()
    {
        await SentinelsAsync();
        await MigrateAsync();
        await using var context = _database.Context();
        Assert.False(context.Database.HasPendingModelChanges());
        Assert.Equal(AllMigrations, await context.Database.GetAppliedMigrationsAsync());
        Assert.Equal(6L, await _database.ScalarAsync("SELECT count(*) FROM information_schema.tables WHERE table_schema='portal_auth'"));
        Assert.Equal(12L, await _database.ScalarAsync("SELECT count(*) FROM information_schema.columns WHERE table_schema='portal_auth' AND table_name='portal_roots'"));
        Assert.Equal(7L, await _database.ScalarAsync("SELECT count(*) FROM information_schema.columns WHERE table_schema='portal_auth' AND table_name='portal_roots' AND data_type='bytea'"));
        Assert.Equal(3L, await _database.ScalarAsync("SELECT count(*) FROM information_schema.columns WHERE table_schema='portal_auth' AND table_name='portal_roots' AND data_type='timestamp with time zone'"));
        Assert.Equal(11L, await _database.ScalarAsync("SELECT count(*) FROM pg_constraint WHERE conrelid='portal_auth.portal_roots'::regclass AND contype='c'"));
        Assert.Equal(3L, await _database.ScalarAsync("SELECT count(*) FROM pg_indexes WHERE schemaname='portal_auth' AND tablename='portal_roots'"));
        Assert.Equal(1L, await _database.ScalarAsync("SELECT count(*) FROM pg_index WHERE indrelid='portal_auth.portal_roots'::regclass AND indisunique"));
        await InsertAsync(Root());
        await MigrateAsync();
        await using var reader = _database.Context();
        Assert.Single(await reader.Roots.ToListAsync());
        await AssertSentinelsAsync();
    }

    [Fact]
    public async Task ExactIdentityEncodingAndByteBoundsSurviveIndependentReaders()
    {
        await MigrateAsync();
        var values = new[] { "界", "a\0b", " account ", "A", "a", "é", "e\u0301", "x", new string('x', 2047), new string('é', 1024) };
        foreach (var value in values)
        {
            var root = Root(); root.Issuer = root.Subject = root.OriginalApplication = root.AuthenticationEpoch = value;
            await InsertAsync(root);
            await using var reader = _database.Context();
            var saved = await reader.Roots.SingleAsync(r => r.Id == root.Id);
            Assert.True(value == saved.Issuer && value == saved.Subject && value == saved.OriginalApplication && value == saved.AuthenticationEpoch);
        }
        foreach (var field in new[] { "Issuer", "Subject", "OriginalApplication", "AuthenticationEpoch" })
            foreach (var invalid in new[] { "", new string('x', 2049), "\ud800" })
                await RejectAsync(r => typeof(PortalRoot).GetProperty(field)!.SetValue(r, invalid));
        // Both same-account/browser duplicates and ordinally distinct metadata remain representable.
        await InsertAsync(Root()); await InsertAsync(Root());
        await using var context = _database.Context();
        Assert.Equal(values.Length + 2, await context.Roots.CountAsync());
    }

    [Fact]
    public async Task EfShapeConstraintsRejectInvalidRowsWithoutPartialWrites()
    {
        await MigrateAsync();
        foreach (var size in new[] { 31, 33 })
        {
            await RejectAsync(r => r.Id = new byte[size]);
            await RejectAsync(r => r.BrowserContextDigest = new byte[size]);
        }
        foreach (var version in new long[] { 0, -1 }) await RejectAsync(r => r.CredentialVersion = version);
        foreach (var status in new[] { 0, 4, -1 }) await RejectAsync(r => r.Status = (PortalRootStatus)status);
        await RejectAsync(r => r.RefreshEnvelope = null);
        foreach (var size in new[] { 0, 1, 65537 }) await RejectAsync(r => { r.RefreshEnvelope = new byte[size]; if (size > 0) r.RefreshEnvelope[0] = 1; });
        await RejectAsync(r => r.RefreshEnvelope = [2, 0]);
        foreach (var status in new[] { PortalRootStatus.Unusable, PortalRootStatus.Revoked })
        {
            var terminal = Root(); terminal.Status = status; terminal.RefreshEnvelope = null; await InsertAsync(terminal);
        }
        foreach (var size in new[] { 2, 65536 })
        {
            var valid = Root(); valid.CredentialVersion = long.MaxValue; valid.RefreshEnvelope = new byte[size]; valid.RefreshEnvelope[0] = 1;
            await InsertAsync(valid);
        }
        Assert.Equal(4L, await _database.ScalarAsync("SELECT count(*) FROM portal_auth.portal_roots"));
    }

    [Fact]
    public async Task RawSqlCannotBypassPersistedShapeConstraints()
    {
        await MigrateAsync(); await InsertAsync(Root());
        var invalid = new List<string>
        {
            "credential_version=0", "credential_version=-1", "status=4", "refresh_envelope=NULL",
            "refresh_envelope=decode('0200','hex')", "absolute_deadline=created_at", "absolute_deadline=created_at-interval '1 second'",
            "updated_at=created_at-interval '1 second'", "absolute_deadline='infinity'", "created_at='-infinity'", "updated_at='infinity'"
        };
        foreach (var column in new[] { "id", "browser_context_digest" })
            foreach (var size in new[] { 31, 33 }) invalid.Add($"{column}=decode(repeat('00',{size}),'hex')");
        foreach (var column in new[] { "issuer", "subject", "original_application", "authentication_epoch" })
            foreach (var size in new[] { 0, 2049 }) invalid.Add($"{column}=decode(repeat('61',{size}),'hex')");
        foreach (var size in new[] { 1, 65537 }) invalid.Add($"refresh_envelope=decode('01'||repeat('00',{size - 1}),'hex')");
        foreach (var assignment in invalid)
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => _database.ExecuteAsync($"UPDATE portal_auth.portal_roots SET {assignment}"));
            Assert.Equal("23514", error.SqlState);
        }
        Assert.Equal(1L, await _database.ScalarAsync("SELECT count(*) FROM portal_auth.portal_roots"));
        foreach (var size in new[] { 1, 2047, 2048 })
            await _database.ExecuteAsync($"UPDATE portal_auth.portal_roots SET subject=decode(repeat('61',{size}),'hex')");
    }

    [Fact]
    public async Task TimestampsAreFiniteUtcAndTruncatedWithoutExtendingDeadline()
    {
        await MigrateAsync();
        var root = Root(); root.CreatedAt = Created.AddTicks(9); root.UpdatedAt = Created.AddTicks(19); root.AbsoluteDeadline = Created.AddHours(1).AddTicks(9);
        await InsertAsync(root);
        await using var context = _database.Context();
        var saved = await context.Roots.SingleAsync();
        Assert.Equal(Created, saved.CreatedAt);
        Assert.Equal(Created.AddTicks(10), saved.UpdatedAt);
        Assert.Equal(Created.AddHours(1), saved.AbsoluteDeadline);
        Assert.True(saved.AbsoluteDeadline <= root.AbsoluteDeadline);
        Assert.Equal(DateTimeKind.Utc, saved.AbsoluteDeadline.Kind);
        foreach (var field in new[] { "CreatedAt", "AbsoluteDeadline", "UpdatedAt" })
            foreach (var invalid in new[] { DateTime.MinValue, DateTime.MaxValue, DateTime.SpecifyKind(Created, DateTimeKind.Unspecified), DateTime.SpecifyKind(Created, DateTimeKind.Local) })
                await RejectAsync(r => typeof(PortalRoot).GetProperty(field)!.SetValue(r, invalid));
        await RejectAsync(r => r.AbsoluteDeadline = r.CreatedAt);
        await RejectAsync(r => r.AbsoluteDeadline = r.CreatedAt.AddTicks(9));
        await RejectAsync(r => r.AbsoluteDeadline = r.CreatedAt.AddSeconds(-1));
        await RejectAsync(r => r.UpdatedAt = r.CreatedAt.AddSeconds(-1));
    }

    [Fact]
    public async Task ConflictingTableFailsWithoutStampOrRepair()
    {
        await _database.ExecuteAsync("CREATE SCHEMA portal_auth; CREATE TABLE portal_auth.portal_roots(value integer); INSERT INTO portal_auth.portal_roots VALUES (123)");
        Assert.NotNull(await Record.ExceptionAsync(MigrateAsync));
        Assert.Equal(123, await _database.ScalarAsync("SELECT value FROM portal_auth.portal_roots"));
        await using (var reader = _database.Context()) Assert.Empty(await reader.Database.GetAppliedMigrationsAsync());
        // Remove only the test-owned conflicting fixture, then retry the actual migration.
        await _database.ExecuteAsync("DROP TABLE portal_auth.portal_roots");
        await MigrateAsync();
        await using var context = _database.Context();
        Assert.Equal(AllMigrations, await context.Database.GetAppliedMigrationsAsync());
    }

    [Fact]
    public async Task CancelledBlockedDdlRollsBackAndCanBeReapplied()
    {
        // A transaction holding the schema name forces cancellation during actual PostgreSQL DDL.
        await using var blocker = new NpgsqlConnection(_database.Connection); await blocker.OpenAsync();
        await using var transaction = await blocker.BeginTransactionAsync();
        await using (var command = new NpgsqlCommand("CREATE SCHEMA portal_auth", blocker, transaction)) await command.ExecuteNonQueryAsync();
        await using var context = _database.Context();
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        Assert.NotNull(await Record.ExceptionAsync(() => context.Database.MigrateAsync(cancellation.Token)));
        Assert.True(cancellation.IsCancellationRequested);
        await transaction.RollbackAsync();
        Assert.Equal(0L, await _database.ScalarAsync("SELECT count(*) FROM information_schema.tables WHERE table_schema='portal_auth'"));
        await MigrateAsync();
        await using var reader = _database.Context();
        Assert.Equal(AllMigrations, await reader.Database.GetAppliedMigrationsAsync());
    }

    [Fact]
    public async Task DeniedDdlDoesNotStampOrCreatePartialObjects()
    {
        var role = "portal_test_" + Guid.NewGuid().ToString("N");
        // SET ROLE uses a test-only role, avoiding a stored password or a second credential.
        await _database.ExecuteAsync($"CREATE ROLE {role} NOLOGIN");
        try
        {
            await using var connection = new NpgsqlConnection(_database.Connection); await connection.OpenAsync();
            await using (var command = new NpgsqlCommand($"SET ROLE {role}", connection)) await command.ExecuteNonQueryAsync();
            await using var context = new PortalSessionDbContext(new DbContextOptionsBuilder<PortalSessionDbContext>().UseNpgsql(connection).Options);
            Assert.NotNull(await Record.ExceptionAsync(() => context.Database.MigrateAsync()));
            Assert.Equal(0L, await _database.ScalarAsync("SELECT count(*) FROM information_schema.tables WHERE table_schema='portal_auth'"));
            await MigrateAsync();
            await using var reader = _database.Context();
            Assert.Equal(AllMigrations, await reader.Database.GetAppliedMigrationsAsync());
        }
        finally { await _database.ExecuteAsync($"DROP ROLE {role}"); }
    }

    [Fact]
    public async Task DowngradeOnlyDropsEmptyOwnedTableAndPopulatedRefusalPreservesHistory()
    {
        await SentinelsAsync(); await MigrateInitialAsync();
        await using (var context = _database.Context()) await context.GetService<IMigrator>().MigrateAsync("0");
        Assert.Equal(1L, await _database.ScalarAsync("SELECT count(*) FROM information_schema.tables WHERE table_schema='portal_auth'"));
        await AssertSentinelsAsync(); await MigrateInitialAsync();
        var root = Root(); await InsertAsync(root);
        await using (var context = _database.Context())
            Assert.NotNull(await Record.ExceptionAsync(() => context.GetService<IMigrator>().MigrateAsync("0")));
        await using var reader = _database.Context();
        var saved = await reader.Roots.SingleAsync();
        Assert.True(root.Id.SequenceEqual(saved.Id) && root.RefreshEnvelope!.SequenceEqual(saved.RefreshEnvelope!));
        Assert.Equal(new[] { Migration }, await reader.Database.GetAppliedMigrationsAsync());
        await AssertSentinelsAsync();
    }

    private static PortalPayloadContext PayloadContext(PortalRoot root) => new()
    {
        Purpose = PortalPayloadPurpose.RootRefresh, RootId = Convert.ToHexString(root.Id).ToLowerInvariant(),
        Issuer = root.Issuer, Subject = root.Subject, OriginalApplication = root.OriginalApplication,
        AuthenticationEpoch = root.AuthenticationEpoch, CredentialVersion = root.CredentialVersion
    };

    internal static async Task<string> DockerAsync(params string[] args)
    {
        var start = new ProcessStartInfo("docker") { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync(); await error;
        Assert.Equal(0, process.ExitCode);
        return await output;
    }

    [Fact]
    public async Task RealProtectedRowsSurviveDatabaseRestartAndRejectCopiedCiphertext()
    {
        await MigrateAsync();
        var directory = Path.Combine(Path.GetTempPath(), "portal-schema-key-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            using (var owner = new ServiceCollection().AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(directory)).Services.BuildServiceProvider())
                owner.GetRequiredService<IKeyManager>().CreateNewKey(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
            var root = Root(); root.Subject = " SCHEMA-IDENTITY-CANARY-界\0é ";
            var plaintext = Encoding.UTF8.GetBytes("SCHEMA-PLAINTEXT-CANARY");
            Assert.True(PortalPayloadProtector.TryCreate(directory, out var writer));
            using (writer)
            {
                Assert.True(writer!.TryProtect(PayloadContext(root), plaintext, out var envelope)); root.RefreshEnvelope = envelope;
            }
            await InsertAsync(root);
            var container = Environment.GetEnvironmentVariable("PORTAL_AUTH_TEST_CONTAINER");
            Assert.True(!string.IsNullOrEmpty(container), "Restart acceptance requires the owned PORTAL_AUTH_TEST_CONTAINER.");
            using var metadata = JsonDocument.Parse(await DockerAsync("inspect", container!));
            var info = metadata.RootElement[0];
            Assert.Equal("true", info.GetProperty("Config").GetProperty("Labels").GetProperty("ruoyu.portal-auth-tests").GetString());
            var binding = info.GetProperty("NetworkSettings").GetProperty("Ports").GetProperty("5432/tcp")[0];
            var configured = new NpgsqlConnectionStringBuilder(_database.Connection);
            Assert.Equal("127.0.0.1", binding.GetProperty("HostIp").GetString());
            Assert.Equal("127.0.0.1", configured.Host);
            Assert.Equal(configured.Port.ToString(), binding.GetProperty("HostPort").GetString());
            Assert.StartsWith("sha256:", info.GetProperty("Image").GetString());
            var previousStart = await _database.ScalarAsync("SELECT pg_postmaster_start_time()");
            await DockerAsync("exec", "-u", "postgres", container!, "pg_ctl", "-D", "/var/lib/postgresql/data", "-m", "fast", "-w", "restart");
            var ready = false;
            for (var attempt = 0; attempt < 60 && !ready; attempt++)
            {
                try { ready = Equals(1, await _database.ScalarAsync("SELECT 1")); }
                catch (NpgsqlException) { await Task.Delay(250); }
            }
            Assert.True(ready);
            Assert.NotEqual(previousStart, await _database.ScalarAsync("SELECT pg_postmaster_start_time()"));
            await using var reader = _database.Context();
            var saved = await reader.Roots.SingleAsync();
            Assert.True(root.RefreshEnvelope!.SequenceEqual(saved.RefreshEnvelope!));
            Assert.True(root.Subject == saved.Subject && root.Issuer == saved.Issuer);
            Assert.True(PortalPayloadProtector.TryCreate(directory, out var protector));
            using (protector)
            {
                Assert.True(protector!.TryUnprotect(PayloadContext(saved), saved.RefreshEnvelope, out var restored));
                Assert.True(plaintext.SequenceEqual(restored!));
                foreach (var field in new[] { "root", "account", "version" })
                {
                    var copy = Root(); copy.RefreshEnvelope = saved.RefreshEnvelope;
                    copy.Issuer = saved.Issuer; copy.Subject = saved.Subject;
                    if (field != "root") copy.Id = saved.Id.ToArray();
                    if (field == "account") copy.Subject += "changed";
                    if (field == "version") copy.CredentialVersion++;
                    if (field == "root") await InsertAsync(copy);
                    else
                    {
                        saved.Subject = copy.Subject;
                        saved.CredentialVersion = copy.CredentialVersion;
                        await reader.SaveChangesAsync();
                    }
                    await using var independent = _database.Context();
                    var copiedRow = await independent.Roots.SingleAsync(r => r.Id == copy.Id);
                    Assert.False(protector.TryUnprotect(PayloadContext(copiedRow), copiedRow.RefreshEnvelope, out var result));
                    Assert.Null(result);
                    saved.Subject = root.Subject;
                    saved.CredentialVersion = root.CredentialVersion;
                    await reader.SaveChangesAsync();
                }
            }
            Assert.Equal("PortalRoot", saved.ToString());
            Assert.Equal("PortalPostgresDatabase", _database.ToString());
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact]
    public async Task DiagnosticsDoNotExposeStoredValuesOrConnection()
    {
        await MigrateAsync();
        var messages = new List<string>();
        await using var context = new PortalSessionDbContext(new DbContextOptionsBuilder<PortalSessionDbContext>()
            .UseNpgsql(_database.Connection).LogTo(messages.Add).Options);
        var root = Root();
        context.Roots.Add(root); await context.SaveChangesAsync();
        root.RefreshEnvelope = null;
        Assert.NotNull(await Record.ExceptionAsync(() => context.SaveChangesAsync()));
        var text = string.Join("\n", messages);
        foreach (var canary in new[] { root.Issuer, root.Subject, Convert.ToHexString(root.Id), Convert.ToBase64String(root.Id), _database.Connection })
            Assert.False(text.Contains(canary, StringComparison.Ordinal));
        Assert.Equal("PortalRoot", root.ToString());
    }

    [Fact]
    public async Task DependentForeignKeyPreventsEmptyRootTableDrop()
    {
        await MigrateInitialAsync();
        await _database.ExecuteAsync("CREATE TABLE portal_auth.test_future_operation(root_id bytea REFERENCES portal_auth.portal_roots(id))");
        await using (var context = _database.Context())
            Assert.NotNull(await Record.ExceptionAsync(() => context.GetService<IMigrator>().MigrateAsync("0")));
        await using var reader = _database.Context();
        Assert.Equal(new[] { Migration }, await reader.Database.GetAppliedMigrationsAsync());
        Assert.Empty(await reader.Roots.ToListAsync());
    }

    [Fact]
    public void MissingExplicitProviderIsRejected()
    {
        using var context = new PortalSessionDbContext(new DbContextOptionsBuilder<PortalSessionDbContext>().Options);
        Assert.Throws<InvalidOperationException>(() => context.Model);
    }
}
