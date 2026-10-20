using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Operations;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Protection;
using Ruoyu.Study.PortalAuthBff.Shared.Tests.TestInfrastructure;
using Xunit;
using Operations = Ruoyu.Study.PortalAuthBff.Shared.Sessions.Operations.PortalRootOperations;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

[Collection("Portal PostgreSQL")]
public sealed class PortalRootOperationsTests : IAsyncLifetime
{
    private PortalPostgresDatabase _database = null!;
    private PortalPayloadProtector _protector = null!;
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "portal-operations-" + Guid.NewGuid().ToString("N"));
    private static readonly byte[] Original = Encoding.UTF8.GetBytes("OPERATION-REFRESH-CANARY");
    private static readonly byte[] Replacement = Encoding.UTF8.GetBytes("REPLACEMENT-REFRESH-CANARY");
    private const string Initial = "20261020000100_InitialPortalRoots";
    private const string Latest = "20261020000200_PortalRootOperations";

    public async Task InitializeAsync()
    {
        _database = await PortalPostgresDatabase.CreateAsync();
        Directory.CreateDirectory(_directory);
        using var owner = new ServiceCollection().AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(_directory)).Services.BuildServiceProvider();
        owner.GetRequiredService<IKeyManager>().CreateNewKey(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        Assert.True(PortalPayloadProtector.TryCreate(_directory, out var protector)); _protector = protector!;
    }
    public async Task DisposeAsync() { _protector.Dispose(); Directory.Delete(_directory, true); await _database.DisposeAsync(); }
    private Operations Service(IInterceptor? interceptor = null, PortalPayloadProtector? protector = null)
    {
        var options = new DbContextOptionsBuilder<PortalSessionDbContext>().UseNpgsql(_database.Connection);
        if (interceptor is not null) options.AddInterceptors(interceptor);
        return new Operations(options.Options, protector ?? _protector);
    }
    private async Task<PortalRoot> SeedAsync(bool migrate = true, Action<PortalRoot>? change = null)
    {
        await using var db = _database.Context();
        if (migrate) await db.Database.MigrateAsync();
        var now = DateTime.UtcNow;
        var root = new PortalRoot
        {
            Id = RandomNumberGenerator.GetBytes(32), BrowserContextDigest = RandomNumberGenerator.GetBytes(32),
            Issuer = " OPERATION-ISSUER-界\0é ", Subject = "OPERATION-SUBJECT-界\0e\u0301", OriginalApplication = "USER",
            AuthenticationEpoch = "epoch-界\0", CredentialVersion = 1, Status = PortalRootStatus.Active,
            CreatedAt = now.AddMinutes(-1), UpdatedAt = now.AddMinutes(-1), AbsoluteDeadline = now.AddMinutes(10)
        };
        change?.Invoke(root);
        Assert.True(_protector.TryProtect(Context(root), Original, out var envelope)); root.RefreshEnvelope = envelope;
        db.Roots.Add(root); await db.SaveChangesAsync();
        return await db.Roots.AsNoTracking().SingleAsync(r => r.Id == root.Id);
    }
    private static PortalPayloadContext Context(PortalRoot root) => new()
    { Purpose = PortalPayloadPurpose.RootRefresh, RootId = Convert.ToHexString(root.Id).ToLowerInvariant(), Issuer = root.Issuer, Subject = root.Subject, OriginalApplication = root.OriginalApplication, AuthenticationEpoch = root.AuthenticationEpoch, CredentialVersion = root.CredentialVersion };
    private Task<PortalOperationResult> AcquireAsync(PortalRoot root, string target = "USER", Operations? service = null, CancellationToken token = default)
        => (service ?? Service()).AcquireAsync(root.Id, root.Issuer, root.Subject, root.AuthenticationEpoch, target, token);
    private async Task<PortalOperationReceipt> SentAsync(PortalRoot root, string target = "USER")
    {
        var acquired = await AcquireAsync(root, target); Assert.Equal(PortalOperationOutcome.Success, acquired.Outcome);
        using var sent = await Service().PrepareToSendAsync(acquired.Receipt!);
        Assert.Equal(PortalOperationOutcome.Success, sent.Outcome); Assert.Equal(Original, sent.Refresh);
        return acquired.Receipt!;
    }
    private async Task<PortalRoot> ReadRootAsync(PortalRoot root)
    { await using var db = _database.Context(); return await db.Roots.AsNoTracking().SingleAsync(r => r.Id == root.Id); }
    private async Task ExpireOperationAsync() => await _database.ExecuteAsync("UPDATE portal_auth.portal_root_operations SET created_at=clock_timestamp()-interval '40 seconds', recovery_deadline=clock_timestamp()-interval '10 seconds'");
    private static void Unchanged(PortalRoot before, PortalRoot after)
    { Assert.Equal(before.RefreshEnvelope, after.RefreshEnvelope); Assert.Equal(before.CredentialVersion, after.CredentialVersion); Assert.Equal(before.AuthenticationEpoch, after.AuthenticationEpoch); Assert.Equal(before.AbsoluteDeadline, after.AbsoluteDeadline); }

    [Fact]
    public async Task HostFixtureRejectsWrongPassword()
    {
        var wrong = new NpgsqlConnectionStringBuilder(_database.Connection) { Password = "wrong-fixture-password", Pooling = false, Timeout = 3 };
        Assert.Equal("127.0.0.1", wrong.Host);
        await using var connection = new NpgsqlConnection(wrong.ConnectionString);
        var error = await Assert.ThrowsAsync<PostgresException>(() => connection.OpenAsync());
        Assert.Equal("28P01", error.SqlState);
    }

    [Fact]
    public async Task PopulatedInitialUpgradePreservesBytesAndEnforcesMarkerShapeAndRestrictiveDeletion()
    {
        await using (var db = _database.Context()) await db.GetService<IMigrator>().MigrateAsync(Initial);
        var root = await SeedAsync(false);
        await _database.ExecuteAsync("CREATE TABLE public.operation_sentinel(value int); INSERT INTO public.operation_sentinel VALUES (83)");
        await using (var db = _database.Context())
        {
            await db.Database.MigrateAsync(); await db.Database.MigrateAsync();
            Assert.Equal(new[] { Initial, Latest, "20261020000300_PortalBrowserBindings", "20261020000400_PortalHandoffs" }, await db.Database.GetAppliedMigrationsAsync());
            Assert.False(db.Database.HasPendingModelChanges());
        }
        Unchanged(root, await ReadRootAsync(root));
        var acquired = await AcquireAsync(root); Assert.Equal(PortalOperationOutcome.Success, acquired.Outcome);
        Assert.Equal(8L, await _database.ScalarAsync("SELECT count(*) FROM pg_constraint WHERE conrelid='portal_auth.portal_root_operations'::regclass AND contype='c'"));
        Assert.Equal(10L, await _database.ScalarAsync("SELECT count(*) FROM information_schema.columns WHERE table_schema='portal_auth' AND table_name='portal_root_operations'"));
        Assert.Equal(2L, await _database.ScalarAsync("SELECT count(*) FROM pg_indexes WHERE schemaname='portal_auth' AND tablename='portal_root_operations'"));
        foreach (var assignment in new[] { "root_id=decode('00','hex')", "operation_id=decode('00','hex')", "fence=0", "credential_version=0", "state=8", "target_application=decode('','hex')", "result_version=2", "recovery_deadline='infinity'", "created_at='-infinity'", "updated_at='infinity'", "recovery_deadline=created_at", "recovery_deadline=created_at+interval '61 seconds'", "updated_at=created_at-interval '1 second'" })
            Assert.NotNull(await Record.ExceptionAsync(() => _database.ExecuteAsync($"UPDATE portal_auth.portal_root_operations SET {assignment}")));
        Assert.NotNull(await Record.ExceptionAsync(() => _database.ExecuteAsync("INSERT INTO portal_auth.portal_root_operations SELECT * FROM portal_auth.portal_root_operations")));
        Assert.NotNull(await Record.ExceptionAsync(() => _database.ExecuteAsync("DELETE FROM portal_auth.portal_roots")));
        await using (var db = _database.Context()) Assert.NotNull(await Record.ExceptionAsync(() => db.GetService<IMigrator>().MigrateAsync(Initial)));
        await using (var db = _database.Context()) Assert.Equal(new[] { Initial, Latest }, await db.Database.GetAppliedMigrationsAsync());
        Assert.Equal(83, await _database.ScalarAsync("SELECT value FROM public.operation_sentinel"));
        Assert.Equal(1L, await _database.ScalarAsync("SELECT count(*) FROM portal_auth.portal_root_operations"));
    }

    [Fact]
    public async Task EmptyOperationDowngradeRetainsPopulatedRootAndReapplies()
    {
        var root = await SeedAsync();
        await using (var db = _database.Context()) await db.GetService<IMigrator>().MigrateAsync(Initial);
        Unchanged(root, await ReadRootAsync(root));
        Assert.Equal(PortalOperationOutcome.Unavailable, (await AcquireAsync(root)).Outcome);
        await using (var db = _database.Context()) await db.Database.MigrateAsync();
        Assert.Equal(PortalOperationOutcome.Success, (await AcquireAsync(root)).Outcome);
    }

    [Theory]
    [InlineData("conflict")]
    [InlineData("cancel")]
    [InlineData("denied")]
    public async Task AdditiveMigrationFailureDoesNotStampOrPartiallyMutate(string mode)
    {
        await using (var db = _database.Context()) await db.GetService<IMigrator>().MigrateAsync(Initial);
        var root = await SeedAsync(false);
        if (mode == "conflict")
        {
            await _database.ExecuteAsync("CREATE TABLE portal_auth.portal_root_operations(value int); INSERT INTO portal_auth.portal_root_operations VALUES (93)");
            await using var db = _database.Context(); Assert.NotNull(await Record.ExceptionAsync(() => db.Database.MigrateAsync()));
            Assert.Equal(93, await _database.ScalarAsync("SELECT value FROM portal_auth.portal_root_operations"));
            await _database.ExecuteAsync("DROP TABLE portal_auth.portal_root_operations");
        }
        if (mode == "cancel")
        {
            await using var connection = new NpgsqlConnection(_database.Connection); await connection.OpenAsync();
            await using var tx = await connection.BeginTransactionAsync();
            await using (var cmd = new NpgsqlCommand("LOCK TABLE portal_auth.portal_roots IN ACCESS EXCLUSIVE MODE", connection, tx)) await cmd.ExecuteNonQueryAsync();
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            await using var db = _database.Context(); Assert.NotNull(await Record.ExceptionAsync(() => db.Database.MigrateAsync(stop.Token)));
            Assert.True(stop.IsCancellationRequested); await tx.RollbackAsync();
        }
        if (mode == "denied")
        {
            var role = "portal_test_" + Guid.NewGuid().ToString("N");
            await _database.ExecuteAsync($"CREATE ROLE {role} NOLOGIN; GRANT USAGE ON SCHEMA portal_auth TO {role}; GRANT SELECT,INSERT,DELETE ON portal_auth.\"__EFMigrationsHistory\" TO {role}");
            try
            {
                await using var connection = new NpgsqlConnection(_database.Connection); await connection.OpenAsync();
                await using (var cmd = new NpgsqlCommand($"SET ROLE {role}", connection)) await cmd.ExecuteNonQueryAsync();
                await using var db = new PortalSessionDbContext(new DbContextOptionsBuilder<PortalSessionDbContext>().UseNpgsql(connection).Options);
                Assert.NotNull(await Record.ExceptionAsync(() => db.Database.MigrateAsync()));
            }
            finally { await _database.ExecuteAsync($"DROP OWNED BY {role}; DROP ROLE {role}"); }
        }
        await using (var db = _database.Context()) Assert.Equal(new[] { Initial }, await db.Database.GetAppliedMigrationsAsync());
        Assert.Equal(0L, await _database.ScalarAsync("SELECT count(*) FROM information_schema.tables WHERE table_schema='portal_auth' AND table_name='portal_root_operations'"));
        Unchanged(root, await ReadRootAsync(root));
        await using (var db = _database.Context()) await db.Database.MigrateAsync();
        Assert.Equal(PortalOperationOutcome.Success, (await AcquireAsync(root)).Outcome);
    }

    [Fact]
    public async Task AccountEpochAndMetadataAreExactAndRefusalsReleaseNothing()
    {
        var root = await SeedAsync(); var service = Service();
        foreach (var result in new[] {
            await service.AcquireAsync(root.Id, root.Issuer.Trim(), root.Subject, root.AuthenticationEpoch, "USER"),
            await service.AcquireAsync(root.Id, root.Issuer, root.Subject.Normalize(), root.AuthenticationEpoch, "USER"),
            await service.AcquireAsync(root.Id, root.Issuer, root.Subject, "wrong", "USER"),
            await service.AcquireAsync(new byte[31], root.Issuer, root.Subject, root.AuthenticationEpoch, "USER"),
            await AcquireAsync(root, "\ud800"), await AcquireAsync(root, ""), await AcquireAsync(root, new string('x',2049)) })
        { Assert.NotEqual(PortalOperationOutcome.Success, result.Outcome); Assert.Null(result.Refresh); }
        var acquired = await AcquireAsync(root); Assert.Equal(PortalOperationOutcome.Success, acquired.Outcome); Assert.Null(acquired.Refresh);
        Assert.Equal(1, acquired.Receipt!.CredentialVersion);
        await Service().FailAsync(acquired.Receipt);
        foreach (var status in new[] { PortalRootStatus.Unusable, PortalRootStatus.Revoked })
        {
            var inactive = await SeedAsync(change: r => r.Status = status);
            Assert.Equal(PortalOperationOutcome.Refused, (await AcquireAsync(inactive)).Outcome);
        }
        var expired = await SeedAsync(change: r => r.AbsoluteDeadline = DateTime.UtcNow.AddSeconds(-1));
        Assert.Equal(PortalOperationOutcome.Refused, (await AcquireAsync(expired)).Outcome);
    }

    [Fact]
    public async Task IndependentWorkersGetOneReceiptAndOneCredentialRelease()
    {
        var root = await SeedAsync();
        var results = await Task.WhenAll(AcquireAsync(root), AcquireAsync(root));
        var receipt = Assert.Single(results.Where(x => x.Outcome == PortalOperationOutcome.Success)).Receipt!;
        Assert.Single(results.Where(x => x.Outcome == PortalOperationOutcome.Busy));
        var sends = await Task.WhenAll(Service().PrepareToSendAsync(receipt), Service().PrepareToSendAsync(receipt));
        using var sent = Assert.Single(sends.Where(x => x.Outcome == PortalOperationOutcome.Success));
        Assert.Equal(Original, sent.Refresh); Assert.Single(sends.Where(x => x.Outcome == PortalOperationOutcome.Stale));
        // The synthetic provider is paused here. Another connection can lock the root immediately.
        await using var connection = new NpgsqlConnection(_database.Connection); await connection.OpenAsync();
        await using var tx = await connection.BeginTransactionAsync();
        await using var cmd = new NpgsqlCommand("SELECT id FROM portal_auth.portal_roots WHERE id=@id FOR UPDATE NOWAIT", connection, tx);
        cmd.Parameters.AddWithValue("id", root.Id); Assert.NotNull(await cmd.ExecuteScalarAsync());
    }

    [Fact]
    public async Task HeldRootDoesNotBlockIndependentRootAndRecoverySkipsIt()
    {
        var first = await SeedAsync(); var second = await SeedAsync();
        await AcquireAsync(first); await ExpireOperationAsync();
        await using var connection = new NpgsqlConnection(_database.Connection); await connection.OpenAsync();
        await using var tx = await connection.BeginTransactionAsync();
        await using var cmd = new NpgsqlCommand("SELECT id FROM portal_auth.portal_roots WHERE id=@id FOR UPDATE", connection, tx);
        cmd.Parameters.AddWithValue("id", first.Id); await cmd.ExecuteScalarAsync();
        using var bounded = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        Assert.Equal(PortalOperationOutcome.Success, (await AcquireAsync(second, token: bounded.Token)).Outcome);
        Assert.Equal(PortalOperationOutcome.Success, await Service().RecoverAsync(cancellationToken: bounded.Token));
        await tx.RollbackAsync();
        Assert.Equal(PortalOperationOutcome.Success, await Service().RecoverAsync());
        Assert.Equal(PortalOperationOutcome.Success, (await AcquireAsync(first)).Outcome);
    }

    [Theory]
    [InlineData("success")]
    [InlineData("failure")]
    [InlineData("recovery")]
    [InlineData("cancel")]
    public async Task CrossApplicationOutcomesPreserveRootAndFenceStaleWorker(string outcome)
    {
        var root = await SeedAsync();
        PortalOperationReceipt receipt;
        if (outcome == "cancel")
        {
            receipt = (await AcquireAsync(root, "TEACHER")).Receipt!;
            using var disconnected = new CancellationTokenSource();
            var result = await Service(new CommitCancellation(disconnected)).PrepareToSendAsync(receipt, disconnected.Token);
            Assert.Equal(PortalOperationOutcome.Cancelled, result.Outcome); Assert.Null(result.Refresh);
        }
        else receipt = await SentAsync(root, "TEACHER");
        if (outcome != "cancel") Assert.Equal(PortalOperationOutcome.Invalid, (await Service().CompleteRotationAsync(receipt, Replacement)).Outcome);
        if (outcome == "success") await Service().CompleteCrossApplicationAsync(receipt);
        else if (outcome == "recovery") { await ExpireOperationAsync(); await Service().RecoverAsync(); }
        else if (outcome == "failure") await Service().FailAsync(receipt);
        Unchanged(root, await ReadRootAsync(root));
        var next = await AcquireAsync(root, "ASSISTANT"); Assert.Equal(PortalOperationOutcome.Success, next.Outcome);
        Assert.True(next.Receipt!.Fence > receipt.Fence); Assert.NotEqual(receipt.OperationId, next.Receipt.OperationId);
        Assert.Equal(PortalOperationOutcome.Stale, (await Service().PrepareToSendAsync(receipt)).Outcome);
        Assert.Equal(PortalOperationOutcome.Stale, (await Service().FailAsync(receipt)).Outcome);
        Assert.Equal(PortalOperationOutcome.Stale, (await Service().ReadAsync(receipt)).Outcome);
        Unchanged(root, await ReadRootAsync(root));
    }

    [Fact]
    public async Task KnownRotationPersistsBeforeDownstreamDenialAndIgnoresHttpCancellationAndExpiry()
    {
        var root = await SeedAsync(); var receipt = await SentAsync(root);
        using var http = new CancellationTokenSource(); http.Cancel();
        await _database.ExecuteAsync("UPDATE portal_auth.portal_roots SET absolute_deadline=clock_timestamp()-interval '1 second'");
        root = await ReadRootAsync(root);
        // A denied target/disconnected HTTP request does not pass its cancellation into settlement.
        var result = await Service().CompleteRotationAsync(receipt, Replacement);
        Assert.Equal(PortalOperationOutcome.Success, result.Outcome); Assert.Equal(2, result.ResultVersion);
        var saved = await ReadRootAsync(root);
        Assert.Equal(2, saved.CredentialVersion); Assert.Equal(root.AuthenticationEpoch, saved.AuthenticationEpoch); Assert.Equal(root.AbsoluteDeadline, saved.AbsoluteDeadline);
        Assert.True(PortalPayloadProtector.TryCreate(_directory, out var independent));
        using (independent)
        {
            Assert.True(independent!.TryUnprotect(Context(saved), saved.RefreshEnvelope, out var refresh)); Assert.Equal(Replacement, refresh);
            CryptographicOperations.ZeroMemory(refresh!);
            Assert.False(independent.TryUnprotect(Context(root), saved.RefreshEnvelope, out _));
            Assert.False(independent.TryUnprotect(Context(saved), root.RefreshEnvelope, out _));
        }
        Assert.Equal(PortalOperationOutcome.Stale, (await Service().CompleteRotationAsync(receipt, Original)).Outcome);
        Assert.Equal(2, (await Service().ReadAsync(receipt)).ResultVersion);
        Assert.Equal(PortalOperationOutcome.Refused, (await AcquireAsync(saved)).Outcome);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CommitFaultNeverReleasesUnconfirmedPlaintext(bool afterCommit)
    {
        var root = await SeedAsync(); var receipt = (await AcquireAsync(root)).Receipt!;
        var fault = new CommitFault(afterCommit);
        var send = await Service(fault).PrepareToSendAsync(receipt);
        Assert.Equal(PortalOperationOutcome.Unavailable, send.Outcome); Assert.Null(send.Refresh);
        var read = await Service().ReadAsync(receipt);
        Assert.Equal(afterCommit ? PortalOperationState.MayHaveSent : PortalOperationState.Prepared, read.State);
        await ExpireOperationAsync(); await Service().RecoverAsync();
        Assert.Equal(afterCommit ? PortalRootStatus.Unusable : PortalRootStatus.Active, (await ReadRootAsync(root)).Status);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RotationCommitFaultIsReadableWithoutDoubleIncrement(bool afterCommit)
    {
        var root = await SeedAsync(); var receipt = await SentAsync(root);
        var result = await Service(new CommitFault(afterCommit)).CompleteRotationAsync(receipt, Replacement);
        Assert.Equal(PortalOperationOutcome.Unavailable, result.Outcome);
        var read = await Service().ReadAsync(receipt);
        Assert.Equal(afterCommit ? PortalOperationState.Succeeded : PortalOperationState.MayHaveSent, read.State);
        Assert.Equal(afterCommit ? 2 : 1, (await ReadRootAsync(root)).CredentialVersion);
        if (afterCommit)
        {
            Assert.Equal(2, read.ResultVersion);
            var next = await AcquireAsync(root); Assert.Equal(2, next.Receipt!.CredentialVersion);
            Assert.Equal(PortalOperationOutcome.Stale, (await Service().FailAsync(receipt)).Outcome);
            Assert.Equal(PortalRootStatus.Active, (await ReadRootAsync(root)).Status);
        }
        else
        {
            await ExpireOperationAsync(); await Service().RecoverAsync();
            Assert.Equal(PortalRootStatus.Unusable, (await ReadRootAsync(root)).Status);
        }
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("key")]
    [InlineData("unknown")]
    public async Task SameApplicationUncertaintyCannotReuseSpentCredential(string failure)
    {
        var root = await SeedAsync(); var receipt = await SentAsync(root);
        if (failure == "missing") await Service().CompleteRotationAsync(receipt, ReadOnlyMemory<byte>.Empty);
        else if (failure == "key") { _protector.Dispose(); await Service().CompleteRotationAsync(receipt, Replacement); }
        else { await ExpireOperationAsync(); await Service().RecoverAsync(); }
        Assert.Equal(PortalRootStatus.Unusable, (await ReadRootAsync(root)).Status);
        Assert.Equal(PortalOperationOutcome.Refused, (await AcquireAsync(root)).Outcome);
        Assert.Equal(PortalOperationOutcome.Stale, (await Service().PrepareToSendAsync(receipt)).Outcome);
        Unchanged(root, await ReadRootAsync(root));
    }

    [Fact]
    public async Task TamperedEnvelopeAndMissingKeyReleaseNothing()
    {
        var root = await SeedAsync(); var receipt = (await AcquireAsync(root)).Receipt!;
        await _database.ExecuteAsync("UPDATE portal_auth.portal_roots SET refresh_envelope=decode('0100','hex')");
        var denied = await Service().PrepareToSendAsync(receipt); Assert.Null(denied.Refresh); Assert.Equal(PortalOperationOutcome.Unsafe, denied.Outcome);
        var other = await SeedAsync(); var otherReceipt = (await AcquireAsync(other)).Receipt!;
        _protector.Dispose(); denied = await Service().PrepareToSendAsync(otherReceipt);
        Assert.Null(denied.Refresh); Assert.Equal(PortalOperationOutcome.Unsafe, denied.Outcome);
    }

    [Fact]
    public async Task RecoveryAndSettlementRaceHasOneWinnerAndCannotResurrect()
    {
        var root = await SeedAsync(); var receipt = await SentAsync(root); await ExpireOperationAsync();
        var gate = new CommitGate();
        var settling = Service(gate).CompleteRotationAsync(receipt, Replacement);
        await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        // Settlement holds the root, so recovery must skip it and return promptly.
        Assert.Equal(PortalOperationOutcome.Success, await Service().RecoverAsync().WaitAsync(TimeSpan.FromSeconds(5)));
        gate.Release.TrySetResult(); Assert.Equal(PortalOperationOutcome.Success, (await settling).Outcome);
        Assert.Equal(2, (await ReadRootAsync(root)).CredentialVersion);
        var other = await SeedAsync(); var old = await SentAsync(other); await ExpireOperationAsync();
        await Service().RecoverAsync();
        Assert.Equal(PortalOperationOutcome.Stale, (await Service().CompleteRotationAsync(old, Replacement)).Outcome);
        Assert.Equal(PortalRootStatus.Unusable, (await ReadRootAsync(other)).Status);
        Assert.Equal(1, (await ReadRootAsync(other)).CredentialVersion);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RevokeVersusSendOrSettlementNeverReactivates(bool sent)
    {
        var root = await SeedAsync(); var receipt = sent ? await SentAsync(root) : (await AcquireAsync(root)).Receipt!;
        var gate = new CommitGate(); var revoke = Service(gate).RevokeAsync(root.Id);
        await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var late = sent ? Service().CompleteRotationAsync(receipt, Replacement) : Service().PrepareToSendAsync(receipt);
        gate.Release.TrySetResult(); await revoke;
        Assert.Equal(PortalOperationOutcome.Stale, (await late).Outcome);
        Assert.Equal(PortalRootStatus.Revoked, (await ReadRootAsync(root)).Status);
        Assert.Equal(PortalOperationOutcome.Refused, (await AcquireAsync(root)).Outcome);
    }

    [Fact]
    public async Task CancellationBeforeAndAfterCommitsPreservesDurableDecision()
    {
        var root = await SeedAsync(); using var stop = new CancellationTokenSource(); stop.Cancel();
        Assert.Equal(PortalOperationOutcome.Cancelled, (await AcquireAsync(root, token: stop.Token)).Outcome);
        Assert.Equal(0L, await _database.ScalarAsync("SELECT count(*) FROM portal_auth.portal_root_operations"));
        var receipt = (await AcquireAsync(root)).Receipt!;
        Assert.Equal(PortalOperationOutcome.Cancelled, (await Service().PrepareToSendAsync(receipt, stop.Token)).Outcome);
        Assert.Equal(PortalOperationState.Prepared, (await Service().ReadAsync(receipt)).State);
        using var after = new CancellationTokenSource();
        var sent = await Service(new CommitCancellation(after)).PrepareToSendAsync(receipt, after.Token);
        Assert.Equal(PortalOperationOutcome.Cancelled, sent.Outcome); Assert.Null(sent.Refresh);
        Assert.Equal(PortalRootStatus.Unusable, (await ReadRootAsync(root)).Status);
        var other = await SeedAsync(); var otherReceipt = await SentAsync(other);
        using var final = new CancellationTokenSource();
        await Service(new CommitCancellation(final)).CompleteRotationAsync(otherReceipt, Replacement, final.Token);
        Assert.Equal(2, (await ReadRootAsync(other)).CredentialVersion);
        Assert.Equal(PortalOperationState.Succeeded, (await Service().ReadAsync(otherReceipt)).State);
    }

    [Fact]
    public async Task BoundedOrderedRecoveryRetainsOneMarkerAndRejectsInvalidLimitsAndOverflow()
    {
        var roots = new List<PortalRoot>();
        for (var i=0;i<3;i++) { var root = await SeedAsync(); roots.Add(root); await AcquireAsync(root); }
        await ExpireOperationAsync();
        Assert.Equal(PortalOperationOutcome.Invalid, await Service().RecoverAsync(0)); Assert.Equal(PortalOperationOutcome.Invalid, await Service().RecoverAsync(1001));
        byte[][] firstBatch;
        await using (var db = _database.Context()) firstBatch = await db.Operations.OrderBy(x => x.RecoveryDeadline).ThenBy(x => x.RootId).Take(2).Select(x => x.RootId).ToArrayAsync();
        await Service().RecoverAsync(2);
        await using (var db = _database.Context())
        {
            var recovered = await db.Operations.Where(x => x.State == PortalOperationState.Aborted).OrderBy(x => x.RecoveryDeadline).ThenBy(x => x.RootId).Select(x => x.RootId).ToArrayAsync();
            Assert.Equal(firstBatch.Length, recovered.Length);
            for (var i=0;i<firstBatch.Length;i++) Assert.Equal(firstBatch[i], recovered[i]);
        }
        Assert.Equal(2L, await _database.ScalarAsync("SELECT count(*) FROM portal_auth.portal_root_operations WHERE state=3"));
        await Service().RecoverAsync(1); await Service().RecoverAsync(1);
        Assert.Equal(3L, await _database.ScalarAsync("SELECT count(*) FROM portal_auth.portal_root_operations"));
        foreach(var root in roots) Assert.Equal(PortalRootStatus.Active, (await ReadRootAsync(root)).Status);
        await _database.ExecuteAsync("UPDATE portal_auth.portal_root_operations SET fence=9223372036854775807");
        Assert.Equal(PortalOperationOutcome.Refused, (await AcquireAsync(roots[0])).Outcome);
        var maximum = await SeedAsync(change: r => r.CredentialVersion=long.MaxValue);
        Assert.Equal(PortalOperationOutcome.Refused, (await AcquireAsync(maximum)).Outcome);
        foreach(var interval in new[] { TimeSpan.Zero, TimeSpan.FromSeconds(-1), TimeSpan.FromSeconds(61), TimeSpan.FromTicks(1) })
            Assert.Throws<ArgumentException>(() => new Operations(new DbContextOptionsBuilder<PortalSessionDbContext>().UseNpgsql(_database.Connection).Options, _protector, interval));
    }

    [Fact]
    public async Task UnsupportedSchemaOrStorageOutageFailsClosedAndRetainsUncertainty()
    {
        var root = await SeedAsync(); var receipt = await SentAsync(root);
        await _database.ExecuteAsync("INSERT INTO portal_auth.\"__EFMigrationsHistory\" VALUES ('99999999999999_Unknown','10.0.13')");
        Assert.Equal(PortalOperationOutcome.Unavailable, (await Service().PrepareToSendAsync(receipt)).Outcome);
        Assert.Equal(PortalOperationOutcome.Unavailable, await Service().RecoverAsync());
        await _database.ExecuteAsync("DELETE FROM portal_auth.\"__EFMigrationsHistory\" WHERE \"MigrationId\"='99999999999999_Unknown'");
        var connection = new NpgsqlConnectionStringBuilder(_database.Connection) { Database = "portal_missing_"+Guid.NewGuid().ToString("N"), Timeout = 1 };
        var unavailable = new Operations(new DbContextOptionsBuilder<PortalSessionDbContext>().UseNpgsql(connection.ConnectionString).Options, _protector);
        Assert.Equal(PortalOperationOutcome.Unavailable, (await unavailable.CompleteRotationAsync(receipt, Replacement)).Outcome);
        Assert.Equal(PortalOperationState.MayHaveSent, (await Service().ReadAsync(receipt)).State);
        await ExpireOperationAsync(); await Service().RecoverAsync(); Assert.Equal(PortalRootStatus.Unusable, (await ReadRootAsync(root)).Status);
        await _database.ExecuteAsync("ALTER TABLE portal_auth.portal_root_operations DROP CONSTRAINT ck_portal_operations_fence; ALTER TABLE portal_auth.portal_root_operations ADD CONSTRAINT ck_portal_operations_fence CHECK(fence >= 0)");
        Assert.Equal(PortalOperationOutcome.Unavailable, (await Service().ReadAsync(receipt)).Outcome);
    }

    [Fact]
    public async Task DiagnosticRepresentationsAndFaultsDoNotExposeCanaries()
    {
        var root = await SeedAsync(); var receipt = (await AcquireAsync(root)).Receipt!; var logs = new List<string>();
        var options = new DbContextOptionsBuilder<PortalSessionDbContext>().UseNpgsql(_database.Connection).EnableSensitiveDataLogging().LogTo(logs.Add).Options;
        var service = new Operations(options, _protector);
        using var sent = await service.PrepareToSendAsync(receipt);
        await Service(new CommitFault(false)).CompleteRotationAsync(receipt, Replacement);
        var text = string.Join('\n', logs)+service+sent+receipt+root;
        foreach(var canary in new[] { root.Issuer, root.Subject, Encoding.UTF8.GetString(Original), Encoding.UTF8.GetString(Replacement), Convert.ToHexString(root.Id), Convert.ToHexString(receipt.OperationId), Convert.ToBase64String(root.RefreshEnvelope!), _database.Connection })
            Assert.False(text.Contains(canary, StringComparison.Ordinal));
        sent.Dispose(); Assert.All(sent.Refresh!, value => Assert.Equal(0, value));
    }

    [Theory]
    [InlineData("prepared")]
    [InlineData("sent")]
    [InlineData("rotated")]
    public async Task DatabaseRestartRetainsOperationDecisionAndFreshReaderRecovery(string state)
    {
        var root = await SeedAsync();
        var receipt = state == "prepared" ? (await AcquireAsync(root)).Receipt! : await SentAsync(root);
        if (state == "rotated") await Service().CompleteRotationAsync(receipt, Replacement);
        var container = Environment.GetEnvironmentVariable("PORTAL_AUTH_TEST_CONTAINER");
        Assert.False(string.IsNullOrEmpty(container));
        using var metadata = System.Text.Json.JsonDocument.Parse(await PortalSessionPersistenceTests.DockerAsync("inspect", container!));
        var info = metadata.RootElement[0];
        Assert.Equal("true", info.GetProperty("Config").GetProperty("Labels").GetProperty("ruoyu.portal-auth-tests").GetString());
        var binding = info.GetProperty("NetworkSettings").GetProperty("Ports").GetProperty("5432/tcp")[0];
        var connection = new NpgsqlConnectionStringBuilder(_database.Connection);
        Assert.Equal("127.0.0.1", connection.Host);
        Assert.Equal(connection.Host, binding.GetProperty("HostIp").GetString());
        Assert.Equal(connection.Port.ToString(), binding.GetProperty("HostPort").GetString());
        Assert.StartsWith("sha256:", info.GetProperty("Image").GetString());
        var start = await _database.ScalarAsync("SELECT pg_postmaster_start_time()");
        await PortalSessionPersistenceTests.DockerAsync("exec", "-u", "postgres", container!, "pg_ctl", "-D", "/var/lib/postgresql/data", "-m", "fast", "-w", "restart");
        Assert.NotEqual(start, await _database.ScalarAsync("SELECT pg_postmaster_start_time()"));
        Assert.True(PortalPayloadProtector.TryCreate(_directory, out var fresh));
        using (fresh)
        {
            var service = Service(protector: fresh);
            Assert.Equal(state == "prepared" ? PortalOperationState.Prepared : state == "sent" ? PortalOperationState.MayHaveSent : PortalOperationState.Succeeded, (await service.ReadAsync(receipt)).State);
            if (state != "rotated") { await ExpireOperationAsync(); await service.RecoverAsync(); }
            var saved = await ReadRootAsync(root);
            Assert.Equal(state == "sent" ? PortalRootStatus.Unusable : PortalRootStatus.Active, saved.Status);
            Assert.Equal(state == "rotated" ? 2 : 1, saved.CredentialVersion);
            Assert.Null((await service.PrepareToSendAsync(receipt)).Refresh);
        }
    }

    [Fact]
    public async Task ForeignReceiptsAndExactTargetCannotChangeAnotherRoot()
    {
        var first = await SeedAsync(); var second = await SeedAsync();
        var receipt = await SentAsync(first, "USER\0");
        var forged = new[]
        {
            new PortalOperationReceipt(second.Id, receipt.OperationId, receipt.Fence, receipt.CredentialVersion),
            new PortalOperationReceipt(first.Id, RandomNumberGenerator.GetBytes(32), receipt.Fence, receipt.CredentialVersion),
            new PortalOperationReceipt(first.Id, receipt.OperationId, receipt.Fence+1, receipt.CredentialVersion),
            new PortalOperationReceipt(first.Id, receipt.OperationId, receipt.Fence, receipt.CredentialVersion+1)
        };
        foreach (var old in forged)
        {
            Assert.Equal(PortalOperationOutcome.Stale, (await Service().PrepareToSendAsync(old)).Outcome);
            Assert.Equal(PortalOperationOutcome.Stale, (await Service().CompleteRotationAsync(old, Replacement)).Outcome);
        }
        Assert.Equal(PortalOperationOutcome.Success, (await Service().CompleteCrossApplicationAsync(receipt)).Outcome);
        Unchanged(first, await ReadRootAsync(first)); Unchanged(second, await ReadRootAsync(second));
    }

    [Fact]
    public async Task CancellationAtCommitRollsBackAcquisitionAndPrepareAndRevocationCanWinAfterRotation()
    {
        var root = await SeedAsync(); using var stop = new CancellationTokenSource(); var gate = new CommitGate();
        var acquiring = AcquireAsync(root, service: Service(gate), token: stop.Token);
        await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); stop.Cancel();
        Assert.Equal(PortalOperationOutcome.Cancelled, (await acquiring).Outcome);
        Assert.Equal(0L, await _database.ScalarAsync("SELECT count(*) FROM portal_auth.portal_root_operations"));
        var receipt = (await AcquireAsync(root)).Receipt!;
        using var beforeSend = new CancellationTokenSource(); var prepareGate = new CommitGate();
        var preparing = Service(prepareGate).PrepareToSendAsync(receipt, beforeSend.Token);
        await prepareGate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); beforeSend.Cancel();
        var denied = await preparing; Assert.Equal(PortalOperationOutcome.Cancelled, denied.Outcome); Assert.Null(denied.Refresh);
        Assert.Equal(PortalOperationState.Prepared, (await Service().ReadAsync(receipt)).State);
        using var sent = await Service().PrepareToSendAsync(receipt); Assert.Equal(Original, sent.Refresh);
        var rotationGate = new CommitGate(); var rotating = Service(rotationGate).CompleteRotationAsync(receipt, Replacement);
        await rotationGate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); var revoking = Service().RevokeAsync(root.Id);
        rotationGate.Release.TrySetResult(); Assert.Equal(PortalOperationOutcome.Success, (await rotating).Outcome); await revoking;
        Assert.Equal(2, (await ReadRootAsync(root)).CredentialVersion); Assert.Equal(PortalRootStatus.Revoked, (await ReadRootAsync(root)).Status);
    }

    [Fact]
    public async Task DeadlineIsCappedAndMaximumVersionDoesNotWrap()
    {
        var root = await SeedAsync(change: r => { r.CredentialVersion=long.MaxValue-1; r.AbsoluteDeadline=DateTime.UtcNow.AddSeconds(10); });
        var receipt = (await AcquireAsync(root)).Receipt!;
        await using (var db = _database.Context())
        {
            var marker = await db.Operations.SingleAsync();
            Assert.Equal(root.AbsoluteDeadline, marker.RecoveryDeadline);
            Assert.True(marker.RecoveryDeadline <= marker.CreatedAt.AddSeconds(60));
        }
        using var send = await Service().PrepareToSendAsync(receipt); Assert.Equal(Original, send.Refresh);
        Assert.Equal(PortalOperationOutcome.Success, (await Service().CompleteRotationAsync(receipt, Replacement)).Outcome);
        Assert.Equal(long.MaxValue, (await ReadRootAsync(root)).CredentialVersion);
        Assert.Equal(PortalOperationOutcome.Refused, (await AcquireAsync(root)).Outcome);
    }

    private sealed class CommitFault(bool after) : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        { if (!after) throw new InvalidOperationException("SYNTHETIC-COMMIT-FAULT"); return ValueTask.FromResult(result); }
        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
            => after ? Task.FromException(new InvalidOperationException("SYNTHETIC-ACK-FAULT")) : Task.CompletedTask;
    }
    private sealed class CommitGate : DbTransactionInterceptor
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        { Entered.TrySetResult(); await Release.Task.WaitAsync(cancellationToken); return result; }
    }
    private sealed class CommitCancellation(CancellationTokenSource source) : DbTransactionInterceptor
    {
        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        { source.Cancel(); return Task.CompletedTask; }
    }
}
