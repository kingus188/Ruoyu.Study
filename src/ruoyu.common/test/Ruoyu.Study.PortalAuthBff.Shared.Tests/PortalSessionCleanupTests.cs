using System.Data.Common;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Cleanup;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Admission;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Bindings;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Handoffs;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Operations;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Protection;
using Ruoyu.Study.PortalAuthBff.Shared.Tests.TestInfrastructure;
using Xunit;
using Xunit.Abstractions;
using Handoffs = Ruoyu.Study.PortalAuthBff.Shared.Sessions.Handoffs.PortalHandoffs;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

[Collection("Portal PostgreSQL")]
public sealed class PortalSessionCleanupTests(ITestOutputHelper output) : IAsyncLifetime
{
    private PortalPostgresDatabase _database = null!;
    private PortalPayloadProtector _protector = null!;
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "portal-cleanup-" + Guid.NewGuid().ToString("N"));
    private const string Issuer = " CLEANUP-ISSUER-界\0é ";
    private const string Subject = " CLEANUP-SUBJECT-界\0e\u0301 ";
    private static readonly byte[] Refresh = "CLEANUP-REFRESH-CANARY"u8.ToArray();
    private static readonly byte[] Response = "CLEANUP-VALIDATED-ACCESS-PROFILE-CANARY"u8.ToArray();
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
        var builder = new DbContextOptionsBuilder<PortalSessionDbContext>().UseNpgsql(connection ?? _database.Connection);
        if (interceptor is not null) builder.AddInterceptors(interceptor);
        return builder.Options;
    }
    private Handoffs Service(IInterceptor? interceptor = null, PortalHandoffLimits? limits = null) => new(Options(interceptor), _protector, limits);
    private PortalBindings Bindings(IInterceptor? interceptor = null) => new(Options(interceptor), _protector);
    private PortalRootOperations Operations(IInterceptor? interceptor = null) => new(Options(interceptor), _protector);
    private static string App(PortalKind portal) => portal.ToString().ToUpperInvariant();
    private async Task<byte[]> BrowserAsync()
    { using var result = await Bindings().BootstrapAsync(); Assert.Equal(PortalBindingOutcome.Success, result.Outcome); return result.Cookie!.ToArray(); }
    private async Task<PortalBindingResult> LoginAsync(byte[] browser, PortalKind portal = PortalKind.Student, string subject = Subject,
        IdentityTokenGrant grant = IdentityTokenGrant.Password, DateTime? deadline = null)
    {
        using var capture = await Bindings().CaptureAsync(browser, portal);
        var result = await Bindings().EstablishAsync(browser, capture.Slot!, Issuer, subject, App(portal), grant, Refresh, deadline ?? DateTime.UtcNow.AddMinutes(10));
        Assert.Equal(PortalBindingOutcome.Success, result.Outcome); return result;
    }
    private Task<PortalHandoffResult> InitiateAsync(byte[] browser, byte[] source, PortalKind from = PortalKind.Student, PortalKind to = PortalKind.Teacher, Handoffs? service = null, CancellationToken token = default)
        => (service ?? Service()).InitiateAsync(browser, source, from, Issuer, Subject, to, App(to), token);
    private Task<PortalHandoffResult> ClaimAsync(byte[] browser, byte[] source, byte[] handle, PortalKind target = PortalKind.Teacher, Handoffs? service = null, CancellationToken token = default)
        => (service ?? Service()).ClaimAsync(browser, source, handle, target, App(target), token);
    private Task<PortalHandoffResult> FinalizeAsync(byte[] browser, byte[] source, PortalHandoffReceipt receipt, PortalKind target = PortalKind.Teacher,
        Handoffs? service = null, DateTime? deadline = null, CancellationToken token = default)
        => (service ?? Service()).FinalizeAsync(browser, source, receipt, Issuer, Subject, target, App(target), deadline ?? DateTime.UtcNow.AddMinutes(20), Response, token);
    private async Task<(byte[] Handle, PortalHandoffReceipt Receipt)> ClaimedAsync(byte[] browser, byte[] source, PortalKind from = PortalKind.Student, PortalKind to = PortalKind.Teacher)
    {
        using var started = await InitiateAsync(browser, source, from, to); Assert.Equal(PortalHandoffOutcome.Success, started.Outcome);
        using var claim = await ClaimAsync(browser, source, started.Handle!, to); Assert.Equal(PortalHandoffOutcome.Success, claim.Outcome);
        return (started.Handle!.ToArray(), claim.Claim!);
    }
    private async Task SettleAsync(PortalHandoffReceipt claim, bool rotating = false)
    {
        using var sent = await Operations().PrepareToSendAsync(claim.Operation); Assert.Equal(PortalOperationOutcome.Success, sent.Outcome); Assert.NotEmpty(sent.Refresh!);
        using var settled = rotating ? await Operations().CompleteRotationAsync(claim.Operation, "CLEANUP-ROTATED-REFRESH"u8.ToArray()) : await Operations().CompleteCrossApplicationAsync(claim.Operation);
        Assert.Equal(PortalOperationOutcome.Success, settled.Outcome);
    }
    private async Task<PortalHandoffResult> CompletedAsync(byte[] browser, byte[] source, PortalKind from = PortalKind.Student, PortalKind to = PortalKind.Teacher, bool rotating = false)
    { var claim = await ClaimedAsync(browser, source, from, to); await SettleAsync(claim.Receipt, rotating); var result = await FinalizeAsync(browser, source, claim.Receipt, to); Assert.Equal(PortalHandoffOutcome.Success, result.Outcome); return result; }
    private Task<PortalBindingResult> LogoutAsync(byte[] browser, byte[] cookie, PortalKind portal = PortalKind.Student)
        => Bindings().InvalidateAsync(browser, cookie, portal, Issuer, Subject);
    private async Task<PortalHandoff> RowAsync(byte[] handle)
    { var digest = SHA256.HashData(handle); await using var db = _database.Context(); return await db.Handoffs.AsNoTracking().SingleAsync(h => h.HandleDigest == digest); }
    private async Task<PortalSlot> SlotAsync(byte[] browser, PortalKind portal = PortalKind.Teacher)
    { var digest = SHA256.HashData(browser); await using var db = _database.Context(); return await db.Slots.AsNoTracking().SingleAsync(s => s.ContextDigest == digest && s.Portal == portal); }
    private async Task<string> SnapshotAsync() => (string)(await _database.ScalarAsync("""
        SELECT (SELECT coalesce(jsonb_agg(to_jsonb(h) ORDER BY handle_digest),'[]')::text FROM portal_auth.portal_handoffs h) ||
        (SELECT coalesce(jsonb_agg(to_jsonb(s) ORDER BY context_digest,portal),'[]')::text FROM portal_auth.portal_slots s) ||
        (SELECT coalesce(jsonb_agg(to_jsonb(r) ORDER BY id),'[]')::text FROM portal_auth.portal_roots r) ||
        (SELECT coalesce(jsonb_agg(to_jsonb(o) ORDER BY root_id),'[]')::text FROM portal_auth.portal_root_operations o)
        """))!;
    private static void Refused(PortalHandoffResult result, PortalHandoffOutcome? outcome = null)
    {
        using (result) { if (outcome.HasValue) Assert.Equal(outcome.Value, result.Outcome); else Assert.NotEqual(PortalHandoffOutcome.Success, result.Outcome);
            Assert.Null(result.Handle); Assert.Null(result.Claim); Assert.Null(result.BindingCookie); Assert.Null(result.CompletionCookie); Assert.Null(result.Payload); }
    }

    private PortalSessionCleanup Cleanup(IInterceptor? interceptor = null) => new(Options(interceptor));
    private async Task ExpireHandlesAsync()
        => await _database.ExecuteAsync( """
            UPDATE portal_auth.portal_handoffs SET created_at=created_at-interval '2 minutes',
                handle_deadline=handle_deadline-interval '2 minutes',completed_at=completed_at-interval '2 minutes',
                completion_deadline=completion_deadline-interval '2 minutes'
            """);
    private async Task ExpireContextsAsync()
        => await _database.ExecuteAsync("UPDATE portal_auth.portal_browser_contexts SET created_at=created_at-interval '1 day',absolute_deadline=absolute_deadline-interval '1 day'");
    private async Task ExpireRootsAsync()
        => await _database.ExecuteAsync("UPDATE portal_auth.portal_roots SET created_at=created_at-interval '1 day',absolute_deadline=absolute_deadline-interval '1 day'");
    private async Task<long> CountAsync(string table) => (long)(await _database.ScalarAsync("SELECT count(*) FROM portal_auth." + table))!;
    private static void Success(PortalCleanupResult result) => Assert.Equal(PortalCleanupOutcome.Success, result.Outcome);

    [Theory]
    [InlineData(PortalKind.Student, false)][InlineData(PortalKind.Student, true)]
    [InlineData(PortalKind.Teacher, false)][InlineData(PortalKind.Teacher, true)]
    [InlineData(PortalKind.Assistant, false)][InlineData(PortalKind.Assistant, true)]
    public async Task RealThreePortalChainsReplenishRetainedCapacityWithoutResettingFences(PortalKind origin, bool reverse)
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser, origin);
        var source = login.Cookie!.ToArray(); var from = origin; long version = 1, fence = 0;
        var service = Service(limits: new PortalHandoffLimits { PerBrowser = 2, PerAccount = 2, Global = 2 });
        var contextDeadline = await _database.ScalarAsync("SELECT absolute_deadline FROM portal_auth.portal_browser_contexts");
        for (var hop = 0; hop < 12; hop++)
        {
            var target = (PortalKind)((((int)from - 1 + (reverse ? 2 : 1)) % 3) + 1);
            if (hop > 0 && hop % 2 == 0)
            {
                using var full = await InitiateAsync(browser, source, from, target, service); Assert.Equal(PortalHandoffOutcome.Capacity, full.Outcome);
                var before = await SnapshotAsync(); Success(await Cleanup().CleanupAsync()); Assert.Equal(before, await SnapshotAsync());
                await ExpireHandlesAsync(); var reclaimed = await Cleanup().CleanupAsync(2); Success(reclaimed);
                Assert.Equal(2, reclaimed.HandoffsDeleted); Assert.Equal(2, reclaimed.RowsChanged);
            }
            using var start = await InitiateAsync(browser, source, from, target, service); Assert.Equal(PortalHandoffOutcome.Success, start.Outcome);
            using var claimed = await ClaimAsync(browser, source, start.Handle!, target, service); Assert.Equal(PortalHandoffOutcome.Success, claimed.Outcome);
            Assert.True(claimed.Claim!.Operation.Fence > fence); fence = claimed.Claim.Operation.Fence;
            await SettleAsync(claimed.Claim, target == origin); if (target == origin) version++;
            using var done = await FinalizeAsync(browser, source, claimed.Claim, target, service); Assert.Equal(PortalHandoffOutcome.Success, done.Outcome);
            using var consumed = await service.ConsumeAsync(browser, done.BindingCookie!, done.CompletionCookie!, target);
            Assert.Equal(Response, consumed.Payload);
            source = done.BindingCookie!.ToArray(); from = target;
            await using var db = _database.Context(); var root = await db.Roots.SingleAsync();
            Assert.Equal(login.Root!.RootId, root.Id); Assert.Equal(login.Root.AuthenticationEpoch, root.AuthenticationEpoch);
            Assert.Equal(login.AbsoluteDeadline, root.AbsoluteDeadline); Assert.Equal(version, root.CredentialVersion);
            Assert.Equal(contextDeadline, await _database.ScalarAsync("SELECT absolute_deadline FROM portal_auth.portal_browser_contexts"));
        }
    }

    [Theory]
    [InlineData("pending")][InlineData("claimed")][InlineData("failed")][InlineData("cancelled")]
    [InlineData("completed")][InlineData("consumed")]
    public async Task EveryStateRetainsReplayMetadataUntilItsHorizon(string state)
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser);
        using var started = await InitiateAsync(browser, login.Cookie!);
        PortalHandoffReceipt? receipt = null;
        if (state != "pending")
        {
            using var claim = await ClaimAsync(browser, login.Cookie!, started.Handle!); receipt = claim.Claim!;
            if (state is "completed" or "consumed")
            {
                await SettleAsync(receipt); using var done = await FinalizeAsync(browser, login.Cookie!, receipt);
                if (state == "consumed") using (await Service().ConsumeAsync(browser, done.BindingCookie!, done.CompletionCookie!, PortalKind.Teacher)) { }
            }
            else
            {
                using (await Operations().FailAsync(receipt.Operation)) { }
                if (state is "failed" or "cancelled") using (await Service().FailAsync(receipt, state == "cancelled")) { }
            }
        }
        var before = await SnapshotAsync(); var retained = await Cleanup().CleanupAsync(); Success(retained); Assert.Equal(0, retained.RowsChanged); Assert.Equal(before, await SnapshotAsync());
        await ExpireHandlesAsync(); var deleted = await Cleanup().CleanupAsync(); Success(deleted); Assert.Equal(1, deleted.HandoffsDeleted);
        Assert.Equal(0, await CountAsync("portal_handoffs")); Assert.Equal(receipt is null ? 0 : 1, await CountAsync("portal_root_operations"));
        Refused(await ClaimAsync(browser, login.Cookie!, started.Handle!));
        if (receipt is not null) { using var late = await Operations().PrepareToSendAsync(receipt.Operation); Assert.Null(late.Refresh); }
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task BothDeadlineOrderingsPreserveValidResultAndClearOnlyExpiredCiphertext(bool completionFirst)
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser);
        using var done = await CompletedAsync(browser, login.Cookie!);
        if (completionFirst)
            await _database.ExecuteAsync("UPDATE portal_auth.portal_handoffs SET created_at=clock_timestamp()-interval '30 seconds',handle_deadline=clock_timestamp()+interval '20 seconds',completed_at=clock_timestamp()-interval '1 second',completion_deadline=clock_timestamp()-interval '1 microsecond'");
        else await _database.ExecuteAsync("UPDATE portal_auth.portal_handoffs SET created_at=clock_timestamp()-interval '40 seconds',handle_deadline=clock_timestamp()-interval '1 second',completed_at=clock_timestamp()-interval '30 seconds',completion_deadline=clock_timestamp()+interval '20 seconds'");
        var first = await Cleanup().CleanupAsync(); Success(first); Assert.Equal(0, first.HandoffsDeleted);
        Assert.Equal(completionFirst ? 1 : 0, first.CompletionsCleared);
        await using (var db = _database.Context()) { var h = await db.Handoffs.SingleAsync(); Assert.Equal(completionFirst, h.Consumed); Assert.Equal(completionFirst, h.CompletionEnvelope is null); }
        if (!completionFirst)
        {
            using (await LogoutAsync(browser, login.Cookie!)) { }
            using var consumed = await Service().ConsumeAsync(browser, done.BindingCookie!, done.CompletionCookie!, PortalKind.Teacher);
            Assert.Equal(PortalHandoffOutcome.Success, consumed.Outcome); Assert.Equal(Response, consumed.Payload);
        }
        await ExpireHandlesAsync(); Success(await Cleanup().CleanupAsync()); Assert.Equal(0, await CountAsync("portal_handoffs"));
        Refused(await Service().ConsumeAsync(browser, done.BindingCookie!, done.CompletionCookie!, PortalKind.Teacher));
    }

    [Theory]
    [InlineData("prepared")][InlineData("cross")][InlineData("rotation")][InlineData("different")]
    public async Task UnresolvedAuthorityAndAssociationSurviveUntilActualRecovery(string mode)
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser);
        var source = login.Cookie!; var from = PortalKind.Student; var target = PortalKind.Teacher;
        if (mode == "rotation") { using var transfer = await CompletedAsync(browser, source); source = transfer.BindingCookie!.ToArray(); from = PortalKind.Teacher; target = PortalKind.Student; await ExpireHandlesAsync(); Success(await Cleanup().CleanupAsync()); }
        var claimed = await ClaimedAsync(browser, source, from, target); var operation = claimed.Receipt.Operation;
        if (mode == "different")
        {
            using (await Operations().FailAsync(operation)) { }
            using var next = await Operations().AcquireAsync(login.Root!.RootId, Issuer, Subject, login.Root.AuthenticationEpoch, "OTHER"); operation = next.Receipt!;
        }
        if (mode is "cross" or "rotation") using (await Operations().PrepareToSendAsync(operation)) { }
        using (await Service().FailAsync(claimed.Receipt, true)) { }
        await ExpireHandlesAsync();
        // The worker lease is still live: only the retained handoff guard can refuse this prepared send.
        var guarded = await SnapshotAsync(); Success(await Cleanup().CleanupAsync()); Assert.Equal(guarded, await SnapshotAsync());
        using (var beforeLeaseExpiry = await Operations().PrepareToSendAsync(claimed.Receipt.Operation)) Assert.Null(beforeLeaseExpiry.Refresh);
        await _database.ExecuteAsync("UPDATE portal_auth.portal_root_operations SET created_at=created_at-interval '2 minutes',recovery_deadline=recovery_deadline-interval '2 minutes'");
        var before = await SnapshotAsync(); Success(await Cleanup().CleanupAsync()); Assert.Equal(before, await SnapshotAsync());
        using var refused = await Operations().PrepareToSendAsync(claimed.Receipt.Operation); Assert.Null(refused.Refresh);
        Assert.Equal(PortalOperationOutcome.Success, await Operations().RecoverAsync());
        var deleted = await Cleanup().CleanupAsync(); Success(deleted); Assert.Equal(1, deleted.HandoffsDeleted);
        await using var db = _database.Context(); var root = await db.Roots.SingleAsync(); var marker = await db.Operations.SingleAsync();
        Assert.Equal(mode == "rotation" ? PortalRootStatus.Unusable : PortalRootStatus.Active, root.Status);
        Assert.Equal(mode == "rotation" ? PortalOperationState.Unsafe : mode == "cross" ? PortalOperationState.Failed : PortalOperationState.Aborted, marker.State);
        Assert.Equal(1, root.CredentialVersion); Assert.NotNull(root.RefreshEnvelope);
        using var late = await Operations().CompleteCrossApplicationAsync(operation); Assert.Equal(PortalOperationOutcome.Stale, late.Outcome);
    }

    [Theory]
    [InlineData(PortalRootStatus.Active)][InlineData(PortalRootStatus.Unusable)][InlineData(PortalRootStatus.Revoked)]
    public async Task LiveContextsKeepSlotsAndTerminalMarkersWhileExpiredRootCiphertextIsCleared(PortalRootStatus status)
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser);
        using var op = await Operations().AcquireAsync(login.Root!.RootId, Issuer, Subject, login.Root.AuthenticationEpoch, "OTHER");
        using (await Operations().FailAsync(op.Receipt!)) { }
        await _database.ExecuteAsync("UPDATE portal_auth.portal_roots SET status=@status", new NpgsqlParameter("status", (int)status));
        var before = await SnapshotAsync(); Success(await Cleanup().CleanupAsync()); Assert.Equal(before, await SnapshotAsync());
        var slot = await SlotAsync(browser, PortalKind.Student); await ExpireRootsAsync();
        var cleared = await Cleanup().CleanupAsync(); Success(cleared); Assert.Equal(1, cleared.RefreshesCleared); Assert.Equal(0, cleared.RootsDeleted);
        await using (var db = _database.Context()) { var root = await db.Roots.SingleAsync(); Assert.Null(root.RefreshEnvelope); Assert.Equal(status == PortalRootStatus.Active ? PortalRootStatus.Unusable : status, root.Status); Assert.Equal(op.Receipt!.Fence, (await db.Operations.SingleAsync()).Fence); }
        Assert.Equal(slot.Generation, (await SlotAsync(browser, PortalKind.Student)).Generation);
        await ExpireContextsAsync(); var removed = await Cleanup().CleanupAsync(); Success(removed);
        Assert.Equal(1, removed.ContextsDeleted); Assert.Equal(3, removed.SlotsDeleted); Assert.Equal(1, removed.RootsDeleted); Assert.Equal(1, removed.MarkersDeleted);
        using var old = await Bindings().ResolveAsync(browser, login.Cookie!, PortalKind.Student, Issuer, Subject); Assert.NotEqual(PortalBindingOutcome.Success, old.Outcome);
        using var fresh = await LoginAsync(await BrowserAsync()); Assert.NotEqual(login.Root.RootId, fresh.Root!.RootId);
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task ExpiredOrphanWithStandaloneOperationDoesNotPreventAnonymousContextDeletion(bool unresolved)
    {
        var browser = await BrowserAsync();
        var admission = new PortalRootAdmission(Options(), _protector);
        var orphan = await admission.AdmitAsync(Issuer, Subject, "STUDENT", SHA256.HashData(browser), IdentityTokenGrant.Password, Refresh, DateTime.UtcNow.AddMinutes(10));
        using var op = await Operations().AcquireAsync(orphan.Root!.RootId, Issuer, Subject, orphan.Root.AuthenticationEpoch, "OTHER");
        if (!unresolved) using (await Operations().FailAsync(op.Receipt!)) { }
        await ExpireContextsAsync(); await ExpireRootsAsync(); var clean = await Cleanup().CleanupAsync(); Success(clean);
        Assert.Equal(1, clean.ContextsDeleted); Assert.Equal(unresolved ? 0 : 1, clean.RootsDeleted);
        Assert.Equal(unresolved ? 1 : 0, await CountAsync("portal_root_operations"));
        if (unresolved)
        {
            await _database.ExecuteAsync("UPDATE portal_auth.portal_root_operations SET created_at=created_at-interval '1 day',recovery_deadline=recovery_deadline-interval '1 day'");
            Assert.Equal(PortalOperationOutcome.Success, await Operations().RecoverAsync());
            Success(await Cleanup().CleanupAsync()); Assert.Equal(0, await CountAsync("portal_roots"));
        }
        using var late = await Operations().PrepareToSendAsync(op.Receipt!); Assert.Null(late.Refresh);
    }

    [Theory]
    [InlineData(-1)][InlineData(0)][InlineData(1001)][InlineData(int.MaxValue)]
    public async Task InvalidBoundsCannotTouchStorage(int batch)
    {
        var result = await Cleanup(new ReaderFault("SELECT")).CleanupAsync(batch);
        Assert.Equal(PortalCleanupOutcome.Invalid, result.Outcome); Assert.Equal(0, result.Candidates); Assert.Equal(0, result.RowsChanged);
    }

    [Theory]
    [InlineData(1)][InlineData(100)][InlineData(1000)]
    public async Task PhaseCountsAndCapacityAreBoundedAndReclaimed(int batch)
    {
        var binding = new PortalBindings(Options(), _protector, new PortalBindingLimits { Contexts = 2, Slots = 6 }, new PortalRootLimits { PerBrowser = 1, PerAccount = 2, Global = 2 });
        using var first = await binding.BootstrapAsync(); using var second = await binding.BootstrapAsync();
        using var one = await LoginAsync(first.Cookie!); using var two = await LoginAsync(second.Cookie!);
        using var denied = await binding.BootstrapAsync(); Assert.Equal(PortalBindingOutcome.Capacity, denied.Outcome);
        using var h1 = await InitiateAsync(first.Cookie!, one.Cookie!); using var h2 = await InitiateAsync(second.Cookie!, two.Cookie!);
        await ExpireHandlesAsync(); await ExpireContextsAsync(); await ExpireRootsAsync();
        var result = await Cleanup().CleanupAsync(batch); Success(result);
        Assert.InRange(result.Candidates, 1, 3 * batch); Assert.InRange(result.RowsChanged, 1, 7 * batch);
        Assert.Equal(Math.Min(2, batch), result.HandoffsDeleted); Assert.Equal(Math.Min(2, batch), result.ContextsDeleted);
        Success(await Cleanup().CleanupAsync()); Assert.Equal(0, await CountAsync("portal_roots")); Assert.Equal(0, await CountAsync("portal_slots"));
        using var next = await binding.BootstrapAsync(); Assert.Equal(PortalBindingOutcome.Success, next.Outcome);
        using var capture = await binding.CaptureAsync(next.Cookie!, PortalKind.Student);
        using var established = await binding.EstablishAsync(next.Cookie!, capture.Slot!, Issuer, Subject, "STUDENT", IdentityTokenGrant.Password, Refresh, DateTime.UtcNow.AddMinutes(10));
        Assert.Equal(PortalBindingOutcome.Success, established.Outcome);
    }

    [Theory]
    [InlineData("root")][InlineData("marker")][InlineData("context")][InlineData("slot")][InlineData("handle")]
    public async Task MoreThanBatchLockedHintsNeverStarveLaterEligibleWork(string kind)
    {
        for (var i = 0; i < 4; i++)
        {
            var browser = await BrowserAsync(); using var login = await LoginAsync(browser);
            var claim = await ClaimedAsync(browser, login.Cookie!); using (await Operations().FailAsync(claim.Receipt.Operation)) { }
        }
        await ExpireHandlesAsync();
        if (kind is "context" or "slot") Success(await Cleanup().CleanupAsync());
        await ExpireContextsAsync(); await ExpireRootsAsync();
        await using var connection = new NpgsqlConnection(_database.Connection); await connection.OpenAsync(); await using var transaction = await connection.BeginTransactionAsync();
        var sql = kind switch
        {
            "root" => "SELECT id FROM portal_auth.portal_roots WHERE id IN (SELECT root_id FROM portal_auth.portal_handoffs ORDER BY handle_digest LIMIT 3) ORDER BY id FOR UPDATE",
            "marker" => "SELECT root_id FROM portal_auth.portal_root_operations WHERE root_id IN (SELECT root_id FROM portal_auth.portal_handoffs ORDER BY handle_digest LIMIT 3) ORDER BY root_id FOR UPDATE",
            "context" => "SELECT digest FROM portal_auth.portal_browser_contexts ORDER BY digest LIMIT 3 FOR UPDATE",
            "slot" => "SELECT context_digest FROM portal_auth.portal_slots WHERE portal=1 ORDER BY context_digest LIMIT 3 FOR UPDATE",
            _ => "SELECT handle_digest FROM portal_auth.portal_handoffs ORDER BY handle_digest LIMIT 3 FOR UPDATE"
        };
        await using (var command = new NpgsqlCommand(sql, connection, transaction)) await command.ExecuteNonQueryAsync();
        var result = await Cleanup().CleanupAsync(1).WaitAsync(TimeSpan.FromSeconds(10)); Success(result);
        if (kind is "root" or "marker" or "handle") Assert.Equal(1, result.HandoffsDeleted);
        else Assert.Equal(1, result.ContextsDeleted);
        Assert.True(result.RowsChanged > 0); Assert.InRange(result.Candidates, 1, 3); Assert.True(result.Skipped > 0);
        await transaction.RollbackAsync(); Success(await Cleanup().CleanupAsync());
        Assert.Equal(0, await CountAsync("portal_handoffs")); Assert.Equal(0, await CountAsync("portal_browser_contexts")); Assert.Equal(0, await CountAsync("portal_roots"));
    }

    [Theory]
    [InlineData(PortalKind.Student)][InlineData(PortalKind.Teacher)][InlineData(PortalKind.Assistant)]
    public async Task DefaultCapacityLockedSlotPrefixReachesTailOnRepeatedBoundedCalls(PortalKind lockedPortal)
    {
        // This is a contention fixture, not a synthetic login/switch success. Keep every real constraint.
        var capacity = new PortalBindingLimits().Contexts;
        Assert.Equal(10000, capacity);
        await _database.ExecuteAsync("""
            WITH stamp AS (SELECT date_trunc('second',clock_timestamp()) AS now)
            INSERT INTO portal_auth.portal_browser_contexts(digest,established,created_at,updated_at,absolute_deadline)
            SELECT decode(lpad(to_hex(i),64,'0'),'hex'),false,now-interval '2 minutes',now-interval '1 minute',now-interval '1 minute'
            FROM generate_series(1,@capacity) AS i CROSS JOIN stamp;
            INSERT INTO portal_auth.portal_slots(context_digest,portal,generation,status,created_at,updated_at)
            SELECT digest,p,1,1,created_at,updated_at FROM portal_auth.portal_browser_contexts CROSS JOIN generate_series(1,3) AS p
            """, new NpgsqlParameter("capacity", capacity));
        Assert.Equal(new PortalBindingLimits().Slots, await CountAsync("portal_slots"));
        await using var connection = new NpgsqlConnection(_database.Connection);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var command = new NpgsqlCommand("""
            SELECT context_digest FROM portal_auth.portal_slots WHERE portal=@portal
            ORDER BY context_digest LIMIT @prefix FOR UPDATE
            """, connection, transaction))
        {
            command.Parameters.AddWithValue("portal", (int)lockedPortal);
            command.Parameters.AddWithValue("prefix", capacity - 1);
            await command.ExecuteNonQueryAsync();
        }
        for (var call = 0; call < 2; call++)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var result = await Cleanup().CleanupAsync(1).WaitAsync(TimeSpan.FromSeconds(35));
            output.WriteLine($"{lockedPortal} call {call + 1}: {watch.Elapsed.TotalSeconds:F3}s, {result.Skipped} skipped, {result.ContextsDeleted} deleted, {result.Outcome}.");
            Success(result); Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30));
            Assert.Equal(capacity - 1, result.Skipped);
            Assert.Equal(1, result.Candidates); Assert.Equal(1, result.ContextsDeleted);
            Assert.Equal(3, result.SlotsDeleted); Assert.Equal(4, result.RowsChanged);
            Assert.Equal(capacity - 1, await CountAsync("portal_browser_contexts"));
            Assert.Equal(3 * (capacity - 1), await CountAsync("portal_slots"));
            Assert.Equal(0L, await _database.ScalarAsync("SELECT count(*) FROM portal_auth.portal_slots WHERE generation<>1 OR status<>1 OR root_id IS NOT NULL"));
            if (call == 0)
            {
                // Replenish only the unlocked tail; retain the exact same 9,999 locks for the next call.
                await _database.ExecuteAsync("""
                    WITH stamp AS (SELECT date_trunc('second',clock_timestamp()) AS now)
                    INSERT INTO portal_auth.portal_browser_contexts(digest,established,created_at,updated_at,absolute_deadline)
                    SELECT decode(lpad(to_hex(@tail),64,'0'),'hex'),false,now-interval '2 minutes',now-interval '1 minute',now-interval '1 minute' FROM stamp;
                    INSERT INTO portal_auth.portal_slots(context_digest,portal,generation,status,created_at,updated_at)
                    SELECT digest,p,1,1,created_at,updated_at FROM portal_auth.portal_browser_contexts CROSS JOIN generate_series(1,3) AS p
                    WHERE digest=decode(lpad(to_hex(@tail),64,'0'),'hex')
                    """, new NpgsqlParameter("tail", capacity + 1));
            }
        }
    }

    [Fact]
    public async Task SkippedCandidateReleasesAllRowLocksBeforeTheNextHint()
    {
        for (var i = 0; i < 2; i++)
        {
            using var login = await LoginAsync(await BrowserAsync());
            using var operation = await Operations().AcquireAsync(login.Root!.RootId, Issuer, Subject, login.Root.AuthenticationEpoch, "OTHER");
            using (await Operations().FailAsync(operation.Receipt!)) { }
        }
        await ExpireContextsAsync(); await ExpireRootsAsync();
        await using var held = new NpgsqlConnection(_database.Connection); await held.OpenAsync();
        await using var heldTransaction = await held.BeginTransactionAsync();
        await using (var command = new NpgsqlCommand("""
            SELECT context_digest FROM portal_auth.portal_slots WHERE portal=2 ORDER BY context_digest LIMIT 1 FOR UPDATE
            """, held, heldTransaction)) await command.ExecuteNonQueryAsync();
        var gate = new HintGate();
        var pending = Cleanup(gate).CleanupAsync(1);
        try
        {
            await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            // The first context acquired its root/marker/context and two free slots before skipping.
            // A fresh connection must acquire all of those while cleanup's schema transaction is still open.
            await using var probe = new NpgsqlConnection(_database.Connection); await probe.OpenAsync();
            await using var probeTransaction = await probe.BeginTransactionAsync();
            await using var command = new NpgsqlCommand("""
                SELECT id FROM portal_auth.portal_roots ORDER BY id FOR UPDATE NOWAIT;
                SELECT root_id FROM portal_auth.portal_root_operations ORDER BY root_id FOR UPDATE NOWAIT;
                SELECT digest FROM portal_auth.portal_browser_contexts ORDER BY digest FOR UPDATE NOWAIT;
                SELECT context_digest FROM portal_auth.portal_slots WHERE portal<>2 ORDER BY context_digest,portal FOR UPDATE NOWAIT
                """, probe, probeTransaction);
            await command.ExecuteNonQueryAsync();
        }
        finally { gate.Release.TrySetResult(); }
        var result = await pending; Success(result); Assert.Equal(1, result.ContextsDeleted); Assert.True(result.Skipped > 0);
    }

    [Fact]
    public async Task UnresolvedPrefixDoesNotConsumeEligibleBatch()
    {
        for (var i = 0; i < 4; i++)
        {
            var browser = await BrowserAsync(); using var login = await LoginAsync(browser);
            var claimed = await ClaimedAsync(browser, login.Cookie!);
            if (i == 3) using (await Operations().FailAsync(claimed.Receipt.Operation)) { }
        }
        await ExpireHandlesAsync(); await ExpireContextsAsync(); await ExpireRootsAsync();
        var result = await Cleanup().CleanupAsync(1); Success(result);
        Assert.Equal(1, result.HandoffsDeleted); Assert.Equal(1, result.ContextsDeleted); Assert.Equal(1, result.RootsDeleted);
        Assert.Equal(3, await CountAsync("portal_root_operations")); Assert.Equal(3, await CountAsync("portal_roots"));
    }

    [Theory]
    [InlineData("handle")][InlineData("context")][InlineData("root")]
    public async Task TwoWorkersReleaseEachAggregateAtMostOnce(string phase)
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser);
        var claimed = await ClaimedAsync(browser, login.Cookie!); using (await Operations().FailAsync(claimed.Receipt.Operation)) { }
        await ExpireHandlesAsync();
        if (phase != "handle") { await ExpireContextsAsync(); await ExpireRootsAsync(); }
        var gate = new CommandGate(phase == "handle" ? "DELETE FROM portal_auth.portal_handoffs" : phase == "context" ? "DELETE FROM portal_auth.portal_slots" : "DELETE FROM portal_auth.portal_roots", true);
        var first = Cleanup(gate).CleanupAsync(); await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var second = await Cleanup().CleanupAsync().WaitAsync(TimeSpan.FromSeconds(5)); Success(second);
        gate.Release.TrySetResult(); var winner = await first; Success(winner);
        Assert.Equal(1, winner.HandoffsDeleted + second.HandoffsDeleted);
        if (phase != "handle") { Assert.Equal(1, winner.ContextsDeleted + second.ContextsDeleted); Assert.Equal(1, winner.RootsDeleted + second.RootsDeleted); Assert.Equal(3, winner.SlotsDeleted + second.SlotsDeleted); Assert.Equal(1, winner.MarkersDeleted + second.MarkersDeleted); }
    }

    [Theory]
    [InlineData("DELETE FROM portal_auth.portal_handoffs")]
    [InlineData("DELETE FROM portal_auth.portal_slots")]
    [InlineData("DELETE FROM portal_auth.portal_browser_contexts")]
    [InlineData("DELETE FROM portal_auth.portal_root_operations")]
    [InlineData("DELETE FROM portal_auth.portal_roots")]
    public async Task SqlFaultAfterEachDestructiveStepPreservesWholeCandidates(string statement)
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser);
        var claimed = await ClaimedAsync(browser, login.Cookie!); using (await Operations().FailAsync(claimed.Receipt.Operation)) { }
        await ExpireHandlesAsync(); await ExpireContextsAsync(); await ExpireRootsAsync();
        var result = await Cleanup(new AfterCommandFault(statement)).CleanupAsync(); Assert.Equal(PortalCleanupOutcome.Unavailable, result.Outcome);
        var handlePhase = statement.Contains("portal_handoffs"); var contextPhase = statement.Contains("portal_slots") || statement.Contains("portal_browser_contexts");
        Assert.Equal(handlePhase ? 0 : 1, result.HandoffsDeleted); Assert.Equal(handlePhase || contextPhase ? 0 : 1, result.ContextsDeleted);
        Assert.Equal(handlePhase ? 1 : 0, await CountAsync("portal_handoffs"));
        Assert.Equal(handlePhase || contextPhase ? 3 : 0, await CountAsync("portal_slots"));
        Assert.Equal(handlePhase || contextPhase ? 1 : 0, await CountAsync("portal_browser_contexts"));
        Assert.Equal(1, await CountAsync("portal_roots")); Assert.Equal(1, await CountAsync("portal_root_operations"));
        Assert.Equal(0, result.RootsDeleted); Success(await Cleanup().CleanupAsync()); Assert.Equal(0, await CountAsync("portal_roots"));
    }

    [Theory]
    [InlineData("before")][InlineData("after")][InlineData("dispose")][InlineData("cancel-before")][InlineData("cancel-during")][InlineData("cancel-after")]
    public async Task FaultsAndCancellationNeverConfirmUnknownCommits(string mode)
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser); using var started = await InitiateAsync(browser, login.Cookie!); await ExpireHandlesAsync();
        using var stop = new CancellationTokenSource();
        IInterceptor? interceptor = mode switch { "before" => new CommitFault(false), "after" => new CommitFault(true), "dispose" => new DisposeFault(), "cancel-after" => new CommitCancellation(stop), "cancel-during" => new CommandCancellation("DELETE FROM portal_auth.portal_handoffs", stop), _ => null };
        if (mode == "cancel-before") stop.Cancel();
        var result = await Cleanup(interceptor).CleanupAsync(cancellationToken: stop.Token);
        Assert.Equal(mode.StartsWith("cancel") ? PortalCleanupOutcome.Cancelled : PortalCleanupOutcome.Unavailable, result.Outcome);
        var committed = mode is "after" or "dispose" or "cancel-after";
        Assert.Equal(committed ? 0 : 1, await CountAsync("portal_handoffs"));
        Assert.Equal(mode == "cancel-after" ? 1 : 0, result.HandoffsDeleted); // Acknowledged commit, even when later cancelled, is confirmed.
        Success(await Cleanup().CleanupAsync()); Assert.Equal(0, await CountAsync("portal_handoffs")); Refused(await ClaimAsync(browser, login.Cookie!, started.Handle!));
    }

    [Theory]
    [InlineData("SELECT")][InlineData("DELETE")][InlineData("UPDATE")]
    public async Task DeniedPermissionsFailClosedWithSafeOutput(string permission)
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser); using var done = await CompletedAsync(browser, login.Cookie!);
        await ExpireHandlesAsync();
        if (permission == "UPDATE") using (await Operations().AcquireAsync(login.Root!.RootId, Issuer, Subject, login.Root.AuthenticationEpoch, "OTHER")) { }
        var role = "cleanup_role_" + Guid.NewGuid().ToString("N");
        await _database.ExecuteAsync($"CREATE ROLE {role}; GRANT USAGE ON SCHEMA portal_auth TO {role}; GRANT SELECT,UPDATE,DELETE ON ALL TABLES IN SCHEMA portal_auth TO {role}; REVOKE {permission} ON ALL TABLES IN SCHEMA portal_auth FROM {role}");
        try
        {
            var before = await SnapshotAsync(); var options = Options(connection: new NpgsqlConnectionStringBuilder(_database.Connection) { Options = $"-c role={role}" }.ConnectionString);
            var result = await new PortalSessionCleanup(options).CleanupAsync(); Assert.Equal(PortalCleanupOutcome.Unavailable, result.Outcome);
            Assert.Equal(0, result.RowsChanged); Assert.Equal(before, await SnapshotAsync());
        }
        finally { await _database.ExecuteAsync($"DROP OWNED BY {role}; DROP ROLE {role}"); }
    }

    [Theory]
    [InlineData("history")][InlineData("constraint")][InlineData("table")][InlineData("database")]
    public async Task SchemaAndMissingDatabaseNeverProvisionOrDelete(string mode)
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser); await ExpireRootsAsync();
        var options = Options();
        if (mode == "history") await _database.ExecuteAsync("INSERT INTO portal_auth.\"__EFMigrationsHistory\" VALUES ('99999999999999_Unknown','10.0.0')");
        if (mode == "constraint") await _database.ExecuteAsync("ALTER TABLE portal_auth.portal_roots DROP CONSTRAINT ck_portal_roots_status");
        if (mode == "table") await _database.ExecuteAsync("ALTER TABLE portal_auth.portal_handoffs RENAME TO wrong_table");
        var missing = "cleanup_missing_" + Guid.NewGuid().ToString("N");
        if (mode == "database") options = Options(connection: new NpgsqlConnectionStringBuilder(_database.Connection) { Database = missing }.ConnectionString);
        var result = await new PortalSessionCleanup(options).CleanupAsync(); Assert.Equal(PortalCleanupOutcome.Unavailable, result.Outcome); Assert.Equal(0, result.RowsChanged);
        Assert.Equal(1, await CountAsync("portal_roots")); Assert.Equal(0L, await _database.ScalarAsync($"SELECT count(*) FROM pg_database WHERE datname='{missing}'"));
    }

    [Fact]
    public async Task KeyIndependentCleanupSurvivesPostgresRestartAndLeaksNoCanaries()
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser); using var completed = await CompletedAsync(browser, login.Cookie!);
        await ExpireHandlesAsync(); await ExpireContextsAsync(); await ExpireRootsAsync();
        _protector.Dispose(); foreach (var path in Directory.GetFiles(_directory)) File.Delete(path);
        var container = Environment.GetEnvironmentVariable("PORTAL_AUTH_TEST_CONTAINER"); Assert.False(string.IsNullOrEmpty(container));
        var start = new System.Diagnostics.ProcessStartInfo("docker") { RedirectStandardOutput=true, RedirectStandardError=true };
        foreach (var arg in new[] { "exec", "-u", "postgres", container!, "pg_ctl", "-D", "/var/lib/postgresql/data", "-m", "fast", "-w", "restart" }) start.ArgumentList.Add(arg);
        using var process = System.Diagnostics.Process.Start(start)!; await process.WaitForExitAsync(); Assert.Equal(0, process.ExitCode);
        var messages = new List<string>(); var options = new DbContextOptionsBuilder<PortalSessionDbContext>(Options()).EnableSensitiveDataLogging().EnableDetailedErrors().LogTo(messages.Add).Options;
        var cleanup = new PortalSessionCleanup(options); var result = await cleanup.CleanupAsync(); Success(result);
        Assert.Equal(1, result.HandoffsDeleted); Assert.Equal(1, result.RootsDeleted); Assert.Equal(1, result.ContextsDeleted); Assert.Empty(messages);
        Assert.Equal(nameof(PortalSessionCleanup), cleanup.ToString()); Assert.Equal(nameof(PortalCleanupResult), result.ToString());
        Assert.DoesNotContain("CLEANUP-", System.Text.Json.JsonSerializer.Serialize(result));
        Success(await new PortalSessionCleanup(Options()).CleanupAsync());
    }
    [Theory]
    [InlineData("acquire")][InlineData("prepare")][InlineData("rotation")][InlineData("readback")][InlineData("recover")]
    [InlineData("initiate")][InlineData("claim")][InlineData("finalize")][InlineData("consume")][InlineData("logout")][InlineData("replace")]
    public async Task CleanupDuringRealServiceCommitPreservesCurrentAuthorityAndIndependentWork(string phase)
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser);
        using var previous = await CompletedAsync(browser, login.Cookie!); await ExpireHandlesAsync();
        var unrelated = await BrowserAsync(); using var other = await LoginAsync(unrelated, subject: "UNRELATED-ACCOUNT");
        PortalHandoffReceipt? claim = null; byte[]? handle = null; PortalHandoffResult? completed = null;
        if (phase is "prepare" or "rotation" or "readback" or "recover" or "finalize" or "consume")
        {
            var target = phase == "rotation" ? PortalKind.Student : PortalKind.Assistant;
            var from = phase == "rotation" ? PortalKind.Teacher : PortalKind.Student;
            var source = phase == "rotation" ? previous.BindingCookie! : login.Cookie!;
            var captured = await ClaimedAsync(browser, source, from, target); claim = captured.Receipt;
            if (phase is "rotation" or "recover") using (await Operations().PrepareToSendAsync(claim.Operation)) { }
            if (phase is "finalize" or "consume" or "readback") await SettleAsync(claim);
            if (phase == "consume") completed = await FinalizeAsync(browser, login.Cookie!, claim, PortalKind.Assistant);
            if (phase == "recover") await _database.ExecuteAsync("UPDATE portal_auth.portal_root_operations SET created_at=created_at-interval '2 minutes',recovery_deadline=recovery_deadline-interval '2 minutes'");
        }
        if (phase == "claim") { using var started = await InitiateAsync(browser, login.Cookie!, to: PortalKind.Assistant); handle = started.Handle!.ToArray(); }
        using var capture = await Bindings().CaptureAsync(browser, PortalKind.Student);
        var gate = new CommitGate();
        async Task ActAsync()
        {
            if (phase == "acquire") { using var r = await Operations(gate).AcquireAsync(login.Root!.RootId, Issuer, Subject, login.Root.AuthenticationEpoch, "ASSISTANT"); Assert.Equal(PortalOperationOutcome.Success, r.Outcome); }
            if (phase == "prepare") { using var r = await Operations(gate).PrepareToSendAsync(claim!.Operation); Assert.Equal(Refresh, r.Refresh); }
            if (phase == "rotation") { using var r = await Operations(gate).CompleteRotationAsync(claim!.Operation, "REPLACEMENT"u8.ToArray()); Assert.Equal(PortalOperationOutcome.Success, r.Outcome); }
            if (phase == "readback") { using var r = await Operations(gate).ReadAsync(claim!.Operation); Assert.Equal(PortalOperationState.Succeeded, r.State); }
            if (phase == "recover") Assert.Equal(PortalOperationOutcome.Success, await Operations(gate).RecoverAsync());
            if (phase == "initiate") { using var r = await InitiateAsync(browser, login.Cookie!, to: PortalKind.Assistant, service: Service(gate)); Assert.Equal(PortalHandoffOutcome.Success, r.Outcome); }
            if (phase == "claim") { using var r = await ClaimAsync(browser, login.Cookie!, handle!, PortalKind.Assistant, Service(gate)); Assert.Equal(PortalHandoffOutcome.Success, r.Outcome); }
            if (phase == "finalize") { using var r = await FinalizeAsync(browser, login.Cookie!, claim!, PortalKind.Assistant, Service(gate)); Assert.Equal(PortalHandoffOutcome.Success, r.Outcome); }
            if (phase == "consume") { using var r = await Service(gate).ConsumeAsync(browser, completed!.BindingCookie!, completed.CompletionCookie!, PortalKind.Assistant); Assert.Equal(Response, r.Payload); }
            if (phase == "logout") { using var r = await Bindings(gate).InvalidateAsync(browser, login.Cookie!, PortalKind.Student, Issuer, Subject); Assert.Equal(PortalBindingOutcome.Success, r.Outcome); }
            if (phase == "replace") { using var r = await Bindings(gate).EstablishAsync(browser, capture.Slot!, Issuer, "NEW-ACCOUNT", "STUDENT", IdentityTokenGrant.Password, Refresh, DateTime.UtcNow.AddMinutes(10)); Assert.Equal(PortalBindingOutcome.Success, r.Outcome); }
        }
        var action = ActAsync(); await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            var cleanup = await Cleanup().CleanupAsync(1).WaitAsync(TimeSpan.FromSeconds(5)); Success(cleanup);
            using var live = await Bindings().ResolveAsync(unrelated, other.Cookie!, PortalKind.Student, Issuer, "UNRELATED-ACCOUNT"); Assert.Equal(PortalBindingOutcome.Success, live.Outcome);
            Assert.Equal(other.Root!.RootId, live.Root!.RootId);
        }
        finally { gate.Release.TrySetResult(); }
        await action; completed?.Dispose();
        await using var db = _database.Context(); var root = await db.Roots.SingleAsync(r => r.Id == login.Root!.RootId);
        Assert.Equal(phase == "rotation" ? 2 : 1, root.CredentialVersion); Assert.Equal(login.AbsoluteDeadline, root.AbsoluteDeadline); Assert.NotNull(root.RefreshEnvelope);
        Assert.Equal(login.Root!.AuthenticationEpoch, root.AuthenticationEpoch);
    }

    [Fact]
    public async Task SlowDirectEstablishmentCannotReviveDeletedContextOrConsumeAdmissionCapacity()
    {
        var browser = await BrowserAsync(); using var capture = await Bindings().CaptureAsync(browser, PortalKind.Student);
        var gate = new CommandGate("INSERT INTO portal_auth.portal_roots", true);
        var pending = Bindings(gate).EstablishAsync(browser, capture.Slot!, Issuer, Subject, "STUDENT", IdentityTokenGrant.Password, Refresh, DateTime.UtcNow.AddMinutes(10));
        await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await ExpireContextsAsync(); var cleanup = await Cleanup().CleanupAsync().WaitAsync(TimeSpan.FromSeconds(5)); Success(cleanup); Assert.Equal(1, cleanup.ContextsDeleted);
        gate.Release.TrySetResult(); using var result = await pending; Assert.Equal(PortalBindingOutcome.Expired, result.Outcome);
        Assert.Equal(0, await CountAsync("portal_roots")); Assert.Equal(0, await CountAsync("portal_slots"));
        using var newLogin = await LoginAsync(await BrowserAsync()); Assert.Equal(PortalBindingOutcome.Success, newLogin.Outcome);
    }

    [Fact]
    public async Task ChangedSlotRootCaptureIsSkippedWithoutTakingRootLockAfterContext()
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser); await ExpireRootsAsync(); await ExpireContextsAsync();
        var gate = new ReaderGate("ORDER BY portal", true);
        var pending = Cleanup(gate).CleanupAsync(); await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        // Administrative race harness changes the captured set while preserving every schema constraint.
        // Production replacement itself refuses expired contexts; this exercises the explicit changed-set guard.
        await _database.ExecuteAsync("UPDATE portal_auth.portal_slots SET root_id=NULL,binding_digest=NULL,issuer=NULL,subject=NULL,authentication_epoch=NULL,absolute_deadline=NULL,status=1 WHERE portal=1");
        gate.Release.TrySetResult(); var result = await pending; Success(result); Assert.True(result.Skipped > 0); Assert.Equal(0, result.ContextsDeleted);
        Assert.Equal(3, await CountAsync("portal_slots")); Success(await Cleanup().CleanupAsync()); Assert.Equal(0, await CountAsync("portal_slots"));
    }

    [Fact]
    public async Task ExpiredCompletionClearsEvenUnderDifferentUnresolvedMarkerButRetainsReplayAssociation()
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser); using var done = await CompletedAsync(browser, login.Cookie!);
        using var unresolved = await Operations().AcquireAsync(login.Root!.RootId, Issuer, Subject, login.Root.AuthenticationEpoch, "OTHER");
        await ExpireHandlesAsync(); var cleanup = await Cleanup().CleanupAsync(); Success(cleanup); Assert.Equal(1, cleanup.CompletionsCleared); Assert.Equal(0, cleanup.HandoffsDeleted);
        await using var db = _database.Context(); var h = await db.Handoffs.SingleAsync(); Assert.True(h.Consumed); Assert.Null(h.CompletionEnvelope);
        Assert.NotEqual(unresolved.Receipt!.OperationId, h.OperationId); Assert.Equal(PortalOperationState.Prepared, (await db.Operations.SingleAsync()).State);
        using (await Operations().FailAsync(unresolved.Receipt)) { }
        Assert.Equal(1, (await Cleanup().CleanupAsync()).HandoffsDeleted); Assert.Equal(1, await CountAsync("portal_root_operations"));
    }

    [Theory]
    [InlineData("UPDATE portal_auth.portal_handoffs")][InlineData("UPDATE portal_auth.portal_roots")]
    public async Task CiphertextClearFaultRollsBackWithoutDamagingMetadata(string statement)
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser);
        if (statement.Contains("handoffs"))
        {
            using var done = await CompletedAsync(browser, login.Cookie!); await ExpireHandlesAsync();
            using (await Operations().AcquireAsync(login.Root!.RootId, Issuer, Subject, login.Root.AuthenticationEpoch, "OTHER")) { }
        }
        else await ExpireRootsAsync();
        var before = await SnapshotAsync(); var result = await Cleanup(new AfterCommandFault(statement)).CleanupAsync();
        Assert.Equal(PortalCleanupOutcome.Unavailable, result.Outcome); Assert.Equal(0, result.RowsChanged); Assert.Equal(before, await SnapshotAsync());
        Success(await Cleanup().CleanupAsync());
    }

    [Fact]
    public async Task InternalBudgetCancelsBlockedStorageWithoutExternalCancellation()
    {
        var browser = await BrowserAsync(); await ExpireContextsAsync();
        var gate = new ReaderGate("SELECT c.digest"); var watch = System.Diagnostics.Stopwatch.StartNew();
        var pending = Cleanup(gate).CleanupAsync(); await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var result = await pending.WaitAsync(TimeSpan.FromSeconds(35));
        Assert.Equal(PortalCleanupOutcome.Cancelled, result.Outcome); Assert.InRange(watch.Elapsed.TotalSeconds, 29, 35); Assert.Equal(0, result.RowsChanged);
        Assert.Equal(1, await CountAsync("portal_browser_contexts")); Assert.Equal(3, await CountAsync("portal_slots"));
    }

    [Theory]
    [InlineData("deadline")][InlineData("operation")]
    public async Task HintsNeverAuthorizeDeletionAfterConcurrentAuthorityChanges(string mode)
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser); using var started = await InitiateAsync(browser, login.Cookie!);
        await ExpireHandlesAsync();
        var gate = new ReaderGate("SELECT h.handle_digest", true); var pending = Cleanup(gate).CleanupAsync();
        await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if (mode == "deadline")
            await _database.ExecuteAsync("UPDATE portal_auth.portal_handoffs SET created_at=clock_timestamp()-interval '1 second',handle_deadline=clock_timestamp()+interval '30 seconds'");
        else using (await Operations().AcquireAsync(login.Root!.RootId, Issuer, Subject, login.Root.AuthenticationEpoch, "OTHER")) { }
        var snapshot = await SnapshotAsync(); gate.Release.TrySetResult(); var result = await pending;
        Success(result); Assert.Equal(0, result.RowsChanged); Assert.Equal(snapshot, await SnapshotAsync()); Assert.True(result.Skipped > 0);
    }

    [Fact]
    public async Task ContextRetainsItsSlotsWhileAnyReplayHandoffRemains()
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser); using var started = await InitiateAsync(browser, login.Cookie!);
        await ExpireContextsAsync(); await ExpireRootsAsync();
        var result = await Cleanup().CleanupAsync(); Success(result); Assert.Equal(0, result.ContextsDeleted); Assert.Equal(0, result.HandoffsDeleted); Assert.Equal(1, result.RefreshesCleared);
        Assert.Equal(3, await CountAsync("portal_slots")); Assert.Equal(1, await CountAsync("portal_roots"));
        await _database.ExecuteAsync("UPDATE portal_auth.portal_handoffs SET created_at=clock_timestamp()-interval '1 second',handle_deadline=date_trunc('microseconds',clock_timestamp())");
        var final = await Cleanup().CleanupAsync(); Success(final); Assert.Equal(1, final.HandoffsDeleted); Assert.Equal(1, final.ContextsDeleted); Assert.Equal(1, final.RootsDeleted);
        Assert.Equal(0, await CountAsync("portal_slots"));
    }

    [Theory]
    [InlineData("context",false)][InlineData("context",true)][InlineData("root",false)][InlineData("root",true)]
    public async Task LostCandidateCommitNeverReportsUnknownContextOrRootDeletion(string phase,bool after)
    {
        var browser=await BrowserAsync();
        if(phase=="root")
        {
            var orphan=await new PortalRootAdmission(Options(),_protector).AdmitAsync(Issuer,Subject,"STUDENT",SHA256.HashData(browser),IdentityTokenGrant.Password,Refresh,DateTime.UtcNow.AddMinutes(10));
            using var op=await Operations().AcquireAsync(orphan.Root!.RootId,Issuer,Subject,orphan.Root.AuthenticationEpoch,"OTHER");using(await Operations().FailAsync(op.Receipt!)){}
            await ExpireRootsAsync();
        }
        else await ExpireContextsAsync();
        var result=await Cleanup(new CommitFault(after)).CleanupAsync();Assert.Equal(PortalCleanupOutcome.Unavailable,result.Outcome);Assert.Equal(0,result.RowsChanged);
        if(phase=="context") {Assert.Equal(after?0:1,await CountAsync("portal_browser_contexts"));Assert.Equal(after?0:3,await CountAsync("portal_slots"));}
        else {Assert.Equal(after?0:1,await CountAsync("portal_roots"));Assert.Equal(after?0:1,await CountAsync("portal_root_operations"));}
        Success(await Cleanup().CleanupAsync());
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task ExpiredSentRootKeepsCiphertextUntilRecoveryFencesItsWorker(bool rotating)
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser);
        using var operation = await Operations().AcquireAsync(login.Root!.RootId, Issuer, Subject, login.Root.AuthenticationEpoch, rotating ? "STUDENT" : "OTHER");
        using (var sent = await Operations().PrepareToSendAsync(operation.Receipt!)) Assert.Equal(Refresh, sent.Refresh);
        await ExpireRootsAsync();
        await _database.ExecuteAsync("UPDATE portal_auth.portal_root_operations SET created_at=created_at-interval '2 minutes',recovery_deadline=recovery_deadline-interval '2 minutes'");
        var before = await SnapshotAsync(); Success(await Cleanup().CleanupAsync()); Assert.Equal(before, await SnapshotAsync());
        Assert.Equal(PortalOperationOutcome.Success, await Operations().RecoverAsync());
        await using (var db = _database.Context())
        {
            var root = await db.Roots.SingleAsync(); Assert.NotNull(root.RefreshEnvelope);
            Assert.Equal(rotating ? PortalRootStatus.Unusable : PortalRootStatus.Active, root.Status); Assert.Equal(1, root.CredentialVersion);
        }
        var result = await Cleanup().CleanupAsync(); Success(result); Assert.Equal(1, result.RefreshesCleared); Assert.Equal(0, result.MarkersDeleted);
        using var late = await Operations().CompleteRotationAsync(operation.Receipt!, "LATE"u8.ToArray()); Assert.Equal(PortalOperationOutcome.Stale, late.Outcome);
    }

    [Fact]
    public async Task ExpiredThreeRootContextIsRemovedAtomicallyWithOnlyItsThreeStableSlots()
    {
        var browser = await BrowserAsync();
        using var student = await LoginAsync(browser); using var teacher = await LoginAsync(browser, PortalKind.Teacher); using var assistant = await LoginAsync(browser, PortalKind.Assistant);
        await ExpireRootsAsync(); await ExpireContextsAsync();
        var result = await Cleanup().CleanupAsync(1); Success(result); Assert.Equal(1, result.ContextsDeleted); Assert.Equal(3, result.SlotsDeleted); Assert.Equal(1, result.RootsDeleted);
        Assert.Equal(2, await CountAsync("portal_roots")); Success(await Cleanup().CleanupAsync()); Assert.Equal(0, await CountAsync("portal_roots"));
    }

    private sealed class HintGate : DbCommandInterceptor
    {
        private int _hints;
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("SELECT c.digest", StringComparison.Ordinal) && ++_hints == 2)
            { Entered.TrySetResult(); await Release.Task.WaitAsync(cancellationToken); }
            return result;
        }
    }

    private sealed class AfterCommandFault(string text) : DbCommandInterceptor
    {
        public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
        { if (command.CommandText.Contains(text, StringComparison.Ordinal)) throw new InvalidOperationException("SYNTHETIC cleanup fault"); return ValueTask.FromResult(result); }
    }
    private sealed class CommitGate : DbTransactionInterceptor
    {
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        { Entered.TrySetResult(); await Release.Task.WaitAsync(cancellationToken); return result; }
    }
    private sealed class CommandGate(string text, bool after = false) : DbCommandInterceptor
    {
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        { if (!after && command.CommandText.Contains(text, StringComparison.Ordinal)) { Entered.TrySetResult(); await Release.Task.WaitAsync(cancellationToken); } return result; }
        public override async ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
        { if (after && command.CommandText.Contains(text, StringComparison.Ordinal)) { Entered.TrySetResult(); await Release.Task.WaitAsync(cancellationToken); } return result; }
    }
    private sealed class CommitFault(bool after) : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        { if (!after) throw new InvalidOperationException("SYNTHETIC " + Subject); return ValueTask.FromResult(result); }
        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
            => after ? Task.FromException(new InvalidOperationException("SYNTHETIC " + Issuer)) : Task.CompletedTask;
    }
    private sealed class DisposeFault : DbConnectionInterceptor
    {
        public override Task ConnectionDisposedAsync(DbConnection connection, ConnectionEndEventData eventData)
            => Task.FromException(new InvalidOperationException("SYNTHETIC disposal " + Subject));
    }
    private sealed class CommitCancellation(CancellationTokenSource stop) : DbTransactionInterceptor
    {
        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        { stop.Cancel(); return Task.CompletedTask; }
    }
    private sealed class CommandCancellation(string text, CancellationTokenSource stop) : DbCommandInterceptor
    {
        public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
        { if (command.CommandText.Contains(text, StringComparison.Ordinal)) { stop.Cancel(); cancellationToken.ThrowIfCancellationRequested(); } return ValueTask.FromResult(result); }
    }

    private sealed class ReaderFault(string text) : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData eventData,InterceptionResult<DbDataReader> result,CancellationToken cancellationToken=default)
        { if(command.CommandText.Contains(text,StringComparison.Ordinal)) throw new InvalidOperationException("SYNTHETIC "+Subject); return ValueTask.FromResult(result); }
    }
    private sealed class ReaderGate(string text,bool after=false) : DbCommandInterceptor
    {
        internal TaskCompletionSource Entered {get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release {get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData eventData,InterceptionResult<DbDataReader> result,CancellationToken cancellationToken=default)
        { if(!after && command.CommandText.Contains(text,StringComparison.Ordinal)){Entered.TrySetResult();await Release.Task.WaitAsync(cancellationToken);}return result; }
        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command,CommandExecutedEventData eventData,DbDataReader result,CancellationToken cancellationToken=default)
        { if(after && command.CommandText.Contains(text,StringComparison.Ordinal)){Entered.TrySetResult();await Release.Task.WaitAsync(cancellationToken);}return result; }
    }
}
