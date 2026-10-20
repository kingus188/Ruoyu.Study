using System.Data;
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
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Admission;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Bindings;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Operations;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Protection;
using Ruoyu.Study.PortalAuthBff.Shared.Tests.TestInfrastructure;
using Xunit;

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests;

[Collection("Portal PostgreSQL")]
public sealed class PortalBindingsTests : IAsyncLifetime
{
    private PortalPostgresDatabase _database = null!;
    private PortalPayloadProtector _protector = null!;
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "portal-bindings-" + Guid.NewGuid().ToString("N"));
    private const string Issuer = " BINDING-ISSUER-界\0é ";
    private const string Subject = " BINDING-SUBJECT-界\0e\u0301 ";
    private const string App = "USER";
    private static readonly byte[] Refresh = "BINDING-REFRESH-CANARY"u8.ToArray();
    private const string Previous = "20261020000200_PortalRootOperations";
    private const string Current = "20261020000300_PortalBrowserBindings";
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
    private PortalBindings Service(IInterceptor? interceptor = null, PortalBindingLimits? limits = null, PortalRootLimits? roots = null)
        => new(Options(interceptor), _protector, limits, roots);
    private PortalRootOperations Operations(IInterceptor? interceptor = null) => new(Options(interceptor), _protector);
    private async Task<byte[]> BrowserAsync()
    { using var result = await Service().BootstrapAsync(); Assert.Equal(PortalBindingOutcome.Success, result.Outcome); return result.Cookie!.ToArray(); }
    private async Task<PortalSlotReceipt> CaptureAsync(byte[] browser, PortalKind portal = PortalKind.Student)
    { using var result = await Service().CaptureAsync(browser, portal); Assert.Equal(PortalBindingOutcome.Success, result.Outcome); return result.Slot!; }
    private Task<PortalBindingResult> EstablishAsync(byte[] browser, PortalSlotReceipt receipt, PortalBindings? service = null,
        string subject = Subject, DateTime? deadline = null, CancellationToken token = default)
        => (service ?? Service()).EstablishAsync(browser, receipt, Issuer, subject, App, IdentityTokenGrant.Password, Refresh, deadline ?? DateTime.UtcNow.AddMinutes(10), token);
    private async Task<PortalBindingResult> LoginAsync(byte[] browser, PortalKind portal = PortalKind.Student, string subject = Subject)
    { var result = await EstablishAsync(browser, await CaptureAsync(browser, portal), subject: subject); Assert.Equal(PortalBindingOutcome.Success, result.Outcome); return result; }
    private Task<PortalBindingResult> ResolveAsync(byte[] browser, PortalBindingResult login, string subject = Subject)
        => Service().ResolveAsync(browser, login.Cookie!, login.Slot!.Portal, Issuer, subject);
    private Task<PortalBindingResult> LogoutAsync(byte[] browser, PortalBindingResult login, string subject = Subject)
        => Service().InvalidateAsync(browser, login.Cookie!, login.Slot!.Portal, Issuer, subject);
    private async Task<long> CountAsync(string table) => (long)(await _database.ScalarAsync($"SELECT count(*) FROM portal_auth.{table}"))!;
    private async Task<PortalSlot> SlotAsync(byte[] browser, PortalKind portal = PortalKind.Student)
    { var digest = SHA256.HashData(browser); await using var db = _database.Context(); return await db.Slots.AsNoTracking().SingleAsync(s => s.ContextDigest == digest && s.Portal == portal); }
    private async Task<PortalBrowserContext> ContextAsync(byte[] browser)
    { var digest = SHA256.HashData(browser); await using var db = _database.Context(); return await db.BrowserContexts.AsNoTracking().SingleAsync(s => s.Digest == digest); }
    private async Task<string> SnapshotAsync() => (string)(await _database.ScalarAsync("""
        SELECT (SELECT coalesce(jsonb_agg(to_jsonb(r) ORDER BY id),'[]')::text FROM portal_auth.portal_roots r) ||
        (SELECT coalesce(jsonb_agg(to_jsonb(c) ORDER BY digest),'[]')::text FROM portal_auth.portal_browser_contexts c) ||
        (SELECT coalesce(jsonb_agg(to_jsonb(s) ORDER BY context_digest,portal),'[]')::text FROM portal_auth.portal_slots s) ||
        (SELECT coalesce(jsonb_agg(to_jsonb(o) ORDER BY root_id),'[]')::text FROM portal_auth.portal_root_operations o)
        """))!;
    private static void Refused(PortalBindingResult result, PortalBindingOutcome? outcome = null)
    {
        using (result)
        { if (outcome.HasValue) Assert.Equal(outcome.Value, result.Outcome); else Assert.NotEqual(PortalBindingOutcome.Success, result.Outcome);
          Assert.Null(result.Cookie); Assert.Null(result.Root); Assert.Null(result.Slot); }
    }

    [Theory]
    [InlineData(PortalKind.Student, IdentityTokenGrant.Password)][InlineData(PortalKind.Student, IdentityTokenGrant.Sms)]
    [InlineData(PortalKind.Teacher, IdentityTokenGrant.Password)][InlineData(PortalKind.Teacher, IdentityTokenGrant.Sms)]
    [InlineData(PortalKind.Assistant, IdentityTokenGrant.Password)][InlineData(PortalKind.Assistant, IdentityTokenGrant.Sms)]
    public async Task RealLifecycleFeedsExistingOperationsAndPreservesOtherSlots(PortalKind portal, IdentityTokenGrant grant)
    {
        var browser = await BrowserAsync(); var context = await ContextAsync(browser);
        Assert.False(context.Established); Assert.Equal(TimeSpan.FromSeconds(60), context.AbsoluteDeadline - context.CreatedAt);
        Assert.Equal(3, await CountAsync("portal_slots")); Assert.Equal(0, await CountAsync("portal_roots"));
        var capture = await CaptureAsync(browser, portal); Assert.Equal(1, capture.Generation); Assert.Null(capture.BindingDigest);
        var deadline = DateTime.UtcNow.AddMinutes(2).AddTicks(7);
        using var login = await Service().EstablishAsync(browser, capture, Issuer, Subject, App, grant, Refresh, deadline);
        Assert.Equal(PortalBindingOutcome.Success, login.Outcome); Assert.Equal(2, login.Slot!.Generation);
        Assert.Equal(deadline.Ticks - deadline.Ticks % 10, login.AbsoluteDeadline!.Value.Ticks);
        Assert.NotEqual(browser, login.Cookie); Assert.NotEqual(browser, login.Slot.ContextDigest); Assert.NotEqual(login.Cookie, login.Slot.BindingDigest);
        await using var db = _database.Context(); var root = await db.Roots.SingleAsync(); var slot = await SlotAsync(browser, portal);
        Assert.Equal(root.Id, slot.RootId); Assert.Equal(root.BrowserContextDigest, context.Digest); Assert.Equal(Subject, slot.Subject);
        Assert.Equal(root.AuthenticationEpoch, slot.AuthenticationEpoch); Assert.Equal(root.AbsoluteDeadline, slot.AbsoluteDeadline);
        Assert.Equal(root.AbsoluteDeadline, (await ContextAsync(browser)).AbsoluteDeadline); Assert.True((await ContextAsync(browser)).Established);
        Assert.NotEqual(Refresh, root.RefreshEnvelope); Assert.Equal(SHA256.HashData(login.Cookie!), slot.BindingDigest);
        Assert.All(await db.Slots.Where(s => s.Portal != portal).ToListAsync(), s => { Assert.Equal(1, s.Generation); Assert.Equal(PortalSlotStatus.Empty, s.Status); Assert.Null(s.RootId); });
        using var resolved = await ResolveAsync(browser, login); Assert.Equal(PortalBindingOutcome.Success, resolved.Outcome);
        foreach (var target in new[] { "TEACHER", App })
        {
            using var acquired = await Operations().AcquireAsync(resolved.Root!.RootId, Issuer, Subject, resolved.Root.AuthenticationEpoch, target);
            Assert.Equal(PortalOperationOutcome.Success, acquired.Outcome);
            using var sent = await Operations().PrepareToSendAsync(acquired.Receipt!); Assert.Equal(Refresh, sent.Refresh);
            using var completed = target == App ? await Operations().CompleteRotationAsync(acquired.Receipt!, "NEW-REFRESH"u8.ToArray()) : await Operations().CompleteCrossApplicationAsync(acquired.Receipt!);
            Assert.Equal(PortalOperationOutcome.Success, completed.Outcome);
        }
        using var afterRotation = await ResolveAsync(browser, login); Assert.Equal(PortalBindingOutcome.Success, afterRotation.Outcome);
        await using var fresh = _database.Context(); var rotated = await fresh.Roots.SingleAsync(); Assert.Equal(2, rotated.CredentialVersion);
        Assert.Equal(root.AuthenticationEpoch, rotated.AuthenticationEpoch); Assert.Equal(root.AbsoluteDeadline, rotated.AbsoluteDeadline);
        Assert.Equal(login.Slot.Generation, (await SlotAsync(browser, portal)).Generation);
        var text = await SnapshotAsync(); Assert.DoesNotContain(Convert.ToHexString(browser).ToLowerInvariant(), text); Assert.DoesNotContain(Convert.ToHexString(login.Cookie!).ToLowerInvariant(), text); Assert.DoesNotContain(Encoding.UTF8.GetString(Refresh), text);
        var owned = login.Cookie!; login.Dispose(); Assert.All(owned, b => Assert.Equal(0, b)); Assert.Equal("BINDING-REFRESH-CANARY", Encoding.UTF8.GetString(Refresh));
    }

    [Theory]
    [InlineData("wrong-context")][InlineData("wrong-binding")][InlineData("portal")][InlineData("empty")]
    [InlineData("issuer-case")][InlineData("subject-case")][InlineData("whitespace")][InlineData("nul")][InlineData("unicode")]
    [InlineData("missing-context")][InlineData("missing-binding")][InlineData("short")][InlineData("unknown-portal")][InlineData("bad-encoding")]
    public async Task ExactCookiesPortalAndOrdinalAccountAreRequired(string mode)
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser); var before = await SnapshotAsync();
        var context = browser; var binding = login.Cookie!; var portal = PortalKind.Student; var issuer = Issuer; var subject = Subject;
        switch (mode)
        {
            case "wrong-context": context = RandomNumberGenerator.GetBytes(32); break;
            case "wrong-binding": binding = RandomNumberGenerator.GetBytes(32); break;
            case "portal": portal = PortalKind.Teacher; break;
            case "empty": binding = []; break;
            case "issuer-case": issuer = issuer.ToLowerInvariant(); break;
            case "subject-case": subject = subject.ToLowerInvariant(); break;
            case "whitespace": subject = subject.Trim(); break;
            case "nul": subject = subject.Replace("\0", ""); break;
            case "unicode": subject = subject.Normalize(); break;
            case "missing-context": context = null!; break;
            case "missing-binding": binding = null!; break;
            case "short": context = new byte[31]; break;
            case "unknown-portal": portal = (PortalKind)99; break;
            case "bad-encoding": subject = "\ud800"; break;
        }
        Refused(await Service().ResolveAsync(context, binding, portal, issuer, subject));
        Refused(await Service().InvalidateAsync(context, binding, portal, issuer, subject));
        Assert.Equal(before, await SnapshotAsync());
    }

    [Theory]
    [InlineData("epoch")][InlineData("browser")][InlineData("issuer")][InlineData("subject")][InlineData("revoked")][InlineData("unusable")][InlineData("root-expired")][InlineData("binding-expired")]
    public async Task PersistedRootAuthorityCannotBeSubstituted(string mode)
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser);
        var assignment = mode switch
        {
            "epoch" => "authentication_epoch=decode('6162','hex')", "browser" => "browser_context_digest=decode(repeat('ab',32),'hex')",
            "issuer" => "issuer=decode('61','hex')", "subject" => "subject=decode('61','hex')", "revoked" => "status=3", "unusable" => "status=2",
            _ => "created_at=clock_timestamp()-interval '2 minutes',updated_at=clock_timestamp()-interval '2 minutes',absolute_deadline=clock_timestamp()-interval '1 minute'"
        };
        await _database.ExecuteAsync($"UPDATE portal_auth.{(mode == "binding-expired" ? "portal_slots" : "portal_roots")} SET {assignment}" + (mode == "binding-expired" ? " WHERE status=2" : ""));
        var before = await SnapshotAsync(); Refused(await ResolveAsync(browser, login)); Assert.Equal(before, await SnapshotAsync());
        if (mode is "revoked" or "unusable") Assert.Equal(PortalBindingOutcome.Success, (await LogoutAsync(browser, login)).Outcome);
    }

    [Fact]
    public async Task IndependentBootstrapsDoNotMergeReceiptsOrBindings()
    {
        var browsers = await Task.WhenAll(BrowserAsync(), BrowserAsync()); Assert.NotEqual(browsers[0], browsers[1]);
        var receipt = await CaptureAsync(browsers[0]); var before = await SnapshotAsync();
        Refused(await EstablishAsync(browsers[1], receipt), PortalBindingOutcome.Stale); Assert.Equal(before, await SnapshotAsync());
        using var a = await LoginAsync(browsers[0]); using var b = await LoginAsync(browsers[1], subject: "other-account");
        Refused(await Service().ResolveAsync(browsers[1], a.Cookie!, PortalKind.Student, Issuer, Subject));
        Refused(await Service().ResolveAsync(browsers[0], b.Cookie!, PortalKind.Student, Issuer, "other-account"));
        Assert.Equal(2, await CountAsync("portal_roots")); Assert.Equal(6, await CountAsync("portal_slots"));
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task ReplacementChangesEvenSameAccountAndDelayedLogoutCannotRevokeIt(bool sameAccount)
    {
        var browser = await BrowserAsync(); using var old = await LoginAsync(browser); using var teacher = await LoginAsync(browser, PortalKind.Teacher);
        var receipt = await CaptureAsync(browser); using var newer = await LoginAsync(browser, subject: sameAccount ? Subject : "new-account");
        Assert.Equal(3, newer.Slot!.Generation); Assert.NotEqual(old.Cookie, newer.Cookie); Assert.NotEqual(old.Root!.RootId, newer.Root!.RootId);
        var before = await SnapshotAsync(); Refused(await ResolveAsync(browser, old)); Refused(await LogoutAsync(browser, old), PortalBindingOutcome.Stale);
        Refused(await EstablishAsync(browser, receipt), PortalBindingOutcome.Stale); Assert.Equal(before, await SnapshotAsync());
        Assert.Equal(PortalBindingOutcome.Success, (await ResolveAsync(browser, teacher)).Outcome);
        Assert.Equal(PortalBindingOutcome.Success, (await LogoutAsync(browser, newer, sameAccount ? Subject : "new-account")).Outcome);
        Assert.Equal(4, (await SlotAsync(browser)).Generation); var loggedOut = await SnapshotAsync();
        Assert.Equal(PortalBindingOutcome.AlreadyInvalidated, (await LogoutAsync(browser, newer, sameAccount ? Subject : "new-account")).Outcome);
        Assert.Equal(loggedOut, await SnapshotAsync()); Assert.Equal(3, await CountAsync("portal_roots"));
        Assert.Equal(PortalBindingOutcome.Success, (await ResolveAsync(browser, teacher)).Outcome);
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task TwoEstablishmentsFromSameGenerationHaveOneWinnerAndOneNewRoot(bool active)
    {
        var browser = await BrowserAsync(); if (active) using (await LoginAsync(browser)) { }
        var receipt = await CaptureAsync(browser); var gate = new CommitGate();
        var first = EstablishAsync(browser, receipt, Service(gate), subject: "winner");
        await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var second = EstablishAsync(browser, receipt, subject: "loser");
        try { await WaitForLockAsync("advisory"); } finally { gate.Release.TrySetResult(); }
        using var won = await first; Assert.Equal(PortalBindingOutcome.Success, won.Outcome);
        Refused(await second, PortalBindingOutcome.Stale); Assert.Equal(active ? 2 : 1, await CountAsync("portal_roots"));
        var slot = await SlotAsync(browser); Assert.Equal("winner", slot.Subject); Assert.Equal(active ? 3 : 2, slot.Generation);
    }

    [Fact]
    public async Task LogoutWinsDuringProviderWaitAndDuringRootAdmissionWithoutWaitingForRoot()
    {
        var browser = await BrowserAsync(); using var old = await LoginAsync(browser); var receipt = await CaptureAsync(browser);
        var gate = new CommandGate("INSERT INTO portal_auth.portal_roots", after: true);
        var login = EstablishAsync(browser, receipt, Service(gate)); await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try { Assert.Equal(PortalBindingOutcome.Success, (await LogoutAsync(browser, old).WaitAsync(TimeSpan.FromSeconds(5))).Outcome); }
        finally { gate.Release.TrySetResult(); }
        Refused(await login, PortalBindingOutcome.Stale); Assert.Equal(1, await CountAsync("portal_roots")); Assert.Equal(3, (await SlotAsync(browser)).Generation);
    }

    [Fact]
    public async Task DifferentPortalEstablishmentsBothSurviveAndIndependentContextProgresses()
    {
        var browser = await BrowserAsync(); var other = await BrowserAsync();
        var student = await CaptureAsync(browser); var teacher = await CaptureAsync(browser, PortalKind.Teacher);
        var gate = new CommitGate(); var first = EstablishAsync(browser, student, Service(gate)); await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var second = EstablishAsync(browser, teacher);
        try
        {
            await WaitForLockAsync("advisory");
            Assert.Equal(PortalBindingOutcome.Success, (await Service().CaptureAsync(other, PortalKind.Assistant).WaitAsync(TimeSpan.FromSeconds(5))).Outcome);
        }
        finally { gate.Release.TrySetResult(); }
        using var a = await first; using var b = await second; Assert.Equal(PortalBindingOutcome.Success, a.Outcome); Assert.Equal(PortalBindingOutcome.Success, b.Outcome);
        Assert.Equal(2, (await SlotAsync(browser)).Generation); Assert.Equal(2, (await SlotAsync(browser, PortalKind.Teacher)).Generation);
        Assert.Equal(2, await CountAsync("portal_roots")); Assert.Equal(1, (await SlotAsync(other)).Generation);
    }

    [Fact]
    public async Task RotationAndLocalLogoutCommitIndependentlyAndDoNotResurrectBinding()
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser); using var teacher = await LoginAsync(browser, PortalKind.Teacher);
        var root = login.Root!; using var acquired = await Operations().AcquireAsync(root.RootId, Issuer, Subject, root.AuthenticationEpoch, App);
        using var sent = await Operations().PrepareToSendAsync(acquired.Receipt!); Assert.Equal(Refresh, sent.Refresh);
        var gate = new CommitGate(); var rotation = Operations(gate).CompleteRotationAsync(acquired.Receipt!, "ROTATED"u8.ToArray());
        await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try { Assert.Equal(PortalBindingOutcome.Success, (await LogoutAsync(browser, login).WaitAsync(TimeSpan.FromSeconds(5))).Outcome); }
        finally { gate.Release.TrySetResult(); }
        Assert.Equal(PortalOperationOutcome.Success, (await rotation).Outcome); Refused(await ResolveAsync(browser, login));
        Assert.Equal(PortalBindingOutcome.Success, (await ResolveAsync(browser, teacher)).Outcome);
        await using var db = _database.Context(); Assert.Equal(2, (await db.Roots.SingleAsync(r => r.Id == root.RootId)).CredentialVersion);
        Assert.Equal(3, (await SlotAsync(browser)).Generation);
    }

    [Fact]
    public async Task TransactionalRecheckFencesAnEarlierSuccessfulObservation()
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser); using var observation = await ResolveAsync(browser, login);
        Assert.Equal(PortalBindingOutcome.Success, observation.Outcome); Assert.Equal(PortalBindingOutcome.Success, (await LogoutAsync(browser, login)).Outcome);
        await using var db = new PortalSessionDbContext(PortalSessionOptions.Sanitize(Options()));
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        Refused(await PortalBindings.ResolveInTransactionAsync(db, browser, login.Cookie!, PortalKind.Student, Issuer, Subject, observation.Slot, default), PortalBindingOutcome.Stale);
        await transaction.RollbackAsync(); Assert.Equal(3, (await SlotAsync(browser)).Generation);
    }

    [Fact]
    public async Task OnlyDirectEstablishmentChangesContextLifetimeAndFirstCanShortenBootstrap()
    {
        var browser = await BrowserAsync(); var bootstrap = await ContextAsync(browser);
        var shortDeadline = DateTime.UtcNow.AddSeconds(30);
        using var first = await EstablishAsync(browser, await CaptureAsync(browser), deadline: shortDeadline);
        Assert.Equal(PortalBindingOutcome.Success, first.Outcome); Assert.True(first.AbsoluteDeadline < bootstrap.AbsoluteDeadline);
        Assert.Equal(first.AbsoluteDeadline, (await ContextAsync(browser)).AbsoluteDeadline);
        using var longer = await EstablishAsync(browser, await CaptureAsync(browser, PortalKind.Teacher), deadline: DateTime.UtcNow.AddMinutes(2));
        using var shorter = await EstablishAsync(browser, await CaptureAsync(browser, PortalKind.Assistant), deadline: DateTime.UtcNow.AddMinutes(1));
        Assert.Equal(PortalBindingOutcome.Success, longer.Outcome); Assert.Equal(PortalBindingOutcome.Success, shorter.Outcome);
        Assert.Equal(longer.AbsoluteDeadline, (await ContextAsync(browser)).AbsoluteDeadline);
        var before = (await ContextAsync(browser)).AbsoluteDeadline;
        using var read = await ResolveAsync(browser, longer); await LogoutAsync(browser, shorter); await CaptureAsync(browser);
        Assert.Equal(before, (await ContextAsync(browser)).AbsoluteDeadline);
    }

    [Theory]
    [InlineData("grant-past")][InlineData("context-expired")][InlineData("coordination")][InlineData("slot")][InlineData("write")][InlineData("after-write")]
    public async Task ExpiryAfterCaptureOrDuringWaitNeverRevivesContextOrLeavesRoot(string phase)
    {
        var browser = await BrowserAsync(); var receipt = await CaptureAsync(browser);
        if (phase == "context-expired")
        {
            await _database.ExecuteAsync("UPDATE portal_auth.portal_browser_contexts SET created_at=statement_timestamp()-interval '61 seconds', updated_at=statement_timestamp()-interval '61 seconds', absolute_deadline=statement_timestamp()-interval '1 second'");
            var before = await SnapshotAsync(); Refused(await EstablishAsync(browser, receipt), PortalBindingOutcome.Expired); Assert.Equal(before, await SnapshotAsync()); return;
        }
        var deadline = DateTime.UtcNow.AddSeconds(1);
        if (phase == "grant-past") deadline = DateTime.UtcNow.AddSeconds(-1);
        if (phase is "coordination" or "slot")
        {
            await using var blocker = _database.Context(); await using var tx = await blocker.Database.BeginTransactionAsync();
            if (phase == "coordination") await blocker.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({PortalRootAdmission.AdmissionLock})");
            else await blocker.Database.ExecuteSqlRawAsync("SELECT * FROM portal_auth.portal_slots WHERE portal=1 FOR UPDATE");
            var pending = EstablishAsync(browser, receipt, deadline: deadline);
            await WaitForLockAsync(phase == "coordination" ? "advisory" : "transactionid"); await UntilAsync(deadline); await tx.RollbackAsync();
            Refused(await pending, PortalBindingOutcome.Expired);
        }
        else if (phase is "write" or "after-write")
        {
            var gate = new CommandGate("UPDATE portal_auth.portal_slots", after: phase == "after-write");
            var pending = EstablishAsync(browser, receipt, Service(gate), deadline: deadline); await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            try { await UntilAsync(deadline); } finally { gate.Release.TrySetResult(); }
            Refused(await pending, PortalBindingOutcome.Expired);
        }
        else Refused(await EstablishAsync(browser, receipt, deadline: deadline), PortalBindingOutcome.Expired);
        Assert.Equal(0, await CountAsync("portal_roots")); Assert.Equal(1, (await SlotAsync(browser)).Generation); Assert.False((await ContextAsync(browser)).Established);
    }

    [Theory]
    [InlineData("anonymous")][InlineData("expired")][InlineData("active")][InlineData("revoked")]
    public async Task EveryRetainedContextAndItsThreeSlotsConsumeCapacity(string state)
    {
        var browser = await BrowserAsync();
        if (state is "active" or "revoked") { using var login = await LoginAsync(browser); if (state == "revoked") await LogoutAsync(browser, login); }
        if (state == "expired") await _database.ExecuteAsync("UPDATE portal_auth.portal_browser_contexts SET created_at=statement_timestamp()-interval '61 seconds', updated_at=statement_timestamp()-interval '61 seconds',absolute_deadline=statement_timestamp()-interval '1 second'");
        var before = await SnapshotAsync(); Refused(await Service(limits: new() { Contexts = 1, Slots = 3 }).BootstrapAsync(), PortalBindingOutcome.Capacity);
        Assert.Equal(before, await SnapshotAsync()); Assert.Equal(1, await CountAsync("portal_browser_contexts")); Assert.Equal(3, await CountAsync("portal_slots"));
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task LastContextReservationIsAtomicAndRollbackReleasesAllThreeSlots(bool cancel)
    {
        var limits = new PortalBindingLimits { Contexts = 1, Slots = 3 }; var gate = new CommitGate(); using var stop = new CancellationTokenSource();
        var first = Service(gate, limits).BootstrapAsync(stop.Token); await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var second = Service(limits: limits).BootstrapAsync(); await WaitForLockAsync("advisory");
        if (cancel) stop.Cancel(); else gate.Release.TrySetResult();
        using var a = await first; using var b = await second;
        Assert.Equal(cancel ? PortalBindingOutcome.Cancelled : PortalBindingOutcome.Success, a.Outcome);
        Assert.Equal(cancel ? PortalBindingOutcome.Success : PortalBindingOutcome.Capacity, b.Outcome);
        Assert.Equal(1, await CountAsync("portal_browser_contexts")); Assert.Equal(3, await CountAsync("portal_slots"));
    }

    [Theory]
    [InlineData("browser")][InlineData("account")][InlineData("global")]
    public async Task ComposedRootCapacityFailurePreservesPriorBindingAndMarkers(string ceiling)
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser); var root = login.Root!;
        using var marker = await Operations().AcquireAsync(root.RootId, Issuer, Subject, root.AuthenticationEpoch, "TEACHER");
        var receipt = await CaptureAsync(browser);
        var limits = ceiling == "browser" ? new PortalRootLimits { PerBrowser = 1 } : ceiling == "account" ? new PortalRootLimits { PerAccount = 1 } : new PortalRootLimits { Global = 1, PerAccount = 1, PerBrowser = 1 };
        var before = await SnapshotAsync(); Refused(await EstablishAsync(browser, receipt, Service(roots: limits)), PortalBindingOutcome.Capacity); Assert.Equal(before, await SnapshotAsync());
    }

    [Fact]
    public async Task OverflowAndInvalidCeilingsFailWithoutMutation()
    {
        Assert.Equal(10000, new PortalBindingLimits().Contexts); Assert.Equal(30000, new PortalBindingLimits().Slots);
        foreach (var limits in new[] { new PortalBindingLimits { Contexts = 0 }, new PortalBindingLimits { Slots = 0 }, new PortalBindingLimits { Contexts = 2, Slots = 5 }, new PortalBindingLimits { Contexts = int.MaxValue } })
            Assert.Equal("Invalid Portal binding limits.", Assert.Throws<ArgumentException>(() => Service(limits: limits)).Message);
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser);
        await _database.ExecuteAsync("UPDATE portal_auth.portal_slots SET generation=9223372036854775807 WHERE portal=1");
        var receipt = await CaptureAsync(browser); var before = await SnapshotAsync();
        Refused(await EstablishAsync(browser, receipt), PortalBindingOutcome.Refused); Refused(await LogoutAsync(browser, login), PortalBindingOutcome.Refused);
        Assert.Equal(before, await SnapshotAsync());
    }

    [Theory]
    [InlineData("grant")][InlineData("unknown-grant")][InlineData("issuer")][InlineData("subject")][InlineData("utf16")][InlineData("utf8")]
    [InlineData("refresh-empty")][InlineData("refresh-large")][InlineData("time")][InlineData("app")][InlineData("null-receipt")][InlineData("null-cookie")]
    public async Task InvalidDirectMaterialNeverCreatesPartialState(string mode)
    {
        var browser = await BrowserAsync(); var receipt = await CaptureAsync(browser); var before = await SnapshotAsync();
        var grant = mode == "grant" ? IdentityTokenGrant.RefreshToken : mode == "unknown-grant" ? (IdentityTokenGrant)999 : IdentityTokenGrant.Password;
        Refused(await Service().EstablishAsync(mode == "null-cookie" ? null! : browser, mode == "null-receipt" ? null! : receipt,
            mode == "issuer" ? "" : Issuer, mode == "subject" ? "" : mode == "utf16" ? "\ud800" : mode == "utf8" ? new string('界', 683) : Subject,
            mode == "app" ? "" : App, grant, mode == "refresh-empty" ? [] : mode == "refresh-large" ? new byte[61441] : Refresh,
            mode == "time" ? DateTime.SpecifyKind(DateTime.UtcNow.AddMinutes(1), DateTimeKind.Unspecified) : DateTime.UtcNow.AddMinutes(1)), PortalBindingOutcome.Invalid);
        Assert.Equal(before, await SnapshotAsync());
    }

    [Theory]
    [InlineData("root-write")][InlineData("slot-write")][InlineData("before-commit")][InlineData("after-commit")][InlineData("disposal")][InlineData("encryption")]
    public async Task FaultsExposeNoOutputAndLeaveOnlyZeroOrFullyCommittedAggregate(string phase)
    {
        var browser = await BrowserAsync(); using var old = await LoginAsync(browser); var receipt = await CaptureAsync(browser); var before = await SnapshotAsync();
        IInterceptor? fault = phase switch
        { "root-write" => new CommandFault("INSERT INTO portal_auth.portal_roots"), "slot-write" => new CommandFault("UPDATE portal_auth.portal_slots"), "disposal" => new DisposeFault(), "encryption" => null, _ => new CommitFault(phase == "after-commit") };
        if (phase == "encryption") _protector.Dispose();
        Refused(await EstablishAsync(browser, receipt, Service(fault), subject: "new-account"), PortalBindingOutcome.Unavailable);
        var committed = phase is "after-commit" or "disposal";
        Assert.Equal(committed ? 2 : 1, await CountAsync("portal_roots")); Assert.Equal(committed ? 3 : 2, (await SlotAsync(browser)).Generation);
        if (!committed) Assert.Equal(before, await SnapshotAsync()); else { Assert.Equal("new-account", (await SlotAsync(browser)).Subject); Refused(await ResolveAsync(browser, old)); }
    }

    [Theory]
    [InlineData("before")][InlineData("wait")][InlineData("root-insert")][InlineData("slot-write")][InlineData("before-commit")][InlineData("after-commit")]
    public async Task CancellationNeverLeaksCookieOrReplaysOriginalGrant(string phase)
    {
        var browser = await BrowserAsync(); var receipt = await CaptureAsync(browser); using var stop = new CancellationTokenSource();
        if (phase == "before") stop.Cancel();
        if (phase == "wait")
        {
            await using var db = _database.Context(); await using var tx = await db.Database.BeginTransactionAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({PortalRootAdmission.AdmissionLock})");
            var pending = EstablishAsync(browser, receipt, token: stop.Token); await WaitForLockAsync("advisory"); stop.Cancel(); Refused(await pending, PortalBindingOutcome.Cancelled);
        }
        else
        {
            var gate = new CommitGate();
            IInterceptor? interceptor = phase == "before-commit" ? gate : phase == "after-commit" ? new CommitCancellation(stop) : phase is "root-insert" or "slot-write" ? new CommandCancellation(phase == "root-insert" ? "INSERT INTO portal_auth.portal_roots" : "UPDATE portal_auth.portal_slots", stop) : null;
            var pending = EstablishAsync(browser, receipt, Service(interceptor), token: stop.Token);
            if (phase == "before-commit") { await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); stop.Cancel(); }
            Refused(await pending, PortalBindingOutcome.Cancelled);
        }
        Assert.Equal(phase == "after-commit" ? 1 : 0, await CountAsync("portal_roots")); Assert.Equal(phase == "after-commit" ? 2 : 1, (await SlotAsync(browser)).Generation);
        Assert.Equal("BINDING-REFRESH-CANARY", Encoding.UTF8.GetString(Refresh));
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task UnknownBootstrapAndLogoutCommitRemainBoundedAndIdempotent(bool bootstrap)
    {
        if (bootstrap)
        {
            Refused(await Service(new CommitFault(true), new() { Contexts = 1, Slots = 3 }).BootstrapAsync(), PortalBindingOutcome.Unavailable);
            Assert.Equal(1, await CountAsync("portal_browser_contexts")); Assert.Equal(3, await CountAsync("portal_slots"));
            Refused(await Service(limits: new() { Contexts = 1, Slots = 3 }).BootstrapAsync(), PortalBindingOutcome.Capacity);
        }
        else
        {
            var browser = await BrowserAsync(); using var login = await LoginAsync(browser);
            Refused(await Service(new CommitFault(true)).InvalidateAsync(browser, login.Cookie!, PortalKind.Student, Issuer, Subject), PortalBindingOutcome.Unavailable);
            Assert.Equal(PortalBindingOutcome.AlreadyInvalidated, (await LogoutAsync(browser, login)).Outcome); Assert.Equal(3, (await SlotAsync(browser)).Generation);
        }
    }

    [Fact]
    public async Task AdditiveUpgradePreservesPopulatedRootsOperationsAndNeverFabricatesBindings()
    {
        await using (var db = _database.Context()) await db.GetService<IMigrator>().MigrateAsync(Previous);
        var now = DateTime.UtcNow; var rootId = RandomNumberGenerator.GetBytes(32);
        await using (var db = _database.Context())
        {
            db.Roots.Add(new PortalRoot { Id = rootId, BrowserContextDigest = RandomNumberGenerator.GetBytes(32), Issuer = Issuer, Subject = Subject,
                OriginalApplication = App, AuthenticationEpoch = "old-epoch", CredentialVersion = 7, RefreshEnvelope = [1, 3], Status = PortalRootStatus.Active,
                CreatedAt = now, UpdatedAt = now, AbsoluteDeadline = now.AddMinutes(2) });
            db.Operations.Add(new PortalRootOperation { RootId = rootId, OperationId = RandomNumberGenerator.GetBytes(32), Fence = 2, TargetApplication = "TEACHER", CredentialVersion = 7,
                State = PortalOperationState.MayHaveSent, CreatedAt = now, UpdatedAt = now, RecoveryDeadline = now.AddSeconds(30) });
            await db.SaveChangesAsync();
        }
        var rootBefore = await _database.ScalarAsync("SELECT row_to_json(r)::text FROM portal_auth.portal_roots r");
        var markerBefore = await _database.ScalarAsync("SELECT row_to_json(o)::text FROM portal_auth.portal_root_operations o");
        await using (var db = _database.Context()) { await db.Database.MigrateAsync(); await db.Database.MigrateAsync(); Assert.False(db.Database.HasPendingModelChanges()); }
        Assert.Equal(rootBefore, await _database.ScalarAsync("SELECT row_to_json(r)::text FROM portal_auth.portal_roots r"));
        Assert.Equal(markerBefore, await _database.ScalarAsync("SELECT row_to_json(o)::text FROM portal_auth.portal_root_operations o"));
        Assert.Equal(0, await CountAsync("portal_browser_contexts")); Assert.Equal(0, await CountAsync("portal_slots"));
        await using (var db = _database.Context()) await db.GetService<IMigrator>().MigrateAsync(Previous);
        Assert.Equal(rootBefore, await _database.ScalarAsync("SELECT row_to_json(r)::text FROM portal_auth.portal_roots r"));
        Assert.Equal(markerBefore, await _database.ScalarAsync("SELECT row_to_json(o)::text FROM portal_auth.portal_root_operations o"));
        await using (var db = _database.Context()) await db.Database.MigrateAsync();
        await BrowserAsync();
        await using (var db = _database.Context()) Assert.NotNull(await Record.ExceptionAsync(() => db.GetService<IMigrator>().MigrateAsync(Previous)));
        Assert.Equal(3, await CountAsync("portal_slots")); await using var reader = _database.Context(); Assert.Contains(Current, await reader.Database.GetAppliedMigrationsAsync());
    }

    [Theory]
    [InlineData("conflict")][InlineData("cancel")][InlineData("denied")]
    public async Task BindingMigrationFailuresAreTransactionalAndDoNotStampHistory(string mode)
    {
        await using (var db = _database.Context()) await db.GetService<IMigrator>().MigrateAsync(Previous);
        if (mode == "conflict")
        {
            await _database.ExecuteAsync("CREATE TABLE portal_auth.portal_slots(value int); INSERT INTO portal_auth.portal_slots VALUES(123)");
            await using var db = _database.Context(); Assert.NotNull(await Record.ExceptionAsync(() => db.Database.MigrateAsync()));
            Assert.Equal(123, await _database.ScalarAsync("SELECT value FROM portal_auth.portal_slots"));
            Assert.Equal(0L, await _database.ScalarAsync("SELECT count(*) FROM pg_tables WHERE schemaname='portal_auth' AND tablename='portal_browser_contexts'"));
            await _database.ExecuteAsync("DROP TABLE portal_auth.portal_slots");
        }
        if (mode == "cancel")
        {
            await using var blocker = _database.Context(); await using var tx = await blocker.Database.BeginTransactionAsync();
            await blocker.Database.ExecuteSqlRawAsync("LOCK TABLE portal_auth.portal_roots IN ACCESS EXCLUSIVE MODE");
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
                var connection = new NpgsqlConnectionStringBuilder(_database.Connection) { Options = $"-c role={role}" }.ConnectionString;
                await using var db = _database.Context(connection); Assert.NotNull(await Record.ExceptionAsync(() => db.Database.MigrateAsync()));
            }
            finally { await _database.ExecuteAsync($"DROP OWNED BY {role}; DROP ROLE {role}"); }
        }
        await using (var db = _database.Context()) Assert.DoesNotContain(Current, await db.Database.GetAppliedMigrationsAsync());
        Assert.Equal(0L, await _database.ScalarAsync("SELECT count(*) FROM pg_tables WHERE schemaname='portal_auth' AND tablename IN ('portal_browser_contexts','portal_slots')"));
        await using (var db = _database.Context()) await db.Database.MigrateAsync();
        await BrowserAsync();
    }

    [Fact]
    public async Task RawSqlCannotBypassShapeCoherenceOrRestrictiveReferences()
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser);
        foreach (var assignment in new[] { "generation=0", "portal=4", "status=4", "status=1", "root_id=NULL", "binding_digest=NULL", "issuer=NULL", "subject=NULL", "authentication_epoch=NULL", "absolute_deadline=NULL", "binding_digest=decode('ab','hex')", "root_id=decode('ab','hex')", "issuer=decode('','hex')", "subject=decode(repeat('ab',2049),'hex')", "authentication_epoch=decode('','hex')", "absolute_deadline='infinity'", "created_at='-infinity'", "updated_at=created_at-interval '1 second'", "absolute_deadline=created_at" })
            Assert.NotNull(await Record.ExceptionAsync(() => _database.ExecuteAsync($"UPDATE portal_auth.portal_slots SET {assignment} WHERE portal=1")));
        foreach (var assignment in new[] { "digest=decode('ab','hex')", "created_at='-infinity'", "absolute_deadline='infinity'", "updated_at=created_at-interval '1 second'", "absolute_deadline=created_at", "established=false" })
            Assert.NotNull(await Record.ExceptionAsync(() => _database.ExecuteAsync($"UPDATE portal_auth.portal_browser_contexts SET {assignment}")));
        foreach (var sql in new[] { "DELETE FROM portal_auth.portal_roots", "DELETE FROM portal_auth.portal_browser_contexts", "INSERT INTO portal_auth.portal_slots SELECT * FROM portal_auth.portal_slots", "UPDATE portal_auth.portal_slots SET root_id=decode(repeat('ab',32),'hex') WHERE portal=1", "UPDATE portal_auth.portal_slots SET context_digest=decode(repeat('ab',32),'hex')" })
            Assert.NotNull(await Record.ExceptionAsync(() => _database.ExecuteAsync(sql)));
        Assert.Equal(3, await CountAsync("portal_slots")); Assert.Equal(PortalBindingOutcome.Success, (await ResolveAsync(browser, login)).Outcome);
    }

    [Theory]
    [InlineData("missing")][InlineData("future")][InlineData("column")][InlineData("constraint")][InlineData("index")][InlineData("foreign-key")][InlineData("denied")]
    public async Task ExactCatalogOrStoreFailureIsClosedForAllBindingEntries(string mode)
    {
        var browser = await BrowserAsync(); using var login = await LoginAsync(browser); var receipt = await CaptureAsync(browser);
        string connection = _database.Connection; string? role = null;
        switch (mode)
        {
            case "missing": connection = new NpgsqlConnectionStringBuilder(connection) { Database = "portal_missing_" + Guid.NewGuid().ToString("N") }.ConnectionString; break;
            case "future": await _database.ExecuteAsync("INSERT INTO portal_auth.\"__EFMigrationsHistory\" VALUES ('999999_Unknown','10.0.13')"); break;
            case "column": await _database.ExecuteAsync("ALTER TABLE portal_auth.portal_slots ADD COLUMN forbidden text"); break;
            case "constraint": await _database.ExecuteAsync("ALTER TABLE portal_auth.portal_slots DROP CONSTRAINT ck_portal_slots_generation; ALTER TABLE portal_auth.portal_slots ADD CONSTRAINT ck_portal_slots_generation CHECK(generation>=0)"); break;
            case "index": await _database.ExecuteAsync("DROP INDEX portal_auth.ix_portal_slots_root_id"); break;
            case "foreign-key": await _database.ExecuteAsync("ALTER TABLE portal_auth.portal_slots DROP CONSTRAINT fk_portal_slots_root"); break;
            case "denied":
                role = "portal_test_" + Guid.NewGuid().ToString("N"); await _database.ExecuteAsync($"CREATE ROLE {role} NOLOGIN; GRANT USAGE ON SCHEMA portal_auth TO {role}; GRANT SELECT ON ALL TABLES IN SCHEMA portal_auth TO {role}");
                connection = new NpgsqlConnectionStringBuilder(connection) { Options = $"-c role={role}" }.ConnectionString; break;
        }
        try
        {
            var service = new PortalBindings(Options(connection: connection), _protector); var before = await SnapshotAsync();
            Refused(await service.BootstrapAsync(), PortalBindingOutcome.Unavailable);
            Refused(await service.CaptureAsync(browser, PortalKind.Student), PortalBindingOutcome.Unavailable);
            Refused(await EstablishAsync(browser, receipt, service), PortalBindingOutcome.Unavailable);
            Refused(await service.ResolveAsync(browser, login.Cookie!, PortalKind.Student, Issuer, Subject), PortalBindingOutcome.Unavailable);
            Refused(await service.InvalidateAsync(browser, login.Cookie!, PortalKind.Student, Issuer, Subject), PortalBindingOutcome.Unavailable);
            Assert.Equal(before, await SnapshotAsync());
            if (mode == "missing") Assert.Equal(false, await _database.ScalarAsync($"SELECT EXISTS(SELECT 1 FROM pg_database WHERE datname='{new NpgsqlConnectionStringBuilder(connection).Database}')"));
        }
        finally { if (role is not null) await _database.ExecuteAsync($"DROP OWNED BY {role}; DROP ROLE {role}"); }
    }

    [Fact]
    public async Task DiagnosticsAreFixedAndRestartPreservesCurrentIdentityWithFreshProtector()
    {
        var browser = await BrowserAsync(); using var stale = await LoginAsync(browser); using var login = await LoginAsync(browser);
        var messages = new List<string>(); var options = new DbContextOptionsBuilder<PortalSessionDbContext>(Options()).EnableSensitiveDataLogging().EnableDetailedErrors().LogTo(messages.Add).Options;
        var service = new PortalBindings(options, _protector); using var observed = await service.ResolveAsync(browser, login.Cookie!, PortalKind.Student, Issuer, Subject);
        Assert.Equal(PortalBindingOutcome.Success, observed.Outcome);
        var slot = await SlotAsync(browser); var context = await ContextAsync(browser);
        var text = service.ToString() + observed + observed.Root + observed.Slot + slot + context + new PortalBindingLimits();
        var faultOptions = new DbContextOptionsBuilder<PortalSessionDbContext>(options).AddInterceptors(new CommandFault("UPDATE portal_auth.portal_slots")).Options;
        text += await EstablishAsync(browser, await CaptureAsync(browser), new PortalBindings(faultOptions, _protector)); text += string.Join('\n', messages);
        foreach (var canary in new[] { Issuer, Subject, Encoding.UTF8.GetString(Refresh), Convert.ToHexString(browser), Convert.ToBase64String(browser),
            Convert.ToHexString(login.Cookie!), Convert.ToHexString(slot.BindingDigest!), Convert.ToHexString(slot.ContextDigest), Convert.ToHexString(slot.RootId!), slot.AuthenticationEpoch!, _database.Connection, "SYNTHETIC" })
            Assert.DoesNotContain(canary, text, StringComparison.Ordinal);
        Assert.Empty(messages);
        var container = Environment.GetEnvironmentVariable("PORTAL_AUTH_TEST_CONTAINER"); Assert.False(string.IsNullOrEmpty(container));
        using var metadata = System.Text.Json.JsonDocument.Parse(await PortalSessionPersistenceTests.DockerAsync("inspect", container!)); var info = metadata.RootElement[0];
        Assert.Equal("true", info.GetProperty("Config").GetProperty("Labels").GetProperty("ruoyu.portal-auth-tests").GetString());
        var mapping = info.GetProperty("NetworkSettings").GetProperty("Ports").GetProperty("5432/tcp")[0];
        Assert.Equal("127.0.0.1", mapping.GetProperty("HostIp").GetString()); Assert.Equal(new NpgsqlConnectionStringBuilder(_database.Connection).Port.ToString(), mapping.GetProperty("HostPort").GetString());
        var previousStart = await _database.ScalarAsync("SELECT pg_postmaster_start_time()");
        await PortalSessionPersistenceTests.DockerAsync("exec", "-u", "postgres", container!, "pg_ctl", "-D", "/var/lib/postgresql/data", "-m", "fast", "-w", "restart");
        Assert.NotEqual(previousStart, await _database.ScalarAsync("SELECT pg_postmaster_start_time()"));
        Assert.True(PortalPayloadProtector.TryCreate(_directory, out var fresh));
        using (fresh)
        {
            var reader = new PortalBindings(Options(), fresh!); using var result = await reader.ResolveAsync(browser, login.Cookie!, PortalKind.Student, Issuer, Subject);
            Assert.Equal(PortalBindingOutcome.Success, result.Outcome); Assert.Equal(login.Root!.RootId, result.Root!.RootId);
            Refused(await reader.ResolveAsync(browser, stale.Cookie!, PortalKind.Student, Issuer, Subject));
            var operations = new PortalRootOperations(Options(), fresh!); using var acquired = await operations.AcquireAsync(result.Root.RootId, Issuer, Subject, result.Root.AuthenticationEpoch, App);
            using var sent = await operations.PrepareToSendAsync(acquired.Receipt!); Assert.Equal(Refresh, sent.Refresh);
        }
        Assert.Equal(2, await CountAsync("portal_roots")); Assert.Equal(3, (await SlotAsync(browser)).Generation);
    }

    [Fact]
    public async Task LogoutExpiryBeforeCommitRollsBackGeneration()
    {
        var browser = await BrowserAsync(); var deadline = DateTime.UtcNow.AddSeconds(2);
        using var login = await EstablishAsync(browser, await CaptureAsync(browser), deadline: deadline);
        Assert.Equal(PortalBindingOutcome.Success, login.Outcome);
        var before = await SnapshotAsync(); var gate = new CommandGate("UPDATE portal_auth.portal_slots", after: true);
        var pending = Service(gate).InvalidateAsync(browser, login.Cookie!, PortalKind.Student, Issuer, Subject);
        await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try { await UntilAsync(deadline); } finally { gate.Release.TrySetResult(); }
        Refused(await pending, PortalBindingOutcome.Expired); Assert.Equal(before, await SnapshotAsync());
    }

    [Fact]
    public async Task MaximumStrictIdentityRoundTripsAndInvalidPersistedUtf8Refuses()
    {
        var browser = await BrowserAsync(); var receipt = await CaptureAsync(browser);
        var exact = new string('界', 682) + "é"; Assert.Equal(2048, Encoding.UTF8.GetByteCount(exact));
        using var login = await Service().EstablishAsync(browser, receipt, exact, exact, exact, IdentityTokenGrant.Sms, Refresh, DateTime.UtcNow.AddMinutes(1));
        Assert.Equal(PortalBindingOutcome.Success, login.Outcome);
        using var resolved = await Service().ResolveAsync(browser, login.Cookie!, PortalKind.Student, exact, exact);
        Assert.Equal(PortalBindingOutcome.Success, resolved.Outcome); Assert.Equal(exact, resolved.Root!.Subject);
        await _database.ExecuteAsync("UPDATE portal_auth.portal_slots SET subject=decode('ff','hex') WHERE portal=1");
        Refused(await Service().ResolveAsync(browser, login.Cookie!, PortalKind.Student, exact, exact), PortalBindingOutcome.Unavailable);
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
}
