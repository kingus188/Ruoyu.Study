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
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Bindings;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Handoffs;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Operations;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Protection;
using Ruoyu.Study.PortalAuthBff.Shared.Tests.TestInfrastructure;
using Xunit;
using Handoffs = Ruoyu.Study.PortalAuthBff.Shared.Sessions.Handoffs.PortalHandoffs;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

[Collection("Portal PostgreSQL")]
public sealed class PortalHandoffsTests : IAsyncLifetime
{
    private PortalPostgresDatabase _database = null!;
    private PortalPayloadProtector _protector = null!;
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "portal-handoffs-" + Guid.NewGuid().ToString("N"));
    private const string Issuer = " HANDOFF-ISSUER-界\0é ";
    private const string Subject = " HANDOFF-SUBJECT-界\0e\u0301 ";
    private static readonly byte[] Refresh = "HANDOFF-REFRESH-CANARY"u8.ToArray();
    private static readonly byte[] Response = "HANDOFF-VALIDATED-ACCESS-PROFILE-CANARY"u8.ToArray();
    private const string Previous = "20261020000300_PortalBrowserBindings";
    private const string Current = "20261020000400_PortalHandoffs";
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
        using var settled = rotating ? await Operations().CompleteRotationAsync(claim.Operation, "HANDOFF-ROTATED-REFRESH"u8.ToArray()) : await Operations().CompleteCrossApplicationAsync(claim.Operation);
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

    [Theory]
    [InlineData(PortalKind.Student, IdentityTokenGrant.Password, false)][InlineData(PortalKind.Student, IdentityTokenGrant.Sms, true)]
    [InlineData(PortalKind.Teacher, IdentityTokenGrant.Password, true)][InlineData(PortalKind.Teacher, IdentityTokenGrant.Sms, false)]
    [InlineData(PortalKind.Assistant, IdentityTokenGrant.Password, false)][InlineData(PortalKind.Assistant, IdentityTokenGrant.Sms, true)]
    public async Task ContinuousActualStorageChainsHaveOneRootAndFixedIdentity(PortalKind origin, IdentityTokenGrant grant, bool reverse)
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser, origin, grant: grant);
        var source = login.Cookie!.ToArray(); var from = origin; var version = 1L; var expectedRefresh = Refresh;
        var rootId = login.Root!.RootId; var epoch = login.Root.AuthenticationEpoch; var deadline = login.AbsoluteDeadline;
        var contextDeadline = await _database.ScalarAsync("SELECT absolute_deadline FROM portal_auth.portal_browser_contexts");
        for (var i = 0; i < 6; i++)
        {
            var target = (PortalKind)((((int)from - 1 + (reverse ? 2 : 1)) % 3) + 1);
            using var start = await InitiateAsync(browser, source, from, target); Assert.Equal(PortalHandoffOutcome.Success, start.Outcome);
            var pending = await RowAsync(start.Handle!); Assert.Equal(PortalHandoffState.Pending, pending.State);
            Assert.Equal(TimeSpan.FromSeconds(60), pending.HandleDeadline - pending.CreatedAt); Assert.Equal(deadline, pending.SourceDeadline);
            Assert.NotEqual(browser, start.Handle); Assert.NotEqual(source, start.Handle); Assert.NotEqual(start.Handle, pending.HandleDigest);
            using var claim = await ClaimAsync(browser, source, start.Handle!, target); Assert.Equal(PortalHandoffOutcome.Success, claim.Outcome);
            var row = await RowAsync(start.Handle!); Assert.Equal(PortalHandoffState.Claimed, row.State); Assert.Equal(claim.Claim!.Operation.OperationId, row.OperationId);
            using var sent = await Operations().PrepareToSendAsync(claim.Claim.Operation); Assert.Equal(expectedRefresh, sent.Refresh);
            using var settled = target == origin ? await Operations().CompleteRotationAsync(claim.Claim.Operation, "NEXT-ROOT"u8.ToArray()) : await Operations().CompleteCrossApplicationAsync(claim.Claim.Operation);
            Assert.Equal(PortalOperationOutcome.Success, settled.Outcome);
            if (target == origin) { version++; expectedRefresh = "NEXT-ROOT"u8.ToArray(); }
            using var done = await FinalizeAsync(browser, source, claim.Claim, target); Assert.Equal(PortalHandoffOutcome.Success, done.Outcome); Assert.Equal(deadline, done.Deadline);
            row = await RowAsync(start.Handle!); Assert.Equal(PortalHandoffState.Completed, row.State); Assert.Equal(version, row.ProtectionVersion); Assert.NotEqual(Response, row.CompletionEnvelope);
            Assert.Equal(SHA256.HashData(done.BindingCookie!), row.NewBindingDigest); Assert.Equal(SHA256.HashData(done.CompletionCookie!), row.CompletionDigest);
            using var consumed = await Service().ConsumeAsync(browser, done.BindingCookie!, done.CompletionCookie!, target);
            Assert.Equal(PortalHandoffOutcome.Success, consumed.Outcome); Assert.Equal(Response, consumed.Payload); Assert.Equal(deadline, consumed.Deadline);
            Refused(await Service().ConsumeAsync(browser, done.BindingCookie!, done.CompletionCookie!, target), PortalHandoffOutcome.Stale);
            row = await RowAsync(start.Handle!); Assert.True(row.Consumed); Assert.Null(row.CompletionEnvelope);
            using var resolved = await Bindings().ResolveAsync(browser, done.BindingCookie!, target, Issuer, Subject);
            Assert.Equal(PortalBindingOutcome.Success, resolved.Outcome); Assert.Equal(rootId, resolved.Root!.RootId); Assert.Equal(epoch, resolved.Root.AuthenticationEpoch);
            source = done.BindingCookie!.ToArray(); from = target;
        }
        await using var db = _database.Context(); Assert.Single(await db.Roots.ToListAsync()); Assert.Equal(version, (await db.Roots.SingleAsync()).CredentialVersion);
        Assert.Equal(contextDeadline, await _database.ScalarAsync("SELECT absolute_deadline FROM portal_auth.portal_browser_contexts"));
        Assert.Equal(6, await db.Handoffs.CountAsync()); Assert.All(await db.Slots.ToListAsync(), s => { Assert.Equal(rootId, s.RootId); Assert.Equal(Subject, s.Subject); Assert.Equal(epoch, s.AuthenticationEpoch); });
        var snapshot = await SnapshotAsync(); foreach (var raw in new[] { browser, login.Cookie!, Refresh, Response }) Assert.DoesNotContain(Convert.ToHexString(raw).ToLowerInvariant(), snapshot);
    }

    [Fact]
    public async Task DifferentDestinationAccountIsReplacedOnlyAtCommitAndItsHandlesAreCancelled()
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); using var previous = await LoginAsync(browser, PortalKind.Teacher, "other-account");
        using var oldHandle = await Service().InitiateAsync(browser, previous.Cookie!, PortalKind.Teacher, Issuer, "other-account", PortalKind.Assistant, App(PortalKind.Assistant));
        Assert.Equal(PortalHandoffOutcome.Success, oldHandle.Outcome);
        var claim = await ClaimedAsync(browser, source.Cookie!); await SettleAsync(claim.Receipt);
        Assert.Equal("other-account", (await SlotAsync(browser)).Subject);
        using var result = await FinalizeAsync(browser, source.Cookie!, claim.Receipt); Assert.Equal(PortalHandoffOutcome.Success, result.Outcome);
        Assert.Equal(Subject, (await SlotAsync(browser)).Subject); Assert.Equal(3, (await SlotAsync(browser)).Generation);
        Assert.Equal(PortalHandoffState.Cancelled, (await RowAsync(oldHandle.Handle!)).State);
        using var oldResolved = await Bindings().ResolveAsync(browser, previous.Cookie!, PortalKind.Teacher, Issuer, "other-account"); Assert.NotEqual(PortalBindingOutcome.Success, oldResolved.Outcome);
    }

    [Theory]
    [InlineData("browser")][InlineData("source")][InlineData("handle")][InlineData("portal")][InlineData("app")][InlineData("short")]
    public async Task WrongProofCannotClaimOrCancelAnotherHandle(string mode)
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); using var start = await InitiateAsync(browser, source.Cookie!);
        var context = mode == "browser" ? RandomNumberGenerator.GetBytes(32) : browser;
        var cookie = mode == "source" ? RandomNumberGenerator.GetBytes(32) : mode == "short" ? [] : source.Cookie!;
        var raw = mode == "handle" ? RandomNumberGenerator.GetBytes(32) : start.Handle!;
        var portal = mode == "portal" ? PortalKind.Assistant : PortalKind.Teacher; var app = mode == "app" ? "teacher" : App(PortalKind.Teacher);
        var before = await SnapshotAsync();
        Refused(await Service().ClaimAsync(context, cookie, raw, portal, app)); Refused(await Service().CancelAsync(context, cookie, raw, portal, app)); Assert.Equal(before, await SnapshotAsync());
        Assert.Equal(PortalHandoffOutcome.Success, (await ClaimAsync(browser, source.Cookie!, start.Handle!)).Outcome);
    }

    [Fact]
    public async Task ClaimsAndFinalizationsCannotReuseAnotherOperationOrHandle()
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser);
        var a = await ClaimedAsync(browser, source.Cookie!); Refused(await ClaimAsync(browser, source.Cookie!, a.Handle), PortalHandoffOutcome.Stale);
        Refused(await InitiateAsync(browser, source.Cookie!), PortalHandoffOutcome.Busy);
        await SettleAsync(a.Receipt); using var target = await FinalizeAsync(browser, source.Cookie!, a.Receipt); Assert.Equal(PortalHandoffOutcome.Success, target.Outcome);
        Refused(await FinalizeAsync(browser, source.Cookie!, a.Receipt), PortalHandoffOutcome.Stale);
        var b = await ClaimedAsync(browser, source.Cookie!, to: PortalKind.Assistant);
        var forged = new PortalHandoffReceipt(b.Receipt.HandleDigest, a.Receipt.Operation); var before = await SnapshotAsync();
        Refused(await FinalizeAsync(browser, source.Cookie!, forged, PortalKind.Assistant), PortalHandoffOutcome.Refused);
        Refused(await Service().FailAsync(forged), PortalHandoffOutcome.Refused); Assert.Equal(before, await SnapshotAsync());
        using var targetB = await LoginAsync(await BrowserAsync());
        var other = new PortalHandoffReceipt(b.Receipt.HandleDigest, new PortalOperationReceipt(targetB.Root!.RootId, b.Receipt.Operation.OperationId, b.Receipt.Operation.Fence, b.Receipt.Operation.CredentialVersion));
        Refused(await FinalizeAsync(browser, source.Cookie!, other, PortalKind.Assistant));
        await SettleAsync(b.Receipt); Assert.Equal(PortalHandoffOutcome.Success, (await FinalizeAsync(browser, source.Cookie!, b.Receipt, PortalKind.Assistant)).Outcome);
    }

    [Theory]
    [InlineData("not-sent")][InlineData("failed")][InlineData("recovered")][InlineData("replaced")][InlineData("missing")]
    public async Task ExactSuccessfulCurrentMarkerIsRequired(string mode)
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); var claim = await ClaimedAsync(browser, source.Cookie!);
        if (mode == "not-sent") { }
        else if (mode == "failed") { using var send = await Operations().PrepareToSendAsync(claim.Receipt.Operation); await Operations().FailAsync(claim.Receipt.Operation); }
        else if (mode == "recovered")
        {
            using var send = await Operations().PrepareToSendAsync(claim.Receipt.Operation);
            await _database.ExecuteAsync("UPDATE portal_auth.portal_root_operations SET created_at=clock_timestamp()-interval '2 seconds',updated_at=clock_timestamp()-interval '2 seconds',recovery_deadline=clock_timestamp()-interval '1 second'");
            Assert.Equal(PortalOperationOutcome.Success, await Operations().RecoverAsync());
        }
        else { await SettleAsync(claim.Receipt); if (mode == "missing") await _database.ExecuteAsync("DELETE FROM portal_auth.portal_root_operations");
            else await Operations().AcquireAsync(source.Root!.RootId, Issuer, Subject, source.Root.AuthenticationEpoch, "OTHER"); }
        Refused(await FinalizeAsync(browser, source.Cookie!, claim.Receipt), PortalHandoffOutcome.Stale);
        Assert.Equal(PortalHandoffState.Failed, (await RowAsync(claim.Handle)).State); Assert.Equal(PortalSlotStatus.Empty, (await SlotAsync(browser)).Status);
        using var root = _database.Context(); Assert.Equal(1, (await root.Roots.SingleAsync()).CredentialVersion);
    }

    [Fact]
    public async Task BusyClaimLeavesPendingAndDeadlineUnchangedAndTerminalClaimCannotPrepare()
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); using var start = await InitiateAsync(browser, source.Cookie!);
        using var operation = await Operations().AcquireAsync(source.Root!.RootId, Issuer, Subject, source.Root.AuthenticationEpoch, "OTHER");
        var before = await RowAsync(start.Handle!); Refused(await ClaimAsync(browser, source.Cookie!, start.Handle!), PortalHandoffOutcome.Busy);
        Assert.Equal(PortalHandoffState.Pending, (await RowAsync(start.Handle!)).State); Assert.Equal(before.HandleDeadline, (await RowAsync(start.Handle!)).HandleDeadline);
        await Operations().FailAsync(operation.Receipt!); using var claim = await ClaimAsync(browser, source.Cookie!, start.Handle!); Assert.Equal(PortalHandoffOutcome.Success, claim.Outcome);
        Assert.Equal(PortalHandoffOutcome.Success, (await Service().FailAsync(claim.Claim!, true)).Outcome);
        using var denied = await Operations().PrepareToSendAsync(claim.Claim!.Operation); Assert.Equal(PortalOperationOutcome.Refused, denied.Outcome); Assert.Null(denied.Refresh);
        await using var db = _database.Context(); Assert.Equal(PortalOperationState.Prepared, (await db.Operations.SingleAsync()).State);
    }

    [Theory]
    [InlineData("denied")][InlineData("logout")][InlineData("cancel")][InlineData("missing-replacement")][InlineData("unknown")]
    public async Task SameAppSettlementPrecedesLocalDenialAndNeverReplaysOldRefresh(string mode)
    {
        var browser = await BrowserAsync(); using var direct = await LoginAsync(browser); using var teacher = await CompletedAsync(browser, direct.Cookie!);
        var returning = await ClaimedAsync(browser, teacher.BindingCookie!, PortalKind.Teacher, PortalKind.Student);
        using var send = await Operations().PrepareToSendAsync(returning.Receipt.Operation); Assert.Equal(Refresh, send.Refresh);
        if (mode == "unknown") await Operations().FailAsync(returning.Receipt.Operation);
        else if (mode == "missing-replacement") await Operations().CompleteRotationAsync(returning.Receipt.Operation, ReadOnlyMemory<byte>.Empty);
        else
        {
            using var settled = await Operations().CompleteRotationAsync(returning.Receipt.Operation, "REPLACEMENT-ROOT"u8.ToArray()); Assert.Equal(PortalOperationOutcome.Success, settled.Outcome);
            if (mode == "logout") await LogoutAsync(browser, teacher.BindingCookie!, PortalKind.Teacher);
            else await Service().FailAsync(returning.Receipt, mode == "cancel");
        }
        Refused(await FinalizeAsync(browser, teacher.BindingCookie!, returning.Receipt, PortalKind.Student));
        await using var db = _database.Context(); var root = await db.Roots.SingleAsync();
        Assert.Equal(mode is "unknown" or "missing-replacement" ? 1 : 2, root.CredentialVersion);
        Assert.Equal(mode is "unknown" or "missing-replacement" ? PortalRootStatus.Unusable : PortalRootStatus.Active, root.Status);
        Assert.Equal(direct.Root!.AuthenticationEpoch, root.AuthenticationEpoch); Assert.Equal(direct.AbsoluteDeadline, root.AbsoluteDeadline);
        using var replay = await Operations().PrepareToSendAsync(returning.Receipt.Operation); Assert.Null(replay.Refresh);
        Assert.Equal(2, (await SlotAsync(browser, PortalKind.Student)).Generation);
    }

    [Fact]
    public async Task CompletionSurvivesLaterRotationAndSourceLogoutButNotDestinationMutation()
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); using var completion = await CompletedAsync(browser, source.Cookie!);
        using var acquired = await Operations().AcquireAsync(source.Root!.RootId, Issuer, Subject, source.Root.AuthenticationEpoch, App(PortalKind.Student));
        using var send = await Operations().PrepareToSendAsync(acquired.Receipt!); await Operations().CompleteRotationAsync(acquired.Receipt!, "LATER-ROTATION"u8.ToArray());
        await LogoutAsync(browser, source.Cookie!);
        using var result = await Service().ConsumeAsync(browser, completion.BindingCookie!, completion.CompletionCookie!, PortalKind.Teacher);
        Assert.Equal(PortalHandoffOutcome.Success, result.Outcome); Assert.Equal(Response, result.Payload);
        await using var db = _database.Context(); Assert.Equal(1, (await db.Handoffs.SingleAsync()).ProtectionVersion); Assert.Equal(2, (await db.Roots.SingleAsync()).CredentialVersion);
        using var next = await CompletedAsync(browser, completion.BindingCookie!, PortalKind.Teacher, PortalKind.Assistant);
        using var replacing = await LoginAsync(browser, PortalKind.Assistant, "new-account");
        Refused(await Service().ConsumeAsync(browser, next.BindingCookie!, next.CompletionCookie!, PortalKind.Assistant));
        Assert.Equal("new-account", (await SlotAsync(browser, PortalKind.Assistant)).Subject);
        Assert.All(await db.Handoffs.AsNoTracking().ToListAsync(), h => Assert.Null(h.CompletionEnvelope));
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task LogoutOrReplacementBeforeFinalCommitFencesSourceWithoutWaitingForRoot(bool replace)
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); var claim = await ClaimedAsync(browser, source.Cookie!);
        using var sent = await Operations().PrepareToSendAsync(claim.Receipt.Operation);
        var gate = new CommitGate(); var settlement = Operations(gate).CompleteCrossApplicationAsync(claim.Receipt.Operation);
        await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            if (replace) using (await LoginAsync(browser).WaitAsync(TimeSpan.FromSeconds(5))) { }
            else Assert.Equal(PortalBindingOutcome.Success, (await LogoutAsync(browser, source.Cookie!).WaitAsync(TimeSpan.FromSeconds(5))).Outcome);
            Assert.Equal(PortalHandoffState.Cancelled, (await RowAsync(claim.Handle)).State);
        }
        finally { gate.Release.TrySetResult(); }
        Assert.Equal(PortalOperationOutcome.Success, (await settlement).Outcome);
        Refused(await FinalizeAsync(browser, source.Cookie!, claim.Receipt)); Assert.Equal(PortalSlotStatus.Empty, (await SlotAsync(browser)).Status);
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task DestinationMutationAfterClaimWinsOverLateCompletion(bool logout)
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); using var destination = await LoginAsync(browser, PortalKind.Teacher);
        var claim = await ClaimedAsync(browser, source.Cookie!); await SettleAsync(claim.Receipt);
        if (logout) await LogoutAsync(browser, destination.Cookie!, PortalKind.Teacher); else using (await LoginAsync(browser, PortalKind.Teacher, "new-account")) { }
        var slot = await SlotAsync(browser); Refused(await FinalizeAsync(browser, source.Cookie!, claim.Receipt), PortalHandoffOutcome.Stale);
        Assert.Equal(slot.Generation, (await SlotAsync(browser)).Generation); Assert.Equal(slot.BindingDigest, (await SlotAsync(browser)).BindingDigest);
        Assert.Equal(PortalHandoffState.Failed, (await RowAsync(claim.Handle)).State);
    }

    [Theory]
    [InlineData(false, false)][InlineData(false, true)][InlineData(true, false)]
    public async Task TwoDifferentRootsIntoSameTargetHaveOneWinnerAndOpposingSwitchesDoNotDeadlock(bool opposing, bool activeTarget)
    {
        var browser = await BrowserAsync(); using var a = await LoginAsync(browser); using var b = await LoginAsync(browser, PortalKind.Teacher);
        if (activeTarget) using (await LoginAsync(browser, PortalKind.Assistant, "previous-target")) { }
        var targetA = opposing ? PortalKind.Teacher : PortalKind.Assistant;
        var targetB = opposing ? PortalKind.Student : PortalKind.Assistant;
        var ca = await ClaimedAsync(browser, a.Cookie!, PortalKind.Student, targetA);
        var cb = await ClaimedAsync(browser, b.Cookie!, PortalKind.Teacher, targetB);
        await SettleAsync(ca.Receipt); await SettleAsync(cb.Receipt);
        var gate = new CommitGate(); var first = FinalizeAsync(browser, a.Cookie!, ca.Receipt, targetA, Service(gate));
        await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var second = FinalizeAsync(browser, b.Cookie!, cb.Receipt, targetB);
        try { await WaitForLockAsync("transactionid"); } finally { gate.Release.TrySetResult(); }
        using var winner = await first; Assert.Equal(PortalHandoffOutcome.Success, winner.Outcome); Refused(await second);
        Assert.Equal(a.Root!.RootId, (await SlotAsync(browser, targetA)).RootId);
        Assert.Equal(opposing ? PortalHandoffState.Cancelled : PortalHandoffState.Failed, (await RowAsync(cb.Handle)).State);
        Assert.Equal(PortalHandoffState.Completed, (await RowAsync(ca.Handle)).State);
    }

    [Fact]
    public async Task ConcurrentDuplicateClaimAndConsumeHaveOneWinner()
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); using var start = await InitiateAsync(browser, source.Cookie!);
        var gate = new CommitGate(); var first = ClaimAsync(browser, source.Cookie!, start.Handle!, service: Service(gate));
        await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); var second = ClaimAsync(browser, source.Cookie!, start.Handle!);
        try { await WaitForLockAsync("transactionid"); } finally { gate.Release.TrySetResult(); }
        using var claimed = await first; Assert.Equal(PortalHandoffOutcome.Success, claimed.Outcome); Refused(await second);
        await using (var db = _database.Context()) { Assert.Single(await db.Operations.ToListAsync()); Assert.Equal(1, (await db.Operations.SingleAsync()).Fence); }
        await SettleAsync(claimed.Claim!); using var completion = await FinalizeAsync(browser, source.Cookie!, claimed.Claim!);
        var consumeGate = new CommitGate(); var consumeA = Service(consumeGate).ConsumeAsync(browser, completion.BindingCookie!, completion.CompletionCookie!, PortalKind.Teacher);
        await consumeGate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); var consumeB = Service().ConsumeAsync(browser, completion.BindingCookie!, completion.CompletionCookie!, PortalKind.Teacher);
        try { await WaitForLockAsync("transactionid"); } finally { consumeGate.Release.TrySetResult(); }
        using var consumed = await consumeA; Assert.Equal(PortalHandoffOutcome.Success, consumed.Outcome); Assert.Equal(Response, consumed.Payload); Refused(await consumeB);
        Assert.True((await RowAsync(start.Handle!)).Consumed); Assert.Null((await RowAsync(start.Handle!)).CompletionEnvelope);
    }

    [Fact]
    public async Task FinalCommitWinsBeforeSourceLogoutAndIndependentContextKeepsProgress()
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); var claim = await ClaimedAsync(browser, source.Cookie!); await SettleAsync(claim.Receipt);
        var other = await BrowserAsync(); using var otherSource = await LoginAsync(other);
        var gate = new CommandGate("UPDATE portal_auth.portal_slots", after: true);
        var final = FinalizeAsync(browser, source.Cookie!, claim.Receipt, service: Service(gate)); await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var logout = LogoutAsync(browser, source.Cookie!);
        try
        {
            await WaitForLockAsync("transactionid");
            using var independent = await InitiateAsync(other, otherSource.Cookie!).WaitAsync(TimeSpan.FromSeconds(5)); Assert.Equal(PortalHandoffOutcome.Success, independent.Outcome);
        }
        finally { gate.Release.TrySetResult(); }
        using var result = await final; Assert.Equal(PortalHandoffOutcome.Success, result.Outcome); Assert.Equal(PortalBindingOutcome.Success, (await logout).Outcome);
        using var consumed = await Service().ConsumeAsync(browser, result.BindingCookie!, result.CompletionCookie!, PortalKind.Teacher); Assert.Equal(Response, consumed.Payload);
    }

    [Theory]
    [InlineData("browser")][InlineData("account")][InlineData("global")]
    public async Task RetainedTerminalRowsConsumeCapacityAndIndependentAccountsAreIsolated(string ceiling)
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); using var start = await InitiateAsync(browser, source.Cookie!);
        Assert.Equal(PortalHandoffOutcome.Success, (await Service().CancelAsync(browser, source.Cookie!, start.Handle!, PortalKind.Teacher, App(PortalKind.Teacher))).Outcome);
        var limits = ceiling == "browser" ? new PortalHandoffLimits { PerBrowser = 1 } : ceiling == "account" ? new PortalHandoffLimits { PerAccount = 1 } : new PortalHandoffLimits { PerBrowser = 1, PerAccount = 1, Global = 1 };
        Refused(await InitiateAsync(browser, source.Cookie!, service: Service(limits: limits)), PortalHandoffOutcome.Capacity);
        var other = await BrowserAsync(); using var otherLogin = await LoginAsync(other, subject: ceiling == "account" ? Subject : "other");
        using var attempt = await Service(limits: limits).InitiateAsync(other, otherLogin.Cookie!, PortalKind.Student, Issuer, ceiling == "account" ? Subject : "other", PortalKind.Teacher, App(PortalKind.Teacher));
        Assert.Equal(ceiling == "browser" ? PortalHandoffOutcome.Success : PortalHandoffOutcome.Capacity, attempt.Outcome);
        Assert.Equal(PortalHandoffState.Cancelled, (await RowAsync(start.Handle!)).State);
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task LastCapacityConcurrentReservationAndRollbackAreAtomic(bool cancelled)
    {
        var a = await BrowserAsync(); var b = await BrowserAsync(); using var sa = await LoginAsync(a); using var sb = await LoginAsync(b);
        var limits = new PortalHandoffLimits { PerBrowser = 1, PerAccount = 1, Global = 1 }; var gate = new CommitGate(); using var stop = new CancellationTokenSource();
        var first = InitiateAsync(a, sa.Cookie!, service: Service(gate, limits), token: stop.Token); await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var second = InitiateAsync(b, sb.Cookie!, service: Service(limits: limits)); await WaitForLockAsync("advisory");
        if (cancelled) stop.Cancel(); else gate.Release.TrySetResult();
        using var resultA = await first; using var resultB = await second;
        Assert.Equal(cancelled ? PortalHandoffOutcome.Cancelled : PortalHandoffOutcome.Success, resultA.Outcome);
        Assert.Equal(cancelled ? PortalHandoffOutcome.Success : PortalHandoffOutcome.Capacity, resultB.Outcome);
        await using var db = _database.Context(); Assert.Single(await db.Handoffs.ToListAsync());
    }

    [Fact]
    public async Task LazyExpiryNeverDeletesOrClearsUnresolvedOperationAndRetainedCompletionCounts()
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); var claim = await ClaimedAsync(browser, source.Cookie!);
        await _database.ExecuteAsync("UPDATE portal_auth.portal_handoffs SET created_at=clock_timestamp()-interval '2 seconds',updated_at=clock_timestamp()-interval '2 seconds',handle_deadline=clock_timestamp()-interval '1 second'");
        Refused(await InitiateAsync(browser, source.Cookie!, service: Service(limits: new() { PerBrowser = 1 })), PortalHandoffOutcome.Capacity);
        Assert.Equal(PortalHandoffState.Failed, (await RowAsync(claim.Handle)).State);
        using var fresh = await InitiateAsync(browser, source.Cookie!); Assert.Equal(PortalHandoffOutcome.Success, fresh.Outcome);
        Refused(await ClaimAsync(browser, source.Cookie!, fresh.Handle!), PortalHandoffOutcome.Busy);
        await using var db = _database.Context(); Assert.Equal(PortalOperationState.Prepared, (await db.Operations.SingleAsync()).State);
        Assert.Equal(2, await db.Handoffs.CountAsync());
        await Operations().FailAsync(claim.Receipt.Operation); using var ready = await ClaimAsync(browser, source.Cookie!, fresh.Handle!); await SettleAsync(ready.Claim!);
        using var done = await FinalizeAsync(browser, source.Cookie!, ready.Claim!); using var consumed = await Service().ConsumeAsync(browser, done.BindingCookie!, done.CompletionCookie!, PortalKind.Teacher);
        Refused(await InitiateAsync(browser, source.Cookie!, service: Service(limits: new() { PerBrowser = 2 })), PortalHandoffOutcome.Capacity);
    }

    [Theory]
    [InlineData("initiate-wait")][InlineData("claim-wait")][InlineData("final-write")][InlineData("after-final-write")][InlineData("consume-write")]
    public async Task DeadlineCheckedAfterWaitAndBeforeCommit(string phase)
    {
        var browser = await BrowserAsync(); var deadline = DateTime.UtcNow.AddSeconds(2); using var source = await LoginAsync(browser, deadline: deadline);
        if (phase == "initiate-wait")
        {
            await using var blocker = _database.Context(); await using var tx = await blocker.Database.BeginTransactionAsync();
            await blocker.Database.ExecuteSqlRawAsync("SELECT * FROM portal_auth.portal_roots FOR UPDATE");
            var pending = InitiateAsync(browser, source.Cookie!); await WaitForLockAsync("transactionid"); await UntilAsync(deadline); await tx.RollbackAsync(); Refused(await pending); return;
        }
        if (phase == "claim-wait")
        {
            using var start = await InitiateAsync(browser, source.Cookie!); Assert.True(start.Deadline <= source.AbsoluteDeadline);
            await using var blocker = _database.Context(); await using var tx = await blocker.Database.BeginTransactionAsync(); await blocker.Database.ExecuteSqlRawAsync("SELECT * FROM portal_auth.portal_roots FOR UPDATE");
            var pending = ClaimAsync(browser, source.Cookie!, start.Handle!); await WaitForLockAsync("transactionid"); await UntilAsync(deadline); await tx.RollbackAsync(); Refused(await pending);
            await using var db = _database.Context(); Assert.Empty(await db.Operations.ToListAsync()); return;
        }
        var claim = await ClaimedAsync(browser, source.Cookie!); await SettleAsync(claim.Receipt);
        if (phase == "consume-write")
        {
            using var done = await FinalizeAsync(browser, source.Cookie!, claim.Receipt); Assert.Equal(PortalHandoffOutcome.Success, done.Outcome);
            var gate = new ReaderGate("UPDATE portal_auth.portal_handoffs", true);
            var pending = Service(gate).ConsumeAsync(browser, done.BindingCookie!, done.CompletionCookie!, PortalKind.Teacher);
            await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); try { await UntilAsync(deadline); } finally { gate.Release.TrySetResult(); }
            Refused(await pending, PortalHandoffOutcome.Expired); Assert.Null((await RowAsync(claim.Handle)).CompletionEnvelope);
            Refused(await Service().ConsumeAsync(browser, done.BindingCookie!, done.CompletionCookie!, PortalKind.Teacher)); Assert.Null((await RowAsync(claim.Handle)).CompletionEnvelope);
        }
        else
        {
            var gate = new CommandGate("UPDATE portal_auth.portal_slots", phase == "after-final-write");
            var pending = FinalizeAsync(browser, source.Cookie!, claim.Receipt, service: Service(gate));
            await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); try { await UntilAsync(deadline); } finally { gate.Release.TrySetResult(); }
            Refused(await pending, PortalHandoffOutcome.Expired); Assert.Equal(PortalSlotStatus.Empty, (await SlotAsync(browser)).Status);
            Assert.Equal(PortalHandoffState.Failed, (await RowAsync(claim.Handle)).State);
        }
    }

    [Fact]
    public async Task TargetMinimumPrecisionAndMaximumCompletionLifetimeArePreserved()
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); var claim = await ClaimedAsync(browser, source.Cookie!); await SettleAsync(claim.Receipt);
        var targetDeadline = DateTime.UtcNow.AddSeconds(30).AddTicks(7);
        using var result = await FinalizeAsync(browser, source.Cookie!, claim.Receipt, deadline: targetDeadline); Assert.Equal(PortalHandoffOutcome.Success, result.Outcome);
        var row = await RowAsync(claim.Handle); Assert.Equal(targetDeadline.Ticks - targetDeadline.Ticks % 10, row.SessionDeadline!.Value.Ticks);
        Assert.Equal(row.SessionDeadline, row.CompletionDeadline); Assert.True(row.CompletionDeadline - row.CompletedAt <= TimeSpan.FromSeconds(60));
        Assert.Equal(source.AbsoluteDeadline, await _database.ScalarAsync("SELECT absolute_deadline FROM portal_auth.portal_browser_contexts"));
        using var second = await CompletedAsync(browser, source.Cookie!, to: PortalKind.Assistant);
        await using var db = _database.Context(); var longRow = await db.Handoffs.SingleAsync(h => h.TargetPortal == PortalKind.Assistant);
        Assert.Equal(TimeSpan.FromSeconds(60), longRow.CompletionDeadline - longRow.CompletedAt);
    }

    [Theory]
    [InlineData("initiate", false)][InlineData("initiate", true)][InlineData("claim", false)][InlineData("claim", true)]
    [InlineData("finalize", false)][InlineData("finalize", true)][InlineData("consume", false)][InlineData("consume", true)]
    [InlineData("cancel", false)][InlineData("cancel", true)]
    public async Task CommitFaultsReturnNoAuthorityAndFreshReadersSeeOnlyWholeState(string phase, bool after)
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); var fault = Service(new CommitFault(after));
        if (phase == "initiate")
        {
            Refused(await InitiateAsync(browser, source.Cookie!, service: fault), PortalHandoffOutcome.Unavailable);
            await using var db = _database.Context(); Assert.Equal(after ? 1 : 0, await db.Handoffs.CountAsync()); return;
        }
        using var start = await InitiateAsync(browser, source.Cookie!);
        if (phase == "claim")
        {
            Refused(await ClaimAsync(browser, source.Cookie!, start.Handle!, service: fault), PortalHandoffOutcome.Unavailable);
            await using var db = _database.Context(); Assert.Equal(after ? 1 : 0, await db.Operations.CountAsync()); Assert.Equal(after ? PortalHandoffState.Claimed : PortalHandoffState.Pending, (await RowAsync(start.Handle!)).State); return;
        }
        using var claim = await ClaimAsync(browser, source.Cookie!, start.Handle!); await SettleAsync(claim.Claim!);
        if (phase == "cancel")
        {
            Refused(await fault.FailAsync(claim.Claim!), PortalHandoffOutcome.Unavailable); Assert.Equal(after ? PortalHandoffState.Failed : PortalHandoffState.Claimed, (await RowAsync(start.Handle!)).State); return;
        }
        if (phase == "finalize")
        {
            Refused(await FinalizeAsync(browser, source.Cookie!, claim.Claim!, service: fault), PortalHandoffOutcome.Unavailable);
            Assert.Equal(after ? PortalSlotStatus.Active : PortalSlotStatus.Empty, (await SlotAsync(browser)).Status);
            var row = await RowAsync(start.Handle!); Assert.Equal(after ? PortalHandoffState.Completed : PortalHandoffState.Claimed, row.State);
            Assert.Equal(after, row.CompletionEnvelope is not null); return;
        }
        using var done = await FinalizeAsync(browser, source.Cookie!, claim.Claim!);
        Refused(await fault.ConsumeAsync(browser, done.BindingCookie!, done.CompletionCookie!, PortalKind.Teacher), PortalHandoffOutcome.Unavailable);
        Assert.Equal(after, (await RowAsync(start.Handle!)).Consumed); Assert.Equal(after, (await RowAsync(start.Handle!)).CompletionEnvelope is null);
        using var retry = await Service().ConsumeAsync(browser, done.BindingCookie!, done.CompletionCookie!, PortalKind.Teacher);
        Assert.Equal(after ? PortalHandoffOutcome.Stale : PortalHandoffOutcome.Success, retry.Outcome);
    }

    [Theory]
    [InlineData("claim-association")][InlineData("target-written")][InlineData("completion-write")][InlineData("encryption")][InlineData("disposal")]
    public async Task SqlProtectionAndDisposalFailuresCannotLeavePartialDestination(string phase)
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); using var start = await InitiateAsync(browser, source.Cookie!);
        if (phase == "claim-association")
        {
            Refused(await ClaimAsync(browser, source.Cookie!, start.Handle!, service: Service(new ReaderFault("UPDATE portal_auth.portal_handoffs"))), PortalHandoffOutcome.Unavailable);
            await using var db = _database.Context(); Assert.Empty(await db.Operations.ToListAsync()); Assert.Equal(PortalHandoffState.Pending, (await RowAsync(start.Handle!)).State); return;
        }
        using var claim = await ClaimAsync(browser, source.Cookie!, start.Handle!); await SettleAsync(claim.Claim!);
        IInterceptor? fault = phase == "target-written" ? new CommandFault("WITH locked AS MATERIALIZED") : phase == "completion-write" ? new ReaderFault("UPDATE portal_auth.portal_handoffs") : phase == "disposal" ? new DisposeFault() : null;
        if (phase == "encryption") _protector.Dispose();
        Refused(await FinalizeAsync(browser, source.Cookie!, claim.Claim!, service: Service(fault)), PortalHandoffOutcome.Unavailable);
        var committed = phase == "disposal"; Assert.Equal(committed ? PortalSlotStatus.Active : PortalSlotStatus.Empty, (await SlotAsync(browser)).Status);
        Assert.Equal(committed, (await RowAsync(start.Handle!)).CompletionEnvelope is not null);
    }

    [Theory]
    [InlineData("initiate")][InlineData("claim")][InlineData("finalize")][InlineData("consume")][InlineData("cancel")]
    public async Task CancellationBeforeAndAfterCommitNeverReturnsRawOutput(string phase)
    {
        foreach (var after in new[] { false, true })
        {
            var browser = await BrowserAsync(); using var source = await LoginAsync(browser); using var stop = new CancellationTokenSource();
            var gate = new CommitGate(); var service = Service(after ? new CommitCancellation(stop) : gate);
            PortalHandoffReceipt? receipt = null; byte[]? handle = null; PortalHandoffResult? completed = null;
            if (phase != "initiate") { using var started = await InitiateAsync(browser, source.Cookie!); handle = started.Handle!.ToArray(); }
            if (phase is "finalize" or "consume" or "cancel") { using var claim = await ClaimAsync(browser, source.Cookie!, handle!); receipt = claim.Claim!; await SettleAsync(receipt); }
            if (phase == "consume") completed = await FinalizeAsync(browser, source.Cookie!, receipt!);
            var pending = phase switch
            {
                "initiate" => InitiateAsync(browser, source.Cookie!, service: service, token: stop.Token),
                "claim" => ClaimAsync(browser, source.Cookie!, handle!, service: service, token: stop.Token),
                "finalize" => FinalizeAsync(browser, source.Cookie!, receipt!, service: service, token: stop.Token),
                "consume" => service.ConsumeAsync(browser, completed!.BindingCookie!, completed.CompletionCookie!, PortalKind.Teacher, stop.Token),
                _ => service.FailAsync(receipt!, true, stop.Token)
            };
            if (!after) { await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); stop.Cancel(); }
            Refused(await pending, PortalHandoffOutcome.Cancelled);
            if (phase == "finalize") Assert.Equal(after ? PortalSlotStatus.Active : PortalSlotStatus.Empty, (await SlotAsync(browser)).Status);
            if (phase == "claim") Assert.Equal(after ? PortalHandoffState.Claimed : PortalHandoffState.Pending, (await RowAsync(handle!)).State);
            if (phase == "consume") Assert.Equal(after, (await RowAsync(handle!)).Consumed);
            completed?.Dispose();
        }
    }

    [Theory]
    [InlineData("browser")][InlineData("binding")][InlineData("cookie")][InlineData("portal")]
    public async Task WrongCompletionProofCannotConsumeOrEraseRealResult(string mode)
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); using var done = await CompletedAsync(browser, source.Cookie!);
        var before = await SnapshotAsync(); Refused(await Service().ConsumeAsync(mode == "browser" ? RandomNumberGenerator.GetBytes(32) : browser,
            mode == "binding" ? RandomNumberGenerator.GetBytes(32) : done.BindingCookie!, mode == "cookie" ? RandomNumberGenerator.GetBytes(32) : done.CompletionCookie!,
            mode == "portal" ? PortalKind.Assistant : PortalKind.Teacher)); Assert.Equal(before, await SnapshotAsync());
        using var result = await Service().ConsumeAsync(browser, done.BindingCookie!, done.CompletionCookie!, PortalKind.Teacher); Assert.Equal(Response, result.Payload);
        var owned = result.Payload!; result.Dispose(); Assert.All(owned, b => Assert.Equal(0, b));
        var binding = done.BindingCookie!; var completion = done.CompletionCookie!; done.Dispose(); Assert.All(binding, b => Assert.Equal(0, b)); Assert.All(completion, b => Assert.Equal(0, b));
    }

    [Theory]
    [InlineData("tamper")][InlineData("swap")][InlineData("key")][InlineData("version")][InlineData("app")][InlineData("epoch")][InlineData("expired")][InlineData("root")]
    public async Task UnusableCompletionClearsCiphertextWithoutCredentialFallback(string mode)
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); var claim = await ClaimedAsync(browser, source.Cookie!); await SettleAsync(claim.Receipt);
        using var done = await FinalizeAsync(browser, source.Cookie!, claim.Receipt);
        var beforeRoot = await _database.ScalarAsync("SELECT row_to_json(r)::text FROM portal_auth.portal_roots r");
        if (mode == "swap")
        {
            using var other = await CompletedAsync(browser, source.Cookie!, to: PortalKind.Assistant);
            await _database.ExecuteAsync("UPDATE portal_auth.portal_handoffs SET completion_envelope=(SELECT completion_envelope FROM portal_auth.portal_handoffs WHERE target_portal=3) WHERE target_portal=2");
        }
        else if (mode == "key") _protector.Dispose();
        else await _database.ExecuteAsync(mode switch
        {
            "tamper" => "UPDATE portal_auth.portal_handoffs SET completion_envelope=set_byte(completion_envelope,10,get_byte(completion_envelope,10)#1)",
            "version" => "UPDATE portal_auth.portal_handoffs SET protection_version=protection_version+1",
            "app" => "UPDATE portal_auth.portal_handoffs SET target_application=decode('61','hex')",
            "epoch" => "UPDATE portal_auth.portal_handoffs SET authentication_epoch=decode('61','hex')",
            "root" => "UPDATE portal_auth.portal_roots SET status=2",
            _ => "UPDATE portal_auth.portal_handoffs SET created_at=clock_timestamp()-interval '4 seconds',handle_deadline=clock_timestamp()-interval '1 second',completed_at=clock_timestamp()-interval '2 seconds',completion_deadline=clock_timestamp()-interval '1 second'"
        });
        Refused(await Service().ConsumeAsync(browser, done.BindingCookie!, done.CompletionCookie!, PortalKind.Teacher));
        var row = await RowAsync(claim.Handle); Assert.True(row.Consumed); Assert.Null(row.CompletionEnvelope);
        Refused(await Service().ConsumeAsync(browser, done.BindingCookie!, done.CompletionCookie!, PortalKind.Teacher));
        if (mode is not ("root" or "swap")) Assert.Equal(beforeRoot, await _database.ScalarAsync("SELECT row_to_json(r)::text FROM portal_auth.portal_roots r"));
    }

    [Theory]
    [InlineData("issuer")][InlineData("subject")][InlineData("encoding")][InlineData("length")][InlineData("same-portal")][InlineData("unknown-portal")]
    public async Task InvalidAndNonOrdinalSourceMetadataNeverCreatesHandle(string mode)
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); var before = await SnapshotAsync();
        Refused(await Service().InitiateAsync(browser, source.Cookie!, PortalKind.Student, mode == "issuer" ? Issuer.ToLowerInvariant() : Issuer,
            mode == "subject" ? Subject.Normalize() : mode == "encoding" ? "\ud800" : mode == "length" ? new string('界',683) : Subject,
            mode == "same-portal" ? PortalKind.Student : mode == "unknown-portal" ? (PortalKind)99 : PortalKind.Teacher, App(PortalKind.Teacher)));
        Assert.Equal(before, await SnapshotAsync());
    }

    [Theory]
    [InlineData("empty")][InlineData("oversize")][InlineData("unspecified")][InlineData("infinite")][InlineData("account")][InlineData("app")]
    public async Task InvalidFinalInputNeverInstallsAndCannotCancelAnotherClaim(string mode)
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); var claim = await ClaimedAsync(browser, source.Cookie!); await SettleAsync(claim.Receipt);
        var before = await SnapshotAsync(); var deadline = DateTime.UtcNow.AddMinutes(1);
        Refused(await Service().FinalizeAsync(browser, source.Cookie!, claim.Receipt, Issuer, mode == "account" ? "other-account" : Subject,
            PortalKind.Teacher, mode == "app" ? "wrong" : App(PortalKind.Teacher), mode == "unspecified" ? DateTime.SpecifyKind(deadline,DateTimeKind.Unspecified) : mode == "infinite" ? DateTime.MaxValue : deadline,
            mode == "empty" ? [] : mode == "oversize" ? new byte[61441] : Response));
        Assert.Equal(before, await SnapshotAsync());
    }

    [Fact]
    public async Task InvalidLimitsAndGenerationOverflowFailWithoutPartialWrite()
    {
        Assert.Equal(9, new PortalHandoffLimits().PerBrowser); Assert.Equal(20, new PortalHandoffLimits().PerAccount); Assert.Equal(10000, new PortalHandoffLimits().Global);
        foreach (var limits in new[] { new PortalHandoffLimits { PerBrowser=0 }, new PortalHandoffLimits { PerAccount=0 }, new PortalHandoffLimits { Global=0 }, new PortalHandoffLimits { PerBrowser=10001 }, new PortalHandoffLimits { PerAccount=10001 } })
            Assert.Equal("Invalid Portal handoff limits.", Assert.Throws<ArgumentException>(() => Service(limits: limits)).Message);
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser);
        await _database.ExecuteAsync("UPDATE portal_auth.portal_slots SET generation=9223372036854775807 WHERE portal=2");
        var claim = await ClaimedAsync(browser, source.Cookie!); await SettleAsync(claim.Receipt); Refused(await FinalizeAsync(browser, source.Cookie!, claim.Receipt));
        Assert.Equal(long.MaxValue, (await SlotAsync(browser)).Generation); Assert.Equal(PortalSlotStatus.Empty, (await SlotAsync(browser)).Status);
    }

    [Fact]
    public async Task AdditiveMigrationPreservesPriorPopulatedAggregateAndRetainedRowsBlockDowngrade()
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser);
        using var operation = await Operations().AcquireAsync(source.Root!.RootId, Issuer, Subject, source.Root.AuthenticationEpoch, "OTHER");
        var before = await SnapshotAsync(); await using (var db = _database.Context()) await db.GetService<IMigrator>().MigrateAsync(Previous);
        await using (var db = _database.Context()) { await db.Database.MigrateAsync(); await db.Database.MigrateAsync(); Assert.False(db.Database.HasPendingModelChanges()); }
        Assert.Equal(before, await SnapshotAsync());
        using var start = await InitiateAsync(browser, source.Cookie!); Assert.Equal(PortalHandoffOutcome.Success, start.Outcome);
        await using (var db = _database.Context()) Assert.NotNull(await Record.ExceptionAsync(() => db.GetService<IMigrator>().MigrateAsync(Previous)));
        await using (var db = _database.Context()) Assert.Contains(Current, await db.Database.GetAppliedMigrationsAsync());
        Assert.Equal(PortalHandoffState.Pending, (await RowAsync(start.Handle!)).State);
    }

    [Theory]
    [InlineData("conflict")][InlineData("cancel")][InlineData("denied")]
    public async Task FailedMigrationCannotStampOrDamagePriorTables(string mode)
    {
        await using (var db = _database.Context()) await db.GetService<IMigrator>().MigrateAsync(Previous);
        if (mode == "conflict")
        {
            await _database.ExecuteAsync("CREATE TABLE portal_auth.portal_handoffs(value int); INSERT INTO portal_auth.portal_handoffs VALUES(123)");
            await using var db = _database.Context(); Assert.NotNull(await Record.ExceptionAsync(() => db.Database.MigrateAsync()));
            Assert.Equal(123, await _database.ScalarAsync("SELECT value FROM portal_auth.portal_handoffs")); await _database.ExecuteAsync("DROP TABLE portal_auth.portal_handoffs");
        }
        else if (mode == "cancel")
        {
            await using var blocker = _database.Context(); await using var tx = await blocker.Database.BeginTransactionAsync(); await blocker.Database.ExecuteSqlRawAsync("LOCK TABLE portal_auth.portal_slots IN ACCESS EXCLUSIVE MODE");
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(1)); await using var db = _database.Context(); Assert.NotNull(await Record.ExceptionAsync(() => db.Database.MigrateAsync(stop.Token))); Assert.True(stop.IsCancellationRequested); await tx.RollbackAsync();
        }
        else
        {
            var role = "portal_test_"+Guid.NewGuid().ToString("N");
            await _database.ExecuteAsync($"CREATE ROLE {role} NOLOGIN; GRANT USAGE ON SCHEMA portal_auth TO {role}; GRANT SELECT,INSERT,DELETE ON portal_auth.\"__EFMigrationsHistory\" TO {role}");
            try { await using var db = _database.Context(new NpgsqlConnectionStringBuilder(_database.Connection) { Options=$"-c role={role}" }.ConnectionString); Assert.NotNull(await Record.ExceptionAsync(() => db.Database.MigrateAsync())); }
            finally { await _database.ExecuteAsync($"DROP OWNED BY {role}; DROP ROLE {role}"); }
        }
        await using (var db = _database.Context()) Assert.DoesNotContain(Current, await db.Database.GetAppliedMigrationsAsync());
        Assert.Equal(0L, await _database.ScalarAsync("SELECT count(*) FROM pg_tables WHERE schemaname='portal_auth' AND tablename='portal_handoffs'"));
        await using (var db = _database.Context()) await db.Database.MigrateAsync(); await BrowserAsync();
    }

    [Fact]
    public async Task DatabaseEnforcesShapeGroupsUniqueAssociationAndRestrictiveReferences()
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); var claim = await ClaimedAsync(browser, source.Cookie!);
        foreach (var assignment in new[] { "handle_digest=decode('ab','hex')", "context_digest=decode('ab','hex')", "source_binding_digest=decode('ab','hex')", "root_id=decode('ab','hex')", "issuer=decode('','hex')", "subject=decode(repeat('ab',2049),'hex')", "authentication_epoch=decode('','hex')", "target_application=decode('','hex')", "source_portal=target_portal", "target_portal=4", "state=9", "source_generation=0", "target_generation=0", "operation_id=NULL", "operation_fence=NULL", "credential_version=0", "target_binding_digest=decode('ab','hex')", "new_generation=2", "consumed=true", "created_at='-infinity'", "updated_at=created_at-interval '1 second'", "handle_deadline=created_at", "handle_deadline=created_at+interval '61 seconds'", "source_deadline='infinity'" })
            Assert.NotNull(await Record.ExceptionAsync(() => _database.ExecuteAsync($"UPDATE portal_auth.portal_handoffs SET {assignment}")));
        foreach (var sql in new[] { "DELETE FROM portal_auth.portal_roots", "DELETE FROM portal_auth.portal_browser_contexts", "DELETE FROM portal_auth.portal_slots", "INSERT INTO portal_auth.portal_handoffs SELECT * FROM portal_auth.portal_handoffs", "UPDATE portal_auth.portal_handoffs SET root_id=decode(repeat('ab',32),'hex')" })
            Assert.NotNull(await Record.ExceptionAsync(() => _database.ExecuteAsync(sql)));
        await SettleAsync(claim.Receipt); using var done = await FinalizeAsync(browser, source.Cookie!, claim.Receipt);
        foreach (var assignment in new[] { "completion_digest=NULL", "completion_digest=decode('ab','hex')", "completion_envelope=NULL", "completion_envelope=decode('02ab','hex')", "completion_envelope=decode('01'||repeat('ab',65536),'hex')", "new_binding_digest=NULL", "new_generation=0", "new_generation=target_generation", "protection_version=0", "session_deadline=source_deadline+interval '1 second'", "completion_deadline=completed_at", "completion_deadline=completed_at+interval '61 seconds'", "completed_at=handle_deadline", "completion_deadline='infinity'", "state=4" })
            Assert.NotNull(await Record.ExceptionAsync(() => _database.ExecuteAsync($"UPDATE portal_auth.portal_handoffs SET {assignment}")));
        var second = await ClaimedAsync(browser, source.Cookie!, to: PortalKind.Assistant);
        Assert.NotNull(await Record.ExceptionAsync(() => _database.ExecuteAsync("UPDATE portal_auth.portal_handoffs SET operation_id=(SELECT operation_id FROM portal_auth.portal_handoffs WHERE target_portal=2) WHERE target_portal=3")));
        Assert.Equal(PortalHandoffState.Claimed, (await RowAsync(second.Handle)).State);
    }

    [Theory]
    [InlineData("future")][InlineData("column")][InlineData("constraint")][InlineData("foreign-key")][InlineData("index")][InlineData("missing")]
    public async Task EveryEntryFailsClosedOnUnknownOrChangedCatalog(string mode)
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); var claim = await ClaimedAsync(browser, source.Cookie!); await SettleAsync(claim.Receipt);
        var connection = _database.Connection;
        if (mode == "missing") connection = new NpgsqlConnectionStringBuilder(connection) { Database="portal_missing_"+Guid.NewGuid().ToString("N") }.ConnectionString;
        else await _database.ExecuteAsync(mode switch {
            "future" => "INSERT INTO portal_auth.\"__EFMigrationsHistory\" VALUES ('999999_Unknown','10.0.13')",
            "column" => "ALTER TABLE portal_auth.portal_handoffs ADD COLUMN forbidden text",
            "constraint" => "ALTER TABLE portal_auth.portal_handoffs DROP CONSTRAINT ck_portal_handoffs_state",
            "foreign-key" => "ALTER TABLE portal_auth.portal_handoffs DROP CONSTRAINT fk_portal_handoffs_root",
            _ => "DROP INDEX portal_auth.ix_portal_handoffs_completion" });
        var service = new Handoffs(Options(connection: connection), _protector); var before = await SnapshotAsync();
        Refused(await InitiateAsync(browser, source.Cookie!, service: service), PortalHandoffOutcome.Unavailable);
        Refused(await ClaimAsync(browser, source.Cookie!, claim.Handle, service: service), PortalHandoffOutcome.Unavailable);
        Refused(await FinalizeAsync(browser, source.Cookie!, claim.Receipt, service: service), PortalHandoffOutcome.Unavailable);
        Refused(await service.FailAsync(claim.Receipt), PortalHandoffOutcome.Unavailable);
        Refused(await service.ConsumeAsync(browser, source.Cookie!, new byte[32], PortalKind.Teacher), PortalHandoffOutcome.Unavailable);
        Assert.Equal(before, await SnapshotAsync());
    }

    [Fact]
    public async Task RestartWithFreshReaderPreservesClaimFenceDestinationAndOneTimeCompletion()
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); using var done = await CompletedAsync(browser, source.Cookie!);
        var claim = await ClaimedAsync(browser, source.Cookie!, to: PortalKind.Assistant);
        var before = await SnapshotAsync(); var container = Environment.GetEnvironmentVariable("PORTAL_AUTH_TEST_CONTAINER"); Assert.False(string.IsNullOrEmpty(container));
        using var metadata = System.Text.Json.JsonDocument.Parse(await PortalSessionPersistenceTests.DockerAsync("inspect", container!)); var info = metadata.RootElement[0];
        Assert.Equal("true", info.GetProperty("Config").GetProperty("Labels").GetProperty("ruoyu.portal-auth-tests").GetString());
        var mapping=info.GetProperty("NetworkSettings").GetProperty("Ports").GetProperty("5432/tcp")[0]; Assert.Equal("127.0.0.1",mapping.GetProperty("HostIp").GetString());
        Assert.Equal(new NpgsqlConnectionStringBuilder(_database.Connection).Port.ToString(),mapping.GetProperty("HostPort").GetString());
        var previous=await _database.ScalarAsync("SELECT pg_postmaster_start_time()");
        await PortalSessionPersistenceTests.DockerAsync("exec","-u","postgres",container!,"pg_ctl","-D","/var/lib/postgresql/data","-m","fast","-w","restart");
        Assert.NotEqual(previous,await _database.ScalarAsync("SELECT pg_postmaster_start_time()")); Assert.Equal(before,await SnapshotAsync());
        Assert.True(PortalPayloadProtector.TryCreate(_directory,out var fresh));
        using(fresh)
        {
            var service=new Handoffs(Options(),fresh!); Refused(await ClaimAsync(browser,source.Cookie!,claim.Handle,PortalKind.Assistant,service),PortalHandoffOutcome.Stale);
            using var consumed=await service.ConsumeAsync(browser,done.BindingCookie!,done.CompletionCookie!,PortalKind.Teacher); Assert.Equal(Response,consumed.Payload);
            Refused(await service.ConsumeAsync(browser,done.BindingCookie!,done.CompletionCookie!,PortalKind.Teacher));
            Assert.Equal(PortalHandoffOutcome.Success,(await service.FailAsync(claim.Receipt,true)).Outcome);
            using var denied=await new PortalRootOperations(Options(),fresh!).PrepareToSendAsync(claim.Receipt.Operation); Assert.Null(denied.Refresh);
        }
    }

    [Fact]
    public async Task DiagnosticsAndOwnedOutputsContainNoAccidentalSecrets()
    {
        var browser=await BrowserAsync();using var source=await LoginAsync(browser);var messages=new List<string>();
        var options=new DbContextOptionsBuilder<PortalSessionDbContext>(Options()).EnableSensitiveDataLogging().EnableDetailedErrors().LogTo(messages.Add).Options;
        var service=new Handoffs(options,_protector);using var start=await InitiateAsync(browser,source.Cookie!,service:service);using var claim=await ClaimAsync(browser,source.Cookie!,start.Handle!,service:service);
        await SettleAsync(claim.Claim!);using var done=await FinalizeAsync(browser,source.Cookie!,claim.Claim!,service:service);using var consumed=await service.ConsumeAsync(browser,done.BindingCookie!,done.CompletionCookie!,PortalKind.Teacher);
        var row=await RowAsync(start.Handle!);var text=service.ToString()+start+claim+claim.Claim+claim.Claim!.Operation+done+consumed+row+new PortalHandoffLimits()+string.Join('\n',messages);
        foreach(var canary in new[]{Issuer,Subject,Encoding.UTF8.GetString(Refresh),Encoding.UTF8.GetString(Response),Convert.ToHexString(browser),Convert.ToHexString(source.Cookie!),Convert.ToBase64String(start.Handle!),Convert.ToHexString(row.HandleDigest),Convert.ToHexString(done.BindingCookie!),Convert.ToHexString(done.CompletionCookie!),_database.Connection}) Assert.DoesNotContain(canary,text,StringComparison.Ordinal);
        Assert.Empty(messages);var owned=start.Handle!;start.Dispose();Assert.All(owned,b=>Assert.Equal(0,b)); Assert.Equal("HANDOFF-VALIDATED-ACCESS-PROFILE-CANARY",Encoding.UTF8.GetString(Response));
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task SourceMutationWhileClaimWaitsCannotAcquireOperation(bool replace)
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); using var start = await InitiateAsync(browser, source.Cookie!);
        await using var blocker = _database.Context(); await using var tx = await blocker.Database.BeginTransactionAsync();
        await blocker.Database.ExecuteSqlRawAsync("SELECT * FROM portal_auth.portal_roots FOR UPDATE");
        var pending = ClaimAsync(browser, source.Cookie!, start.Handle!); await WaitForLockAsync("transactionid");
        if (replace) using (await LoginAsync(browser).WaitAsync(TimeSpan.FromSeconds(5))) { }
        else await LogoutAsync(browser, source.Cookie!).WaitAsync(TimeSpan.FromSeconds(5));
        await tx.RollbackAsync(); Refused(await pending); Assert.Equal(PortalHandoffState.Cancelled, (await RowAsync(start.Handle!)).State);
        await using var db = _database.Context(); Assert.Empty(await db.Operations.ToListAsync());
    }

    [Theory]
    [InlineData("before")][InlineData("claim-write")][InlineData("target-write")][InlineData("consume-write")]
    public async Task CancellationWithinMutablePhasesRollsBackUnconfirmedOutputs(string phase)
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser); using var stop = new CancellationTokenSource();
        if (phase == "before") { stop.Cancel(); Refused(await InitiateAsync(browser, source.Cookie!, token:stop.Token), PortalHandoffOutcome.Cancelled); return; }
        using var start = await InitiateAsync(browser, source.Cookie!);
        if (phase == "claim-write")
        {
            var gate = new ReaderGate("UPDATE portal_auth.portal_handoffs", true);
            var pending = ClaimAsync(browser, source.Cookie!, start.Handle!, service:Service(gate), token:stop.Token);
            await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); stop.Cancel(); Refused(await pending, PortalHandoffOutcome.Cancelled);
            await using var db = _database.Context(); Assert.Empty(await db.Operations.ToListAsync()); Assert.Equal(PortalHandoffState.Pending, (await RowAsync(start.Handle!)).State); return;
        }
        using var claim = await ClaimAsync(browser, source.Cookie!, start.Handle!); await SettleAsync(claim.Claim!);
        if (phase == "target-write")
        {
            Refused(await FinalizeAsync(browser,source.Cookie!,claim.Claim!,service:Service(new CommandCancellation("UPDATE portal_auth.portal_slots",stop)),token:stop.Token),PortalHandoffOutcome.Cancelled);
            Assert.Equal(PortalSlotStatus.Empty,(await SlotAsync(browser)).Status); Assert.Null((await RowAsync(start.Handle!)).CompletionEnvelope); return;
        }
        using var done=await FinalizeAsync(browser,source.Cookie!,claim.Claim!);
        var consumeGate=new ReaderGate("UPDATE portal_auth.portal_handoffs",true);
        var consuming=Service(consumeGate).ConsumeAsync(browser,done.BindingCookie!,done.CompletionCookie!,PortalKind.Teacher,stop.Token);
        await consumeGate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));stop.Cancel();Refused(await consuming,PortalHandoffOutcome.Cancelled);
        Assert.False((await RowAsync(start.Handle!)).Consumed);using var retry=await Service().ConsumeAsync(browser,done.BindingCookie!,done.CompletionCookie!,PortalKind.Teacher);Assert.Equal(Response,retry.Payload);
    }

    [Theory]
    [InlineData("epoch")][InlineData("account")][InlineData("revoked")]
    public async Task FinalizationRechecksPersistedRootIdentityAndEpoch(string mode)
    {
        var browser=await BrowserAsync();using var source=await LoginAsync(browser);var claim=await ClaimedAsync(browser,source.Cookie!);await SettleAsync(claim.Receipt);
        await _database.ExecuteAsync("UPDATE portal_auth.portal_roots SET "+(mode=="epoch"?"authentication_epoch=decode('61','hex')":mode=="account"?"subject=decode('61','hex')":"status=3"));
        Refused(await FinalizeAsync(browser,source.Cookie!,claim.Receipt));Assert.Equal(PortalSlotStatus.Empty,(await SlotAsync(browser)).Status);Assert.Equal(PortalHandoffState.Failed,(await RowAsync(claim.Handle)).State);
    }

    [Fact]
    public async Task UncertainRotationReadbackAllowsOnlyExactSettledClaimAndNeverProviderReplay()
    {
        var browser=await BrowserAsync();using var source=await LoginAsync(browser);using var teacher=await CompletedAsync(browser,source.Cookie!);
        var claim=await ClaimedAsync(browser,teacher.BindingCookie!,PortalKind.Teacher,PortalKind.Student);
        using var send=await Operations().PrepareToSendAsync(claim.Receipt.Operation);
        using var lost=await Operations(new CommitFault(true)).CompleteRotationAsync(claim.Receipt.Operation,"UNKNOWN-ACK-REPLACEMENT"u8.ToArray());Assert.Equal(PortalOperationOutcome.Unavailable,lost.Outcome);
        using var read=await Operations().ReadAsync(claim.Receipt.Operation);Assert.Equal(PortalOperationState.Succeeded,read.State);Assert.Equal(2,read.ResultVersion);
        using var replay=await Operations().PrepareToSendAsync(claim.Receipt.Operation);Assert.Null(replay.Refresh);
        using var result=await FinalizeAsync(browser,teacher.BindingCookie!,claim.Receipt,PortalKind.Student);Assert.Equal(PortalHandoffOutcome.Success,result.Outcome);
        await using var db=_database.Context();Assert.Equal(2,(await db.Roots.SingleAsync()).CredentialVersion);
    }

    [Fact]
    public async Task MaximumStrictApplicationAndPayloadRoundTripAndDeniedConsumeRetainsCiphertext()
    {
        var browser=await BrowserAsync();using var source=await LoginAsync(browser);var app=new string('界',682)+"é";
        using var start=await Service().InitiateAsync(browser,source.Cookie!,PortalKind.Student,Issuer,Subject,PortalKind.Teacher,app);
        using var claim=await Service().ClaimAsync(browser,source.Cookie!,start.Handle!,PortalKind.Teacher,app);Assert.Equal(PortalHandoffOutcome.Success,claim.Outcome);await SettleAsync(claim.Claim!);
        var payload=RandomNumberGenerator.GetBytes(61440);using var result=await Service().FinalizeAsync(browser,source.Cookie!,claim.Claim!,Issuer,Subject,PortalKind.Teacher,app,DateTime.UtcNow.AddMinutes(1),payload);
        Assert.Equal(PortalHandoffOutcome.Success,result.Outcome);Assert.Equal(app,(await RowAsync(start.Handle!)).TargetApplication);
        var role="portal_test_"+Guid.NewGuid().ToString("N");await _database.ExecuteAsync($"CREATE ROLE {role} NOLOGIN; GRANT USAGE ON SCHEMA portal_auth TO {role}; GRANT SELECT ON ALL TABLES IN SCHEMA portal_auth TO {role}");
        try
        {
            var options=Options(connection:new NpgsqlConnectionStringBuilder(_database.Connection){Options=$"-c role={role}"}.ConnectionString);
            Refused(await new Handoffs(options,_protector).ConsumeAsync(browser,result.BindingCookie!,result.CompletionCookie!,PortalKind.Teacher),PortalHandoffOutcome.Unavailable);
            Assert.False((await RowAsync(start.Handle!)).Consumed);Assert.NotNull((await RowAsync(start.Handle!)).CompletionEnvelope);
        }
        finally { await _database.ExecuteAsync($"DROP OWNED BY {role}; DROP ROLE {role}"); }
        using var consumed=await Service().ConsumeAsync(browser,result.BindingCookie!,result.CompletionCookie!,PortalKind.Teacher);Assert.Equal(payload,consumed.Payload);
    }

    [Fact]
    public async Task HandleDeadlineIsAlsoCappedByCurrentContext()
    {
        var browser = await BrowserAsync(); using var source = await LoginAsync(browser);
        await _database.ExecuteAsync("UPDATE portal_auth.portal_browser_contexts SET absolute_deadline=clock_timestamp()+interval '30 seconds'");
        var deadline = (DateTime)(await _database.ScalarAsync("SELECT absolute_deadline FROM portal_auth.portal_browser_contexts"))!;
        using var start = await InitiateAsync(browser, source.Cookie!); Assert.Equal(PortalHandoffOutcome.Success,start.Outcome);Assert.Equal(deadline,start.Deadline);
        Assert.True(start.Deadline < source.AbsoluteDeadline);
    }

    private async Task WaitForLockAsync(string kind)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while ((long)(await _database.ScalarAsync($"SELECT count(*) FROM pg_locks WHERE locktype='{kind}' AND NOT granted"))! == 0) await Task.Delay(10, timeout.Token);
    }
    private async Task UntilAsync(DateTime deadline)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while ((DateTime)(await _database.ScalarAsync("SELECT clock_timestamp()"))! < deadline) await Task.Delay(10, timeout.Token);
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
    private sealed class CommandFault(string text) : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        { if (command.CommandText.Contains(text, StringComparison.Ordinal)) throw new InvalidOperationException("SYNTHETIC " + Encoding.UTF8.GetString(Refresh)); return ValueTask.FromResult(result); }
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
