using System.Buffers.Binary;
using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Ruoyu.Study.Mistake.Domain.Models;
using Ruoyu.Study.Mistake.Host.Services.Layout;
using StudentRecord = Ruoyu.Study.Student.Domain.Models.ImageUploadRecordModel;

namespace Ruoyu.Study.Mistake.Service.Tests;

/// <summary>Provider wire coverage of the administrative layout operations (IKQA2P):
/// the authenticated POST start and GET status routes over the real host, database and
/// pinned machine contract. Every JSON response is wire-validated by the fixture. The
/// worker is deliberately not hosted, so started jobs stay queued and scenarios stay
/// deterministic; accepted results are produced through the fenced service primitives.</summary>
public sealed class LayoutJobHttpPostgresTests
{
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

    private static async Task<(SourceIntakeFixture F, StudentRecord Record)> ManagedAsync(
        string[] paths, IReadOnlyDictionary<string, byte[]> bytes, string[]? types = null)
    {
        var fixture = await SourceIntakeFixture.CreateAsync();
        var record = await fixture.Source.SeedAsync(paths, types: types, bytes: bytes);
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

    [Fact]
    public async Task StartReplaysConflictsAndSeparatesResultRevisionsAsync()
    {
        var (fixture, record) = await ManagedAsync(
            ["uploads/layout/a.png", "uploads/layout/b.png", "uploads/layout/c.png"],
            new Dictionary<string, byte[]> { ["uploads/layout/a.png"] = Png(100, 80), ["uploads/layout/b.png"] = Png(200, 160), ["uploads/layout/c.png"] = Png(30, 30) },
            ["mistake", "mistake", "homework"]);
        await using (fixture)
        {
            fixture.LayoutEnabled = true;
            await fixture.StartAsync();
            var token = fixture.Token();
            var requestKey = Guid.NewGuid();
            string LayoutPath() => $"/api/mistakes/intakes/{record.Id}/{record.ContentRevision}/layout";

            // A new key starts the pending job promptly: only mistake-typed images are
            // eligible, the captured non-secret configuration travels with the job.
            Guid jobId;
            using (var started = await fixture.SendAsync(HttpMethod.Post, LayoutPath(), new { requestKey }, token))
            {
                Assert.Equal(HttpStatusCode.OK, started.StatusCode);
                var text = await started.Content.ReadAsStringAsync();
                Assert.DoesNotContain("secret-layout-key-value", text, StringComparison.Ordinal);
                using var json = JsonDocument.Parse(text);
                var job = json.RootElement;
                Assert.Equal("Queued", job.GetProperty("status").GetString());
                Assert.Equal(1, job.GetProperty("resultRevision").GetInt32());
                Assert.Equal(2, job.GetProperty("images").GetArrayLength());
                Assert.All(job.GetProperty("images").EnumerateArray(),
                    image => Assert.Equal("Pending", image.GetProperty("status").GetString()));
                using var config = JsonDocument.Parse(job.GetProperty("config").GetString()!);
                Assert.Equal("Mistake:Layout:ApiKey", config.RootElement.GetProperty("credentialReference").GetString());
                Assert.Equal(record.Id.ToString(), job.GetProperty("sourceUploadId").GetString());
                Assert.Equal(record.ContentRevision.ToString(), job.GetProperty("contentRevision").GetString());
                Assert.NotEqual(default, job.GetProperty("snapshotId").GetGuid());
                jobId = job.GetProperty("jobId").GetGuid();
            }

            // The same key replays the same job with the same captured configuration.
            using (var replay = await fixture.SendAsync(HttpMethod.Post, LayoutPath(), new { requestKey }, token))
            {
                Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
                using var json = JsonDocument.Parse(await replay.Content.ReadAsStringAsync());
                Assert.Equal(jobId, json.RootElement.GetProperty("jobId").GetGuid());
            }

            // A conflicting input for the same key is rejected.
            using (var conflict = await fixture.SendAsync(HttpMethod.Post,
                $"/api/mistakes/intakes/{record.Id}/{Guid.NewGuid()}/layout", new { requestKey }, token))
            {
                Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
                Assert.Equal("request_payload_conflict",
                    JsonDocument.Parse(await conflict.Content.ReadAsStringAsync()).RootElement.GetProperty("errorKind").GetString());
            }

            // A new key produces the next separate result revision.
            using (var rerun = await fixture.SendAsync(HttpMethod.Post, LayoutPath(), new { requestKey = Guid.NewGuid() }, token))
            {
                Assert.Equal(HttpStatusCode.OK, rerun.StatusCode);
                using var json = JsonDocument.Parse(await rerun.Content.ReadAsStringAsync());
                Assert.Equal(2, json.RootElement.GetProperty("resultRevision").GetInt32());
                Assert.NotEqual(jobId, json.RootElement.GetProperty("jobId").GetGuid());
            }

            // Explicit outcomes: absent request key and an unmanaged source. (A managed
            // source's validated manifest always contains a mistake image — the enqueue
            // no_layout_images guard is defensive-only and cannot be reached through a
            // valid retained manifest; ineligible formats fail per image at execution.)
            using (var missing = await fixture.SendAsync(HttpMethod.Post, LayoutPath(), new { }, token))
                Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
            using (var unknown = await fixture.SendAsync(HttpMethod.Post,
                $"/api/mistakes/intakes/{Guid.NewGuid()}/{Guid.NewGuid()}/layout", new { requestKey = Guid.NewGuid() }, token))
                Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        }
    }

    [Fact]
    public async Task StatusExposesPerImageStateValidatedRegionsAndNoCredentialMaterialAsync()
    {
        var (fixture, record) = await ManagedAsync(
            ["uploads/layout/a.png", "uploads/layout/b.png"],
            new Dictionary<string, byte[]> { ["uploads/layout/a.png"] = Png(100, 80), ["uploads/layout/b.png"] = Png(200, 160) });
        await using (fixture)
        {
            fixture.LayoutEnabled = true;
            await fixture.StartAsync();
            var token = fixture.Token();
            string LayoutPath() => $"/api/mistakes/intakes/{record.Id}/{record.ContentRevision}/layout";

            // Start over HTTP, then produce one accepted result with validated regions
            // through the fenced service primitives (the worker is not hosted here).
            Guid jobId;
            using (var started = await fixture.SendAsync(HttpMethod.Post, LayoutPath(), new { requestKey = Guid.NewGuid() }, token))
            {
                Assert.Equal(HttpStatusCode.OK, started.StatusCode);
                jobId = JsonDocument.Parse(await started.Content.ReadAsStringAsync()).RootElement.GetProperty("jobId").GetGuid();
            }
            var service = new LayoutJobService(fixture.DatabaseOptions, new LayoutCapabilityOptions(true),
                new StructaDocLayoutOptions { BaseUrl = "https://structadoc-layout.invalid", ApiKey = "secret-layout-key-value" });
            var claim = (await service.ClaimAsync())!;
            Assert.True(await service.PublishResultAsync(claim, "uploads/layout/a.png", new Domain.Models.LayoutDetectionResult
            {
                RequestId = "accepted-a", Width = 100, Height = 80, Orientation = 6,
                Engine = "structadoc", Model = "layout-smoke", Version = "0.1.13",
                Regions = [new(0, "text", new(0.1, 0.2, 0.5, 0.6)), new(1, "table", new(0.05, 0.02, 0.95, 0.98))]
            }));
            Assert.True(await service.PublishResultAsync(claim, "uploads/layout/b.png", new Domain.Models.LayoutDetectionResult
            { RequestId = "accepted-b", Width = 200, Height = 160, Regions = [] }));
            Assert.True(await service.CompleteJobAsync(claim));

            using (var status = await fixture.SendAsync(HttpMethod.Get, LayoutPath(), null, token))
            {
                Assert.Equal(HttpStatusCode.OK, status.StatusCode);
                var text = await status.Content.ReadAsStringAsync();
                Assert.DoesNotContain("secret-layout-key-value", text, StringComparison.Ordinal);
                using var json = JsonDocument.Parse(text);
                var jobs = json.RootElement.GetProperty("jobs");
                Assert.Equal(1, jobs.GetArrayLength());
                var job = jobs[0];
                Assert.Equal(jobId, job.GetProperty("jobId").GetGuid());
                Assert.Equal("Succeeded", job.GetProperty("status").GetString());
                Assert.NotNull(job.GetProperty("completedAt").GetString());
                Assert.All(job.GetProperty("images").EnumerateArray(),
                    image => Assert.Equal("Succeeded", image.GetProperty("status").GetString()));
                var result = job.GetProperty("results").EnumerateArray()
                    .Single(r => r.GetProperty("imagePath").GetString() == "uploads/layout/a.png");
                Assert.Equal("accepted-a", result.GetProperty("upstreamRequestId").GetString());
                Assert.Equal("mistake-layout-v1", result.GetProperty("contractId").GetString());
                Assert.Equal("top-left-origin-normalized", result.GetProperty("coordinateFrame").GetString());
                Assert.Equal(6, result.GetProperty("orientation").GetInt32());
                var region = result.GetProperty("regions")[0];
                Assert.Equal(0, region.GetProperty("regionId").GetInt32());
                Assert.Equal("text", region.GetProperty("label").GetString());
                Assert.Equal(0.1, region.GetProperty("x0").GetDouble());
                Assert.Equal(0.6, region.GetProperty("y1").GetDouble());
            }

            // A revision with no layout jobs yet answers with an explicit empty list.
            var (other, otherRecord) = await ManagedAsync(["uploads/layout/x.png"],
                new Dictionary<string, byte[]> { ["uploads/layout/x.png"] = Png(50, 40) });
            await using (other)
            {
                await other.StartAsync();
                using var empty = await other.SendAsync(HttpMethod.Get,
                    $"/api/mistakes/intakes/{otherRecord.Id}/{otherRecord.ContentRevision}/layout", null, other.Token());
                Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
                Assert.Equal(0, JsonDocument.Parse(await empty.Content.ReadAsStringAsync())
                    .RootElement.GetProperty("jobs").GetArrayLength());
            }
        }
    }

    [Fact]
    public async Task DisabledModeRefusesNewWorkWhileReplayAndReadsStayAvailableAsync()
    {
        var (fixture, record) = await ManagedAsync(["uploads/layout/a.png"],
            new Dictionary<string, byte[]> { ["uploads/layout/a.png"] = Png(100, 80) });
        await using (fixture)
        {
            fixture.LayoutEnabled = true;
            await fixture.StartAsync();
            var token = fixture.Token();
            string LayoutPath() => $"/api/mistakes/intakes/{record.Id}/{record.ContentRevision}/layout";
            var key = Guid.NewGuid();
            Guid jobId;
            using (var started = await fixture.SendAsync(HttpMethod.Post, LayoutPath(), new { requestKey = key }, token))
                jobId = JsonDocument.Parse(await started.Content.ReadAsStringAsync()).RootElement.GetProperty("jobId").GetGuid();

            // Restart with the capability snapshot off: new work is refused while the
            // exact replay and every status read stay authenticated and available.
            fixture.LayoutEnabled = false;
            await fixture.StartAsync();
            using (var refused = await fixture.SendAsync(HttpMethod.Post, LayoutPath(), new { requestKey = Guid.NewGuid() }, token))
            {
                Assert.Equal(HttpStatusCode.ServiceUnavailable, refused.StatusCode);
                Assert.Equal("layout_disabled",
                    JsonDocument.Parse(await refused.Content.ReadAsStringAsync()).RootElement.GetProperty("errorKind").GetString());
            }
            using (var replay = await fixture.SendAsync(HttpMethod.Post, LayoutPath(), new { requestKey = key }, token))
            {
                Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
                Assert.Equal(jobId, JsonDocument.Parse(await replay.Content.ReadAsStringAsync())
                    .RootElement.GetProperty("jobId").GetGuid());
            }
            using (var status = await fixture.SendAsync(HttpMethod.Get, LayoutPath(), null, token))
            {
                Assert.Equal(HttpStatusCode.OK, status.StatusCode);
                Assert.Equal(1, JsonDocument.Parse(await status.Content.ReadAsStringAsync())
                    .RootElement.GetProperty("jobs").GetArrayLength());
            }
        }
    }

    [Fact]
    public async Task LayoutRoutesRequireAnAuthenticatedAdminSubjectInEveryModeAsync()
    {
        var (fixture, record) = await ManagedAsync(["uploads/layout/a.png"],
            new Dictionary<string, byte[]> { ["uploads/layout/a.png"] = Png(100, 80) });
        await using (fixture)
        {
            fixture.LayoutEnabled = true;
            await fixture.StartAsync(strict: false);
            string LayoutPath() => $"/api/mistakes/intakes/{record.Id}/{record.ContentRevision}/layout";

            using (var anonymousPost = await fixture.SendAsync(HttpMethod.Post, LayoutPath(), new { requestKey = Guid.NewGuid() }))
                Assert.Equal(HttpStatusCode.Unauthorized, anonymousPost.StatusCode);
            using (var anonymousGet = await fixture.SendAsync(HttpMethod.Get, LayoutPath()))
                Assert.Equal(HttpStatusCode.Unauthorized, anonymousGet.StatusCode);
            using (var learner = await fixture.SendAsync(HttpMethod.Post, LayoutPath(),
                new { requestKey = Guid.NewGuid() }, fixture.Token(role: "student")))
                Assert.Equal(HttpStatusCode.Forbidden, learner.StatusCode);

            // Strict mode keeps the same managed-namespace requirement.
            await fixture.StartAsync(strict: true, resource: false);
            using (var strict = await fixture.SendAsync(HttpMethod.Post, LayoutPath(), new { requestKey = Guid.NewGuid() }))
                Assert.Equal(HttpStatusCode.Unauthorized, strict.StatusCode);
            using (var admin = await fixture.SendAsync(HttpMethod.Get, LayoutPath(), null, fixture.Token()))
                Assert.Equal(HttpStatusCode.OK, admin.StatusCode);
        }
    }
}
