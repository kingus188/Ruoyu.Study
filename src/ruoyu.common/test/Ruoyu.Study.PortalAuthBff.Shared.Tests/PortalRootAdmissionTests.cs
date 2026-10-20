using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Admission;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Operations;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Protection;
using Ruoyu.Study.PortalAuthBff.Shared.Tests.TestInfrastructure;
using Xunit;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

[Collection("Portal PostgreSQL")]
public sealed class PortalRootAdmissionTests : IAsyncLifetime
{
    private PortalPostgresDatabase _database = null!;
    private PortalPayloadProtector _protector = null!;
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "portal-admission-" + Guid.NewGuid().ToString("N"));
    private static readonly byte[] Refresh = Encoding.UTF8.GetBytes("ADMISSION-REFRESH-CANARY");
    private static readonly byte[] Browser = SHA256.HashData("BROWSER-DIGEST-CANARY"u8);
    private const string Issuer = " ISSUER-界\0é ";
    private const string Subject = " SUBJECT-界\0e\u0301 ";
    private const string App = " USER-界\0 ";
    public async Task InitializeAsync()
    {
        _database = await PortalPostgresDatabase.CreateAsync();
        await using (var db = _database.Context()) await db.Database.MigrateAsync();
        Directory.CreateDirectory(_directory);
        using var owner = new ServiceCollection().AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(_directory)).Services.BuildServiceProvider();
        owner.GetRequiredService<IKeyManager>().CreateNewKey(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        Assert.True(PortalPayloadProtector.TryCreate(_directory, out var protector)); _protector = protector!;
    }
    public async Task DisposeAsync() { _protector.Dispose(); Directory.Delete(_directory, true); await _database.DisposeAsync(); }
    private DbContextOptions<PortalSessionDbContext> Options(IInterceptor? interceptor = null, string? connection = null)
    {
        var options = new DbContextOptionsBuilder<PortalSessionDbContext>().UseNpgsql(connection ?? _database.Connection);
        if (interceptor is not null) options.AddInterceptors(interceptor);
        return options.Options;
    }
    private PortalRootAdmission Service(PortalRootLimits? limits = null, IInterceptor? interceptor = null, PortalPayloadProtector? protector = null)
        => new(Options(interceptor), protector ?? _protector, limits);
    private Task<PortalAdmissionResult> AdmitAsync(PortalRootAdmission? service = null, string issuer = Issuer, string subject = Subject,
        byte[]? browser = null, DateTime? deadline = null, CancellationToken token = default)
        => (service ?? Service()).AdmitAsync(issuer, subject, App, browser ?? Browser, IdentityTokenGrant.Password, Refresh,
            deadline ?? DateTime.UtcNow.AddMinutes(10), token);
    private async Task<PortalRoot> RootAsync(byte[]? id = null)
    { await using var db = _database.Context(); return id is null ? await db.Roots.AsNoTracking().SingleAsync() : await db.Roots.AsNoTracking().SingleAsync(r => r.Id == id); }
    private async Task<long> CountAsync() => (long)(await _database.ScalarAsync("SELECT count(*) FROM portal_auth.portal_roots"))!;
    private PortalRootOperations Operations(PortalPayloadProtector? protector = null) => new(Options(), protector ?? _protector);
    private Task<PortalOperationResult> AcquireAsync(PortalRootReference root, string target = App, CancellationToken token = default)
        => Operations().AcquireAsync(root.RootId, root.Issuer, root.Subject, root.AuthenticationEpoch, target, token);
    private static PortalPayloadContext Context(PortalRoot root, string? epoch = null) => new()
    { Purpose = PortalPayloadPurpose.RootRefresh, RootId = Convert.ToHexString(root.Id).ToLowerInvariant(), Issuer = root.Issuer, Subject = root.Subject,
      OriginalApplication = root.OriginalApplication, AuthenticationEpoch = epoch ?? root.AuthenticationEpoch, CredentialVersion = root.CredentialVersion };
    private static void Refused(PortalAdmissionResult result, PortalAdmissionOutcome outcome)
    { Assert.Equal(outcome, result.Outcome); Assert.Null(result.Root); }
    private static PortalRootLimits Limits(int browser = 9, int account = 20, int global = 10000)
        => new() { PerBrowser = browser, PerAccount = account, Global = global };

    [Theory]
    [InlineData(IdentityTokenGrant.Password)]
    [InlineData(IdentityTokenGrant.Sms)]
    public async Task ActualAdmissionFeedsOneShotCrossAppAndRotationWithoutSeededReplacement(IdentityTokenGrant grant)
    {
        var before = (DateTime)(await _database.ScalarAsync("SELECT clock_timestamp()"))!;
        var deadline = DateTime.UtcNow.AddMinutes(10).AddTicks(7);
        var result = await Service().AdmitAsync(Issuer, Subject, App, Browser, grant, Refresh, deadline);
        Assert.Equal(PortalAdmissionOutcome.Success, result.Outcome); var reference = result.Root!;
        Assert.Equal(1, await CountAsync()); var root = await RootAsync();
        Assert.Equal(reference.RootId, root.Id); Assert.Equal(Issuer, root.Issuer); Assert.Equal(Subject, root.Subject);
        Assert.Equal(App, root.OriginalApplication); Assert.Equal(Browser, root.BrowserContextDigest);
        Assert.Equal(1, root.CredentialVersion); Assert.Equal(PortalRootStatus.Active, root.Status);
        Assert.Equal(32, root.Id.Length); Assert.Matches("^[0-9a-f]{64}$", root.AuthenticationEpoch);
        Assert.NotEqual(Convert.ToHexString(root.Id).ToLowerInvariant(), root.AuthenticationEpoch);
        Assert.Equal(0, root.CreatedAt.Ticks % 10); Assert.Equal(root.CreatedAt, root.UpdatedAt);
        Assert.InRange(root.CreatedAt, before, (DateTime)(await _database.ScalarAsync("SELECT clock_timestamp()"))!);
        Assert.Equal(deadline.Ticks - deadline.Ticks % 10, root.AbsoluteDeadline.Ticks);
        Assert.Equal(root.AbsoluteDeadline, reference.AbsoluteDeadline);
        Assert.Equal(0L, await _database.ScalarAsync("SELECT count(*) FROM portal_auth.portal_root_operations"));
        Assert.False(_protector.TryUnprotect(Context(root, "wrong-epoch"), root.RefreshEnvelope, out _));
        var cross = await AcquireAsync(reference, "TEACHER");
        using (var sent = await Operations().PrepareToSendAsync(cross.Receipt!)) Assert.Equal(Refresh, sent.Refresh);
        Assert.Null((await Operations().PrepareToSendAsync(cross.Receipt!)).Refresh);
        Assert.Equal(PortalOperationOutcome.Success, (await Operations().CompleteCrossApplicationAsync(cross.Receipt!)).Outcome);
        Assert.Equal(root.RefreshEnvelope, (await RootAsync()).RefreshEnvelope);
        var same = await AcquireAsync(reference); var replacement = "ROTATED-ADMISSION-CANARY"u8.ToArray();
        using (var sent = await Operations().PrepareToSendAsync(same.Receipt!)) Assert.Equal(Refresh, sent.Refresh);
        Assert.Equal(PortalOperationOutcome.Success, (await Operations().CompleteRotationAsync(same.Receipt!, replacement)).Outcome);
        Assert.Equal(PortalOperationOutcome.Stale, (await Operations().CompleteRotationAsync(same.Receipt!, replacement)).Outcome);
        var saved = await RootAsync(); Assert.Equal(2, saved.CredentialVersion);
        Assert.Equal(root.AuthenticationEpoch, saved.AuthenticationEpoch); Assert.Equal(root.AbsoluteDeadline, saved.AbsoluteDeadline);
        Assert.True(_protector.TryUnprotect(Context(saved), saved.RefreshEnvelope, out var plain));
        Assert.Equal(replacement, plain); CryptographicOperations.ZeroMemory(plain!);
        Assert.Equal("ADMISSION-REFRESH-CANARY", Encoding.UTF8.GetString(Refresh));
    }

    [Fact]
    public async Task IndependentIdsEpochsAndStrictMaximumInputsRemainProtected()
    {
        var maximum = Enumerable.Repeat((byte)0x5c, PortalPayloadProtector.MaxPlaintextBytes).ToArray();
        var exact = new string('界', 682) + "é"; Assert.Equal(2048, Encoding.UTF8.GetByteCount(exact));
        var first = await Service().AdmitAsync(exact, exact, exact, Browser, IdentityTokenGrant.Sms, maximum, DateTime.UtcNow.AddMinutes(1));
        var second = await AdmitAsync(); Assert.Equal(PortalAdmissionOutcome.Success, first.Outcome);
        Assert.NotEqual(first.Root!.RootId, second.Root!.RootId); Assert.NotEqual(first.Root.AuthenticationEpoch, second.Root.AuthenticationEpoch);
        var root = await RootAsync(first.Root.RootId); Assert.InRange(root.RefreshEnvelope!.Length, 2, 65536);
        Assert.True(_protector.TryUnprotect(Context(root), root.RefreshEnvelope, out var plain)); Assert.Equal(maximum, plain);
        CryptographicOperations.ZeroMemory(plain!); Assert.All(maximum, b => Assert.Equal(0x5c, b));
        var copiedId = first.Root.RootId; copiedId[0] ^= 1; Assert.Equal(root.Id, first.Root.RootId);
    }

    [Theory]
    [InlineData("refresh-grant")][InlineData("unknown-grant")][InlineData("digest")][InlineData("null-digest")]
    [InlineData("issuer")][InlineData("subject")][InlineData("app")][InlineData("null")]
    [InlineData("utf16")][InlineData("utf8-limit")][InlineData("refresh-empty")][InlineData("refresh-limit")]
    [InlineData("missing-time")][InlineData("local-time")][InlineData("unspecified-time")][InlineData("infinity")]
    [InlineData("negative-infinity")][InlineData("past")][InlineData("equal")]
    public async Task InvalidTrustedMaterialWritesNothing(string mode)
    {
        string issuer = Issuer, subject = Subject, app = App; var browser = Browser; var refresh = Refresh;
        var grant = IdentityTokenGrant.Password; var deadline = DateTime.UtcNow.AddMinutes(1);
        switch (mode)
        {
            case "refresh-grant": grant = IdentityTokenGrant.RefreshToken; break;
            case "unknown-grant": grant = (IdentityTokenGrant)99; break;
            case "digest": browser = new byte[31]; break;
            case "null-digest": browser = null!; break;
            case "issuer": issuer = ""; break;
            case "subject": subject = ""; break;
            case "app": app = new string('x', 2049); break;
            case "null": issuer = null!; break;
            case "utf16": subject = "\ud800"; break;
            case "utf8-limit": issuer = new string('界', 683); break;
            case "refresh-empty": refresh = []; break;
            case "refresh-limit": refresh = new byte[PortalPayloadProtector.MaxPlaintextBytes + 1]; break;
            case "missing-time": deadline = default; break;
            case "local-time": deadline = DateTime.SpecifyKind(deadline, DateTimeKind.Local); break;
            case "unspecified-time": deadline = DateTime.SpecifyKind(deadline, DateTimeKind.Unspecified); break;
            case "infinity": deadline = DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc); break;
            case "negative-infinity": deadline = DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc); break;
            case "past": deadline = DateTime.UtcNow.AddMinutes(-1); break;
            case "equal": deadline = (DateTime)(await _database.ScalarAsync("SELECT clock_timestamp()"))!; break;
        }
        Refused(await Service().AdmitAsync(issuer, subject, app, browser, grant, refresh, deadline),
            mode is "past" or "equal" ? PortalAdmissionOutcome.Expired : PortalAdmissionOutcome.Invalid);
        Assert.Equal(0, await CountAsync());
    }

    [Fact]
    public async Task UnusableKeyLeavesNoRootOrCapacityReservation()
    {
        _protector.Dispose(); Refused(await AdmitAsync(), PortalAdmissionOutcome.Unavailable); Assert.Equal(0, await CountAsync());
        Assert.True(PortalPayloadProtector.TryCreate(_directory, out var fresh));
        using (fresh) Assert.Equal(PortalAdmissionOutcome.Success, (await AdmitAsync(Service(protector: fresh))).Outcome);
    }

    [Fact]
    public void DefaultsAndInvalidOrContradictoryLimitsAreExplicit()
    {
        var defaults = new PortalRootLimits(); Assert.Equal(9, defaults.PerBrowser); Assert.Equal(20, defaults.PerAccount); Assert.Equal(10000, defaults.Global);
        foreach (var limits in new[] { Limits(browser: 0), Limits(account: -1), Limits(global: 0), Limits(browser: 21, account: 20, global: 20), Limits(browser: 9, account: 21, global: 20) })
            Assert.Equal("Invalid Portal root limits.", Assert.Throws<ArgumentException>(() => Service(limits)).Message);
        Assert.Equal("Invalid Portal database options.", Assert.Throws<ArgumentException>(() => new PortalRootAdmission(new DbContextOptionsBuilder<PortalSessionDbContext>().Options, _protector)).Message);
    }

    [Theory]
    [InlineData("browser")][InlineData("account")][InlineData("global")]
    public async Task IndependentConnectionsRaceForExactlyTheLastRetainedSlot(string ceiling)
    {
        var limits = ceiling == "browser" ? Limits(2, 10, 10) : ceiling == "account" ? Limits(10, 2, 10) : Limits(2, 2, 2);
        await AdmitAsync(Service(limits));
        var gate = new CommitGate(); var first = AdmitAsync(Service(limits, gate),
            subject: ceiling == "account" ? Subject : "other-a", browser: ceiling == "browser" ? Browser : RandomNumberGenerator.GetBytes(32));
        await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var second = AdmitAsync(Service(limits), subject: ceiling == "account" ? Subject : "other-b",
            browser: ceiling == "browser" ? Browser : RandomNumberGenerator.GetBytes(32));
        try { await WaitForAdmissionWaiterAsync(); Assert.False(second.IsCompleted); }
        finally { gate.Release.TrySetResult(); }
        Assert.Equal(PortalAdmissionOutcome.Success, (await first).Outcome);
        Refused(await second, PortalAdmissionOutcome.Capacity); Assert.Equal(2, await CountAsync());
        await using var db = _database.Context(); Assert.All(await db.Roots.ToListAsync(), r => { Assert.Equal(1, r.CredentialVersion); Assert.NotNull(r.RefreshEnvelope); });
    }

    [Fact]
    public async Task ExactAccountComparisonsDoNotFoldCaseWhitespaceNulOrUnicode()
    {
        var service = Service(Limits(20, 1, 20));
        foreach (var subject in new[] { Subject, Subject.Trim(), Subject.ToLowerInvariant(), Subject.Replace("\0", ""), Subject.Normalize() })
            Assert.Equal(PortalAdmissionOutcome.Success, (await AdmitAsync(service, subject: subject)).Outcome);
        Assert.Equal(PortalAdmissionOutcome.Success, (await AdmitAsync(service, issuer: Issuer.Trim())).Outcome);
        Refused(await AdmitAsync(service), PortalAdmissionOutcome.Capacity); Assert.Equal(6, await CountAsync());
    }

    [Theory]
    [InlineData("expired")][InlineData("unusable")][InlineData("revoked")][InlineData("prepared")][InlineData("sent")]
    public async Task EveryRetainedTerminalOrUnresolvedRootCountsAndIsUnchanged(string state)
    {
        var reference = (await AdmitAsync()).Root!;
        if (state == "expired") await _database.ExecuteAsync("UPDATE portal_auth.portal_roots SET created_at=clock_timestamp()-interval '2 minutes', updated_at=clock_timestamp()-interval '2 minutes', absolute_deadline=clock_timestamp()-interval '1 minute'");
        if (state == "unusable") await _database.ExecuteAsync("UPDATE portal_auth.portal_roots SET status=2,refresh_envelope=NULL");
        if (state == "revoked") await Operations().RevokeAsync(reference.RootId);
        if (state is "prepared" or "sent")
        {
            var acquired = await AcquireAsync(reference);
            if (state == "sent") { using var sent = await Operations().PrepareToSendAsync(acquired.Receipt!); Assert.Equal(Refresh, sent.Refresh); }
        }
        var before = await SnapshotAsync();
        Refused(await AdmitAsync(Service(Limits(1, 1, 1))), PortalAdmissionOutcome.Capacity);
        Assert.Equal(before, await SnapshotAsync()); Assert.Equal(1, await CountAsync());
    }
    private async Task<string> SnapshotAsync() => (string)(await _database.ScalarAsync("SELECT row_to_json(r)::text || COALESCE((SELECT row_to_json(o)::text FROM portal_auth.portal_root_operations o WHERE o.root_id=r.id),'') FROM portal_auth.portal_roots r"))!;

    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task EnclosingTransactionControlsVisibilityAndRollbackReleasesCapacity(bool commit)
    {
        var service = Service(Limits(1, 1, 1)); PortalAdmissionResult result;
        await using (var db = new PortalSessionDbContext(PortalSessionOptions.Sanitize(Options())))
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted))
        {
            result = await service.AdmitInTransactionAsync(db, Issuer, Subject, App, Browser, IdentityTokenGrant.Sms, Refresh, DateTime.UtcNow.AddMinutes(1), default);
            Assert.Equal(PortalAdmissionOutcome.Success, result.Outcome); Assert.Equal(0, await CountAsync());
            Assert.Equal(PortalOperationOutcome.Refused, (await AcquireAsync(result.Root!).WaitAsync(TimeSpan.FromSeconds(5))).Outcome);
            if (commit) await tx.CommitAsync(); else await tx.RollbackAsync();
        }
        Assert.Equal(commit ? 1 : 0, await CountAsync());
        if (commit) Assert.Equal(PortalOperationOutcome.Success, (await AcquireAsync(result.Root!)).Outcome);
        else Assert.Equal(PortalAdmissionOutcome.Success, (await AdmitAsync(service)).Outcome);
    }

    [Theory]
    [InlineData(IsolationLevel.Unspecified)][InlineData(IsolationLevel.RepeatableRead)][InlineData(IsolationLevel.Serializable)]
    public async Task InternalCompositionRejectsMissingTransactionAndStaleSnapshotIsolation(IsolationLevel isolation)
    {
        await using var db = _database.Context();
        await using var tx = isolation == IsolationLevel.Unspecified ? null : await db.Database.BeginTransactionAsync(isolation);
        Refused(await Service().AdmitInTransactionAsync(db, Issuer, Subject, App, Browser, IdentityTokenGrant.Password, Refresh,
            DateTime.UtcNow.AddMinutes(1), default), PortalAdmissionOutcome.Invalid);
        Assert.Equal(0, await CountAsync());
    }

    [Fact]
    public async Task PausedAdmissionDoesNotBlockExistingRootRotation()
    {
        var root = (await AdmitAsync()).Root!; var gate = new CommitGate(); var admitting = AdmitAsync(Service(interceptor: gate));
        await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            using var bounded = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var acquired = await AcquireAsync(root, token: bounded.Token); Assert.Equal(PortalOperationOutcome.Success, acquired.Outcome);
            using var sent = await Operations().PrepareToSendAsync(acquired.Receipt!, bounded.Token); Assert.Equal(Refresh, sent.Refresh);
            Assert.Equal(PortalOperationOutcome.Success, (await Operations().CompleteRotationAsync(acquired.Receipt!, "replacement"u8.ToArray(), bounded.Token)).Outcome);
            Assert.False(admitting.IsCompleted);
        }
        finally { gate.Release.TrySetResult(); }
        Assert.Equal(PortalAdmissionOutcome.Success, (await admitting).Outcome); Assert.Equal(2, (await RootAsync(root.RootId)).CredentialVersion);
    }

    [Fact]
    public async Task ExpiryDuringAdmissionLockWaitIsRejectedUsingDatabaseTime()
    {
        await using var blocker = _database.Context(); await using var tx = await blocker.Database.BeginTransactionAsync();
        await blocker.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({PortalRootAdmission.AdmissionLock})");
        var deadline = ((DateTime)(await _database.ScalarAsync("SELECT clock_timestamp()"))!).AddSeconds(1);
        var pending = AdmitAsync(deadline: deadline); await WaitForAdmissionWaiterAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while ((DateTime)(await _database.ScalarAsync("SELECT clock_timestamp()"))! < deadline) await Task.Delay(20, timeout.Token);
        await tx.RollbackAsync(); Refused(await pending, PortalAdmissionOutcome.Expired); Assert.Equal(0, await CountAsync());
    }

    [Fact]
    public async Task ExpiryAfterCountingStillRejectsAtActualInsertBoundary()
    {
        var gate = new WriteGate();
        var deadline = ((DateTime)(await _database.ScalarAsync("SELECT clock_timestamp()"))!).AddSeconds(1);
        var pending = AdmitAsync(Service(interceptor: gate), deadline: deadline);
        await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while ((DateTime)(await _database.ScalarAsync("SELECT clock_timestamp()"))! < deadline) await Task.Delay(20, timeout.Token);
        }
        finally { gate.Release.TrySetResult(); }
        Refused(await pending, PortalAdmissionOutcome.Expired); Assert.Equal(0, await CountAsync());
    }

    [Fact]
    public async Task CancellingLastSlotWinnerReleasesTransactionForWaitingIndependentCaller()
    {
        using var stop = new CancellationTokenSource(); var gate = new CommitGate();
        var first = AdmitAsync(Service(Limits(1, 1, 1), gate), token: stop.Token);
        await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var second = AdmitAsync(Service(Limits(1, 1, 1)));
        try { await WaitForAdmissionWaiterAsync(); }
        finally { stop.Cancel(); }
        Refused(await first, PortalAdmissionOutcome.Cancelled);
        Assert.Equal(PortalAdmissionOutcome.Success, (await second).Outcome); Assert.Equal(1, await CountAsync());
    }

    [Theory]
    [InlineData("write")][InlineData("before-commit")][InlineData("after-commit")]
    public async Task FaultsNeverReturnUnconfirmedReferenceOrRetryOrMutateOtherRoot(string phase)
    {
        var original = (await AdmitAsync()).Root!; var before = await SnapshotAsync();
        IInterceptor fault = phase == "write" ? new WriteFault() : new CommitFault(phase == "after-commit");
        Refused(await AdmitAsync(Service(interceptor: fault)), PortalAdmissionOutcome.Unavailable);
        Assert.Equal(phase == "after-commit" ? 2 : 1, await CountAsync());
        if (phase != "after-commit") Assert.Equal(before, await SnapshotAsync());
        var root = await RootAsync(original.RootId); Assert.Equal(1, root.CredentialVersion); Assert.Equal(PortalRootStatus.Active, root.Status);
        if (phase == "after-commit") Refused(await AdmitAsync(Service(Limits(2, 2, 2))), PortalAdmissionOutcome.Capacity);
    }

    [Theory]
    [InlineData("before")][InlineData("wait")][InlineData("write")][InlineData("before-commit")][InlineData("after-commit")]
    public async Task CancellationHasExactCommittedCountAndNeverLeaksReference(string phase)
    {
        using var stop = new CancellationTokenSource(); var gate = new CommitGate();
        if (phase == "before") stop.Cancel();
        if (phase == "wait")
        {
            await using var blocker = _database.Context(); await using var tx = await blocker.Database.BeginTransactionAsync();
            await blocker.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({PortalRootAdmission.AdmissionLock})");
            var waiting = AdmitAsync(token: stop.Token); await WaitForAdmissionWaiterAsync(); stop.Cancel();
            Refused(await waiting, PortalAdmissionOutcome.Cancelled); await tx.RollbackAsync();
        }
        else
        {
            IInterceptor? interceptor = phase == "before-commit" ? gate : phase == "after-commit" ? new CommitCancellation(stop) : phase == "write" ? new WriteCancellation(stop) : null;
            var pending = AdmitAsync(Service(interceptor: interceptor), token: stop.Token);
            if (phase == "before-commit") { await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); stop.Cancel(); }
            Refused(await pending, PortalAdmissionOutcome.Cancelled);
        }
        Assert.Equal(phase == "after-commit" ? 1 : 0, await CountAsync());
        Assert.Equal("ADMISSION-REFRESH-CANARY", Encoding.UTF8.GetString(Refresh));
    }

    [Theory]
    [InlineData("missing")][InlineData("future")][InlineData("weakened")][InlineData("denied")]
    public async Task IncompatibleOrUnavailableStorageDoesNotProvisionStampOrAdmit(string mode)
    {
        var connection = _database.Connection; string? role = null;
        if (mode == "missing") connection = new NpgsqlConnectionStringBuilder(connection) { Database = "portal_missing_" + Guid.NewGuid().ToString("N") }.ConnectionString;
        if (mode == "future") await _database.ExecuteAsync("INSERT INTO portal_auth.\"__EFMigrationsHistory\" VALUES ('99999999999999_Unknown','10.0.13')");
        if (mode == "weakened") await _database.ExecuteAsync("ALTER TABLE portal_auth.portal_roots DROP CONSTRAINT ck_portal_roots_status; ALTER TABLE portal_auth.portal_roots ADD CONSTRAINT ck_portal_roots_status CHECK(status>=1)");
        if (mode == "denied")
        {
            role = "portal_test_" + Guid.NewGuid().ToString("N");
            await _database.ExecuteAsync($"CREATE ROLE {role} NOLOGIN; GRANT USAGE ON SCHEMA portal_auth TO {role}; GRANT SELECT ON ALL TABLES IN SCHEMA portal_auth TO {role}");
            connection = new NpgsqlConnectionStringBuilder(connection) { Options = $"-c role={role}" }.ConnectionString;
        }
        try
        {
            Refused(await AdmitAsync(new PortalRootAdmission(Options(connection: connection), _protector)), PortalAdmissionOutcome.Unavailable);
            Assert.Equal(0, await CountAsync());
            Assert.Equal(mode == "future" ? 5L : 4L, await _database.ScalarAsync("SELECT count(*) FROM portal_auth.\"__EFMigrationsHistory\""));
            if (mode == "missing") Assert.Equal(0L, await _database.ScalarAsync($"SELECT count(*) FROM pg_database WHERE datname='{new NpgsqlConnectionStringBuilder(connection).Database}'"));
        }
        finally { if (role is not null) await _database.ExecuteAsync($"DROP OWNED BY {role}; DROP ROLE {role}"); }
    }

    [Fact]
    public async Task SensitiveCallerLoggingAndSqlCommitFaultsExposeOnlyFixedResults()
    {
        var logs = new List<string>();
        DbContextOptions<PortalSessionDbContext> Logged(IInterceptor? fault = null)
        {
            var options = new DbContextOptionsBuilder<PortalSessionDbContext>(Options(fault)).EnableSensitiveDataLogging().EnableDetailedErrors().LogTo(logs.Add);
            return options.Options;
        }
        var service = new PortalRootAdmission(Logged(), _protector); var result = await AdmitAsync(service); var root = await RootAsync();
        var text = service.ToString() + result + result.Root + new PortalRootLimits();
        foreach (var fault in new IInterceptor[] { new WriteFault(), new CommitFault(false), new CommitFault(true) })
            text += await AdmitAsync(new PortalRootAdmission(Logged(fault), _protector));
        text += string.Join('\n', logs);
        foreach (var canary in new[] { Issuer, Subject, App, Encoding.UTF8.GetString(Refresh), Convert.ToHexString(Browser), Convert.ToBase64String(Browser),
            Convert.ToHexString(root.Id), Convert.ToHexString(root.Id).ToLowerInvariant(), root.AuthenticationEpoch, Convert.ToBase64String(root.RefreshEnvelope!), _database.Connection, "SYNTHETIC" })
            Assert.DoesNotContain(canary, text, StringComparison.Ordinal);
        Assert.Empty(logs);
    }

    [Fact]
    public async Task RestartKeepsAdmittedRootAndCapacityWithFreshServiceAndProtector()
    {
        var result = await AdmitAsync(); var original = await RootAsync(); var container = Environment.GetEnvironmentVariable("PORTAL_AUTH_TEST_CONTAINER"); Assert.False(string.IsNullOrEmpty(container));
        using var metadata = System.Text.Json.JsonDocument.Parse(await PortalSessionPersistenceTests.DockerAsync("inspect", container!)); var info = metadata.RootElement[0];
        Assert.Equal("true", info.GetProperty("Config").GetProperty("Labels").GetProperty("ruoyu.portal-auth-tests").GetString());
        var binding = info.GetProperty("NetworkSettings").GetProperty("Ports").GetProperty("5432/tcp")[0]; var connection = new NpgsqlConnectionStringBuilder(_database.Connection);
        Assert.Equal("127.0.0.1", binding.GetProperty("HostIp").GetString()); Assert.Equal(connection.Port.ToString(), binding.GetProperty("HostPort").GetString());
        Assert.StartsWith("sha256:", info.GetProperty("Image").GetString()); var start = await _database.ScalarAsync("SELECT pg_postmaster_start_time()");
        await PortalSessionPersistenceTests.DockerAsync("exec", "-u", "postgres", container!, "pg_ctl", "-D", "/var/lib/postgresql/data", "-m", "fast", "-w", "restart");
        Assert.NotEqual(start, await _database.ScalarAsync("SELECT pg_postmaster_start_time()"));
        Assert.True(PortalPayloadProtector.TryCreate(_directory, out var fresh));
        using (fresh)
        {
            Refused(await AdmitAsync(Service(Limits(1, 1, 1), protector: fresh)), PortalAdmissionOutcome.Capacity);
            var saved = await RootAsync(); Assert.Equal(original.RefreshEnvelope, saved.RefreshEnvelope);
            Assert.True(fresh!.TryUnprotect(Context(saved), saved.RefreshEnvelope, out var plain)); Assert.Equal(Refresh, plain); CryptographicOperations.ZeroMemory(plain!);
            Assert.False(fresh.TryUnprotect(Context(saved, "wrong"), saved.RefreshEnvelope, out _));
            var acquired = await Operations(fresh).AcquireAsync(result.Root!.RootId, Issuer, Subject, result.Root.AuthenticationEpoch, App);
            using var sent = await Operations(fresh).PrepareToSendAsync(acquired.Receipt!); Assert.Equal(Refresh, sent.Refresh);
        }
        Assert.Equal(1, await CountAsync());
    }

    private async Task WaitForAdmissionWaiterAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while ((long)(await _database.ScalarAsync("SELECT count(*) FROM pg_locks WHERE locktype='advisory' AND NOT granted AND database=(SELECT oid FROM pg_database WHERE datname=current_database())"))! == 0)
            await Task.Delay(10, timeout.Token);
    }
    private sealed class CommitGate : DbTransactionInterceptor
    {
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        { Entered.TrySetResult(); await Release.Task.WaitAsync(cancellationToken); return result; }
    }
    private sealed class CommitFault(bool after) : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        { if (!after) throw new InvalidOperationException("SYNTHETIC " + Issuer + Encoding.UTF8.GetString(Refresh)); return ValueTask.FromResult(result); }
        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
            => after ? Task.FromException(new InvalidOperationException("SYNTHETIC " + Subject)) : Task.CompletedTask;
    }
    private sealed class CommitCancellation(CancellationTokenSource stop) : DbTransactionInterceptor
    {
        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        { stop.Cancel(); return Task.CompletedTask; }
    }
    private sealed class WriteGate : DbCommandInterceptor
    {
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("INSERT INTO portal_auth.portal_roots", StringComparison.Ordinal))
            { Entered.TrySetResult(); await Release.Task.WaitAsync(cancellationToken); }
            return result;
        }
    }
    private sealed class WriteFault : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        { if (command.CommandText.Contains("INSERT INTO portal_auth.portal_roots", StringComparison.Ordinal)) throw new InvalidOperationException("SYNTHETIC " + Encoding.UTF8.GetString(Refresh)); return ValueTask.FromResult(result); }
    }
    private sealed class WriteCancellation(CancellationTokenSource stop) : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        { if (command.CommandText.Contains("INSERT INTO portal_auth.portal_roots", StringComparison.Ordinal)) { stop.Cancel(); cancellationToken.ThrowIfCancellationRequested(); } return ValueTask.FromResult(result); }
    }
}
