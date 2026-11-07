using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Ruoyu.Study.Mistake.Database;
using Ruoyu.Study.Mistake.Domain.Models;
using Ruoyu.Study.Mistake.Host.Services.Layout;
using StudentRecord = Ruoyu.Study.Student.Domain.Models.ImageUploadRecordModel;

namespace Ruoyu.Study.Mistake.Service.Tests;

/// <summary>Isolated PostgreSQL coverage of layout job persistence and durable execution
/// (IKQA2O), following the SourceIntakeFixture conventions: every test creates a random
/// database, runs the full exact-catalog startup upgrade, and drops it on dispose.
/// Covers request replay/conflict, restart recovery, concurrent claim, lease loss, late
/// results, lost responses and independent per-image progress.</summary>
public sealed class LayoutJobPostgresTests
{
    private static LayoutJobService LayoutService(SourceIntakeFixture f, bool enabled = true) =>
        new(f.DatabaseOptions, new LayoutCapabilityOptions(enabled), new StructaDocLayoutOptions());

    private static byte[] Png(int width, int height)
    {
        var bytes = new byte[32];
        ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        signature.CopyTo(bytes);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(8), 13);
        "IHDR"u8.CopyTo(bytes.AsSpan(12));
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(16), width);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(20), height);
        return bytes;
    }

    private static LayoutDetectionResult Result(string requestId, int width, int height, int? orientation = null,
        params (int Id, string Label, double X0, double Y0, double X1, double Y1)[] regions) => new()
    {
        RequestId = requestId, Width = width, Height = height, Orientation = orientation,
        Engine = "structadoc", Model = "layout-smoke", Version = "0.1.13",
        Regions = regions.Select(region => new LayoutRegion(region.Id, region.Label,
            new NormalizedLayoutBox(region.X0, region.Y0, region.X1, region.Y1))).ToList()
    };

    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    /// <summary>A scripted layout client: counts every exchange, identifies the image by
    /// the SHA-256 of the transmitted bytes and serves per-image handlers.</summary>
    private sealed class FakeLayoutClient : ILayoutDetectionClient
    {
        public int Calls;
        public readonly List<string> Seen = [];
        public Func<string, int, Task<LayoutDetectionResult>>? OnDetect;

        public async Task<Domain.Models.LayoutDetectionResult> DetectLayoutAsync(
            LayoutDetectionImage image, CancellationToken cancellationToken = default)
        {
            var call = Interlocked.Increment(ref Calls);
            var identity = Sha(image.Bytes);
            lock (Seen) Seen.Add(identity);
            if (OnDetect != null) return await OnDetect(identity, call);
            return await Task.FromResult(Result($"request-{call}", 100, 80));
        }
    }

    private static async Task<(SourceIntakeFixture F, StudentRecord Record)> ManagedAsync(
        string[] paths, IReadOnlyDictionary<string, byte[]> bytes, string[]? types = null, int[]? rotations = null)
    {
        var fixture = await SourceIntakeFixture.CreateAsync();
        var record = await fixture.Source.SeedAsync(paths, types: types, rotations: rotations, bytes: bytes);
        await using var context = fixture.Source.Context();
        var entity = await context.ImageUploadRecords.SingleAsync(r => r.Id == record.Id);
        entity.StudentId = fixture.Student.ToString();
        await context.SaveChangesAsync();
        record.StudentId = entity.StudentId;
        record.ContentRevision = entity.ContentRevision;
        await fixture.Source.SqlAsync(
            "INSERT INTO student_profile(id,name,grade,created_at,updated_at) VALUES (@id,'Fixture',7,now(),now()) ON CONFLICT DO NOTHING",
            new NpgsqlParameter("id", fixture.Student));
        await fixture.Source.SqlAsync(
            "INSERT INTO student_user_mapping(student_id,user_id,is_default) VALUES (@id,@actor,true) ON CONFLICT DO NOTHING",
            new NpgsqlParameter("id", fixture.Student), new NpgsqlParameter("actor", fixture.Actor.ToString()));
        await fixture.ManualAsync(record);
        return (fixture, record);
    }

    private static LayoutJobHostedService Worker(SourceIntakeFixture fixture, FakeLayoutClient client,
        LayoutJobService service)
    {
        var collection = new ServiceCollection();
        collection.AddScoped<ILayoutJobService>(_ => service);
        return new LayoutJobHostedService(collection.BuildServiceProvider(),
            NullLogger<LayoutJobHostedService>.Instance, client, fixture.Oss.Object);
    }

    private static async Task RunUntilAsync(LayoutJobHostedService worker, Func<Task<bool>> done, TimeSpan timeout)
    {
        using var cancellation = new CancellationTokenSource(timeout);
        await worker.StartAsync(cancellation.Token);
        try
        {
            while (!await done())
            {
                await Task.Delay(100);
                if (cancellation.IsCancellationRequested) break;
            }
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task MigrationThirteenRegistersInTheExactCatalogAsync()
    {
        await using var fixture = await SourceIntakeFixture.CreateAsync();
        Assert.Equal(14, await fixture.ScalarAsync<long>("SELECT count(*) FROM \"__EFMigrationsHistory\""));
        Assert.Equal(5, await fixture.ScalarAsync<long>(
            "SELECT count(*) FROM pg_tables WHERE schemaname='public' AND tablename LIKE 'layout%'"));
        // Re-running the upgrade on the exact target stays zero-write and passes the
        // exact catalog verification again (triggers, routines, columns included).
        await using var context = fixture.Context();
        var upgrade = await DatabaseInitializer.UpgradeToTargetAsync(context);
        Assert.False(upgrade.Upgraded);
    }

    [Fact]
    public async Task EnqueueReplaysTheSameJobAndConflictsOnDifferentInputAsync()
    {
        var (fixture, record) = await ManagedAsync(
            ["uploads/layout/a.png", "uploads/layout/b.png", "uploads/layout/c.png"],
            new Dictionary<string, byte[]> { ["uploads/layout/a.png"] = Png(100, 80), ["uploads/layout/b.png"] = Png(200, 160), ["uploads/layout/c.png"] = Png(30, 30) },
            ["mistake", "mistake", "homework"], [90, 0, 0]);
        await using (fixture)
        {
            var service = LayoutService(fixture);
            var key = Guid.NewGuid();
            var job = await service.EnqueueAsync(record.Id, record.ContentRevision, key, "actor-1");
            Assert.Equal("Queued", job.Status);
            Assert.Equal(1, job.ResultRevision);
            Assert.Equal("Mistake:Layout:ApiKey", job.CredentialReference);
            // The captured configuration carries the credential reference, never a
            // credential property or value (secret-freedom is unit-tested separately).
            using var configDocument = JsonDocument.Parse(job.Config);
            Assert.DoesNotContain(configDocument.RootElement.EnumerateObject(), property =>
                property.Name.Contains("ApiKey", StringComparison.OrdinalIgnoreCase) ||
                property.Name.Contains("Secret", StringComparison.OrdinalIgnoreCase));
            Assert.Equal("Mistake:Layout:ApiKey",
                configDocument.RootElement.GetProperty("credentialReference").GetString());
            Assert.Equal(2, job.Images.Count);
            Assert.All(job.Images, image => Assert.Equal("Pending", image.Status));
            Assert.Equal(0, job.Images[0].Attempts);
            Assert.Equal(Sha(Png(100, 80)), job.Images[0].ExpectedSha256);
            Assert.Equal(Png(100, 80).LongLength, job.Images[0].ExpectedLength);

            var replay = await service.EnqueueAsync(record.Id, record.ContentRevision, key, "actor-1");
            Assert.Equal(job.JobId, replay.JobId);
            Assert.Equal(job.Config, replay.Config);

            var conflict = await Assert.ThrowsAsync<LayoutJobException>(
                () => service.EnqueueAsync(record.Id, Guid.NewGuid(), key, "actor-1"));
            Assert.Equal("request_payload_conflict", conflict.ErrorKind);

            var rerun = await service.EnqueueAsync(record.Id, record.ContentRevision, Guid.NewGuid(), "actor-1");
            Assert.Equal(2, rerun.ResultRevision);
            Assert.NotEqual(job.JobId, rerun.JobId);

            // The capability off refuses new work but still replays the captured job.
            var disabled = LayoutService(fixture, enabled: false);
            Assert.Equal(job.JobId, (await disabled.EnqueueAsync(record.Id, record.ContentRevision, key, "actor-1")).JobId);
            var off = await Assert.ThrowsAsync<LayoutJobException>(
                () => disabled.EnqueueAsync(record.Id, record.ContentRevision, Guid.NewGuid(), "actor-1"));
            Assert.Equal("layout_disabled", off.ErrorKind);

            var unmanaged = await Assert.ThrowsAsync<LayoutJobException>(
                () => service.EnqueueAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "actor-1"));
            Assert.Equal("source_not_managed", unmanaged.ErrorKind);
            await Assert.ThrowsAsync<LayoutJobException>(
                () => service.EnqueueAsync(record.Id, record.ContentRevision, Guid.Empty, "actor-1"));
            await Assert.ThrowsAsync<LayoutJobException>(
                () => service.EnqueueAsync(record.Id, record.ContentRevision, Guid.NewGuid(), " "));
        }
    }

    [Fact]
    public async Task WorkerCompletesImagesIndependentlyAndRecordsBoundResultsAsync()
    {
        var (fixture, record) = await ManagedAsync(
            ["uploads/layout/a.png", "uploads/layout/b.png", "uploads/layout/c.png"],
            new Dictionary<string, byte[]> { ["uploads/layout/a.png"] = Png(100, 80), ["uploads/layout/b.png"] = Png(200, 160), ["uploads/layout/c.png"] = Png(30, 30) },
            ["mistake", "mistake", "homework"], [90, 0, 0]);
        await using (fixture)
        {
            var service = LayoutService(fixture);
            var job = await service.EnqueueAsync(record.Id, record.ContentRevision, Guid.NewGuid(), "actor-1");
            var client = new FakeLayoutClient
            {
                OnDetect = (identity, call) => Task.FromResult(identity == Sha(Png(100, 80))
                    ? Result($"request-a-{call}", 100, 80, 6, (0, "text", 0.1, 0.2, 0.5, 0.6), (1, "table", 0.05, 0.02, 0.95, 0.98))
                    : Result($"request-b-{call}", 200, 160, null, (0, "text", 0.0, 0.0, 1.0, 1.0)))
            };
            await RunUntilAsync(Worker(fixture, client, service),
                async () => (await service.GetJobAsync(job.JobId))!.Status == "Succeeded", TimeSpan.FromSeconds(30));

            Assert.Equal(2, client.Calls);
            var view = (await service.GetJobAsync(job.JobId))!;
            Assert.Equal("Succeeded", view.Status);
            Assert.Equal(2, view.Results.Count);
            var a = view.Results.Single(result => result.ImagePath == "uploads/layout/a.png");
            Assert.Equal("request-a-1", a.UpstreamRequestId);
            Assert.Equal("mistake-layout-v1", a.ContractId);
            Assert.Equal("top-left-origin-normalized", a.CoordinateFrame);
            Assert.Equal(100, a.Width);
            Assert.Equal(80, a.Height);
            Assert.Equal(6, a.Orientation);
            Assert.Equal("structadoc", a.Engine);
            Assert.Equal("layout-smoke", a.Model);
            Assert.Equal("0.1.13", a.Version);
            Assert.Equal(90, a.SourceRotation);
            Assert.Equal(1, a.ResultRevision);
            Assert.True(a.Attempt >= 1);
            Assert.Equal(view.Config, a.Config);
            Assert.Equal(Png(100, 80).LongLength, a.BytesLength);
            Assert.Equal(Sha(Png(100, 80)), a.BytesSha256);
            Assert.Equal(2, a.Regions.Count);
            Assert.Equal(0, a.Regions[0].RegionId);
            Assert.Equal("text", a.Regions[0].Label);
            Assert.Equal(0.1, a.Regions[0].X0);
            Assert.Equal(0.98, a.Regions[1].Y1);
            var b = view.Results.Single(result => result.ImagePath == "uploads/layout/b.png");
            Assert.Null(b.Orientation);
            Assert.Equal(0, b.SourceRotation);
            Assert.DoesNotContain(view.Results, result => result.ImagePath == "uploads/layout/c.png");
            Assert.All(view.Images, image => Assert.Equal("Succeeded", image.Status));
        }
    }

    [Fact]
    public async Task ByteFailuresFailOnlyTheirImageWithZeroUpstreamCallsAsync()
    {
        var (fixture, record) = await ManagedAsync(
            ["uploads/layout/a.png", "uploads/layout/b.png", "uploads/layout/c.png"],
            new Dictionary<string, byte[]>
            {
                ["uploads/layout/a.png"] = Png(100, 80),
                ["uploads/layout/b.png"] = Png(200, 160),
                ["uploads/layout/c.png"] = System.Text.Encoding.UTF8.GetBytes("not an image at all")
            },
            ["mistake", "mistake", "mistake"], [0, 0, 0]);
        await using (fixture)
        {
            // A retained identity that no longer matches the stored bytes (image a: the
            // object was replaced after intake, so the retained manifest disagrees), a
            // missing object (image b, simulated by a failing dependency read) and an
            // unsupported format (image c) must all fail without any upstream exchange.
            await fixture.Source.Files.WriteAsync("uploads/layout/a.png", Png(101, 80));
            fixture.BeforeRead = path =>
            {
                if (path == "uploads/layout/b.png") throw new IOException("object missing");
                return Task.CompletedTask;
            };
            var service = LayoutService(fixture);
            var job = await service.EnqueueAsync(record.Id, record.ContentRevision, Guid.NewGuid(), "actor-1");
            var client = new FakeLayoutClient();
            await RunUntilAsync(Worker(fixture, client, service),
                async () =>
                {
                    var current = (await service.GetJobAsync(job.JobId))!;
                    // Observing the last image precedes ReleaseAsync; stop only after the generation requeues.
                    return current.Status == "Queued" && current.Images
                        .All(image => image.Attempts >= 1 || image.Status == "Failed");
                }, TimeSpan.FromSeconds(30));

            var view = (await service.GetJobAsync(job.JobId))!;
            var a = view.Images.Single(image => image.ImagePath == "uploads/layout/a.png");
            var b = view.Images.Single(image => image.ImagePath == "uploads/layout/b.png");
            var c = view.Images.Single(image => image.ImagePath == "uploads/layout/c.png");
            Assert.Equal("source_bytes_conflict", a.LastError);
            Assert.Equal(LayoutJobCanonical.MaxAttemptsPerImage, a.Attempts);
            Assert.Equal("source_unavailable", b.LastError);
            Assert.Equal(1, b.Attempts);
            Assert.NotNull(b.RetryNotBefore);
            Assert.Equal("layout_image_unsupported", c.LastError);
            Assert.Equal(LayoutJobCanonical.MaxAttemptsPerImage, c.Attempts);
            Assert.Equal(0, client.Calls);
            Assert.Empty(view.Results);
            Assert.Equal("Queued", view.Status); // b may still retry, so no verdict yet

            // The source identity is untouched by any per-image failure.
            await using var context = fixture.Context();
            var source = await context.SourceIntakes.AsNoTracking()
                .SingleAsync(s => s.SourceUploadId == record.Id && s.ContentRevision == record.ContentRevision);
            Assert.True(source.Materialized);
            Assert.Equal(1, source.Fence);
        }
    }

    [Fact]
    public async Task TransientFailuresBackOffWithRetryAfterHintsThenRecoverAsync()
    {
        var (fixture, record) = await ManagedAsync(["uploads/layout/a.png"],
            new Dictionary<string, byte[]> { ["uploads/layout/a.png"] = Png(100, 80) });
        await using (fixture)
        {
            var service = LayoutService(fixture);
            var job = await service.EnqueueAsync(record.Id, record.ContentRevision, Guid.NewGuid(), "actor-1");
            var client = new FakeLayoutClient();
            var overloaded = true;
            client.OnDetect = (_, call) => overloaded
                ? throw new LayoutDetectionException(LayoutDetectionFailure.Overloaded, "layout-overloaded", TimeSpan.FromSeconds(30))
                : Task.FromResult(Result($"request-recovered-{call}", 100, 80));

            var worker = Worker(fixture, client, service);
            await RunUntilAsync(worker, async () =>
            {
                var view = (await service.GetJobAsync(job.JobId))!;
                return view.Images[0].Attempts >= 1 && view.Images[0].RetryNotBefore != null;
            }, TimeSpan.FromSeconds(30));
            Assert.Equal(1, client.Calls);
            var pending = (await service.GetJobAsync(job.JobId))!;
            var image = pending.Images[0];
            Assert.True(image.RetryNotBefore!.Value > DateTimeOffset.UtcNow.AddSeconds(25));

            // A second worker generation honors the backoff: no additional exchange.
            await RunUntilAsync(Worker(fixture, client, service),
                () => Task.FromResult(client.Calls != 1), TimeSpan.FromSeconds(5));
            Assert.Equal(1, client.Calls);

            // Once the hint has elapsed the same job recovers with a new generation. The
            // abandoned lease of the previous worker generation is expired explicitly so
            // the claim does not depend on the 90-second lease runtime.
            overloaded = false;
            await fixture.SqlAsync("UPDATE layout_job_image SET retry_not_before=clock_timestamp()-interval '1 second'");
            await fixture.SqlAsync("UPDATE layout_job SET lease_until=clock_timestamp()-interval '1 second' WHERE lease_until IS NOT NULL");
            await RunUntilAsync(Worker(fixture, client, service),
                async () => (await service.GetJobAsync(job.JobId))!.Status == "Succeeded", TimeSpan.FromSeconds(30));
            Assert.Equal(2, client.Calls);
            var done = (await service.GetJobAsync(job.JobId))!;
            Assert.Equal("Succeeded", done.Status);
            Assert.Equal("request-recovered-2", done.Results[0].UpstreamRequestId);
            Assert.True(done.Results[0].Attempt >= 2);
            Assert.Equal(2, done.Images[0].Attempts);
        }
    }

    [Fact]
    public async Task StaleAttemptsCannotPublishFailCompleteOrOverwriteNewerResultsAsync()
    {
        var (fixture, record) = await ManagedAsync(
            ["uploads/layout/a.png", "uploads/layout/b.png"],
            new Dictionary<string, byte[]> { ["uploads/layout/a.png"] = Png(100, 80), ["uploads/layout/b.png"] = Png(200, 160) });
        await using (fixture)
        {
            var service = LayoutService(fixture);
            var job = await service.EnqueueAsync(record.Id, record.ContentRevision, Guid.NewGuid(), "actor-1");
            var stale = (await service.ClaimAsync())!;
            await fixture.SqlAsync("UPDATE layout_job SET lease_until=clock_timestamp()-interval '1 second'");
            var current = (await service.ClaimAsync())!;
            Assert.NotEqual(stale.Owner, current.Owner);
            Assert.Equal(stale.Fence + 1, current.Fence);

            // Late result from the stale attempt is discarded; nothing is recorded.
            Assert.False(await service.PublishResultAsync(stale, "uploads/layout/a.png", Result("late-from-stale", 100, 80)));
            Assert.True(await service.PublishResultAsync(current, "uploads/layout/a.png",
                Result("from-current-a", 100, 80, null, (0, "text", 0.1, 0.1, 0.9, 0.9))));
            // The stale attempt cannot supersede the current attempt's pending image.
            Assert.False(await service.RecordImageFailureAsync(stale, "uploads/layout/b.png", "Overloaded", true, null));
            Assert.Equal(0, (await service.GetJobAsync(job.JobId))!.Images.Single(i => i.ImagePath == "uploads/layout/b.png").Attempts);
            Assert.False(await service.RenewLeaseAsync(stale.JobId, stale.Owner, stale.Fence));
            Assert.False(await service.CompleteJobAsync(stale));
            Assert.False(await service.ReleaseAsync(stale));

            Assert.True(await service.PublishResultAsync(current, "uploads/layout/b.png", Result("from-current-b", 200, 160)));
            Assert.True(await service.CompleteJobAsync(current));
            var view = (await service.GetJobAsync(job.JobId))!;
            Assert.Equal("Succeeded", view.Status);
            Assert.Equal(2, view.Results.Count);
            Assert.All(view.Results, result => Assert.StartsWith("from-current", result.UpstreamRequestId));

            // Accepted results, their regions and replay records are immutable facts.
            await Assert.ThrowsAsync<PostgresException>(() =>
                fixture.SqlAsync("UPDATE layout_result SET upstream_request_id='tampered'"));
            await Assert.ThrowsAsync<PostgresException>(() =>
                fixture.SqlAsync("DELETE FROM layout_result"));
            await Assert.ThrowsAsync<PostgresException>(() =>
                fixture.SqlAsync("UPDATE layout_result_region SET label='tampered'"));
            await Assert.ThrowsAsync<PostgresException>(() =>
                fixture.SqlAsync("UPDATE layout_request SET canonical='tampered'"));
            await Assert.ThrowsAsync<PostgresException>(() =>
                fixture.SqlAsync("TRUNCATE layout_result"));
        }
    }

    [Fact]
    public async Task ConcurrentClaimsAreSerializedAndFirstAcceptedResultWinsAsync()
    {
        var (fixture, record) = await ManagedAsync(
            ["uploads/layout/a.png", "uploads/layout/b.png"],
            new Dictionary<string, byte[]> { ["uploads/layout/a.png"] = Png(100, 80), ["uploads/layout/b.png"] = Png(200, 160) });
        await using (fixture)
        {
            var first = LayoutService(fixture);
            var second = LayoutService(fixture);
            var job = await first.EnqueueAsync(record.Id, record.ContentRevision, Guid.NewGuid(), "actor-1");
            var claims = await Task.WhenAll(first.ClaimAsync(), second.ClaimAsync());
            Assert.Single(claims.Where(claim => claim != null));

            var claim = claims.Single(claim => claim != null)!;
            Assert.True(await first.PublishResultAsync(claim, "uploads/layout/a.png", Result("accepted", 100, 80)));
            // A repeated answer for the same image cannot create a second accepted result.
            Assert.False(await first.PublishResultAsync(claim, "uploads/layout/a.png", Result("duplicate", 100, 80)));
            Assert.True(await first.PublishResultAsync(claim, "uploads/layout/b.png", Result("accepted-b", 200, 160)));
            Assert.True(await first.CompleteJobAsync(claim));

            var view = (await first.GetJobAsync(job.JobId))!;
            Assert.Equal("accepted", view.Results.Single(r => r.ImagePath == "uploads/layout/a.png").UpstreamRequestId);
            Assert.Single(view.Results.Where(r => r.ImagePath == "uploads/layout/a.png"));
            // The request replay survives: a later claim is refused for terminal jobs.
            Assert.Null(await second.ClaimAsync());
        }
    }

    [Fact]
    public async Task RestartRecoveryResumesWithoutReinferringAndRetainsPriorRevisionsAsync()
    {
        var (fixture, record) = await ManagedAsync(
            ["uploads/layout/a.png", "uploads/layout/b.png"],
            new Dictionary<string, byte[]> { ["uploads/layout/a.png"] = Png(100, 80), ["uploads/layout/b.png"] = Png(200, 160) });
        await using (fixture)
        {
            var service = LayoutService(fixture);
            var first = await service.EnqueueAsync(record.Id, record.ContentRevision, Guid.NewGuid(), "actor-1");

            // Generation one completes one image, then the process "crashes" (lease
            // abandoned without a verdict); the lease expiry recovers the job.
            var generationOne = (await service.ClaimAsync())!;
            Assert.True(await service.PublishResultAsync(generationOne, "uploads/layout/a.png", Result("gen1-a", 100, 80)));
            await fixture.SqlAsync("UPDATE layout_job SET lease_until=clock_timestamp()-interval '1 second'");

            var generationTwo = (await service.ClaimAsync())!;
            Assert.Equal(generationOne.Fence + 1, generationTwo.Fence);
            var resumed = generationTwo.Job;
            Assert.Equal("Succeeded", resumed.Images.Single(i => i.ImagePath == "uploads/layout/a.png").Status);
            Assert.Equal("Pending", resumed.Images.Single(i => i.ImagePath == "uploads/layout/b.png").Status);
            Assert.True(await service.PublishResultAsync(generationTwo, "uploads/layout/b.png", Result("gen2-b", 200, 160)));
            Assert.True(await service.CompleteJobAsync(generationTwo));
            var firstView = (await service.GetJobAsync(first.JobId))!;
            Assert.Equal("Succeeded", firstView.Status);

            // A deliberate rerun under a new key is a separate result revision; the
            // prior revision's results stay attached and are never replaced.
            var second = await service.EnqueueAsync(record.Id, record.ContentRevision, Guid.NewGuid(), "actor-1");
            Assert.Equal(2, second.ResultRevision);
            var generationThree = (await service.ClaimAsync())!;
            Assert.True(await service.PublishResultAsync(generationThree, "uploads/layout/a.png", Result("gen3-a", 100, 80)));
            Assert.True(await service.PublishResultAsync(generationThree, "uploads/layout/b.png", Result("gen3-b", 200, 160)));
            Assert.True(await service.CompleteJobAsync(generationThree));

            var jobs = await service.GetJobsAsync(record.Id, record.ContentRevision);
            Assert.Equal(2, jobs.Count);
            Assert.Equal([1, 2], jobs.Select(view => view.ResultRevision).ToArray());
            Assert.Equal("gen1-a", jobs[0].Results.Single(r => r.ImagePath == "uploads/layout/a.png").UpstreamRequestId);
            Assert.Equal("gen3-a", jobs[1].Results.Single(r => r.ImagePath == "uploads/layout/a.png").UpstreamRequestId);
            Assert.Equal(4, await CountResultsAsync(fixture));
        }
    }

    private static async Task<long> CountResultsAsync(SourceIntakeFixture fixture) =>
        await fixture.ScalarAsync<long>("SELECT count(*) FROM layout_result");
}
