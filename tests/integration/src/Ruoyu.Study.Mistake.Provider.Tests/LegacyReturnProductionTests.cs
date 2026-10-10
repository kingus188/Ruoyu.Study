extern alias consumer;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Minio;
using Minio.DataModel.Args;
using Moq;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Common.StorageReferences;
using Ruoyu.Study.MistakeReviewBff.Shared;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using MistakeHttpClient = consumer::Ruoyu.Study.MistakeBff.HttpClients.MistakeHttpClient;
using IStudentHttpClient = consumer::Ruoyu.Study.MistakeBff.HttpClients.IStudentHttpClient;

namespace Ruoyu.Study.Mistake.Service.Tests;

public sealed class LegacyReturnProductionTests
{
    [Theory]
    [InlineData("Capturing")][InlineData("Prepared")][InlineData("Sending")]
    public async Task ProductionProcessCrashDisabledRestartAndTwoWorkersResumeSameOperationAsync(string phase)
    {
        var endpoint = Environment.GetEnvironmentVariable("MISTAKE_TARGET_TEST_S3_ENDPOINT");
        if (string.IsNullOrWhiteSpace(endpoint)) throw Xunit.Sdk.SkipException.ForSkip("Set MISTAKE_TARGET_TEST_S3_ENDPOINT to owned Seaweed S3.");
        var bucket = "production-return-" + Guid.NewGuid().ToString("N");
        using var minio = new MinioClient().WithEndpoint(endpoint).WithCredentials("targetfixture", "targetfixture2026").Build();
        var oss = new S3OssService(new OssOptions { InternalEndpoint = endpoint, AccessKey = "targetfixture", SecretKey = "targetfixture2026", BucketName = bucket, PublicBaseUrl = "http://" + endpoint }, ["uploads/", "mistakes/"]);
        await minio.MakeBucketAsync(new MakeBucketArgs().WithBucket(bucket));
        try
        {
            await using var f = await SourceIntakeFixture.CreateAsync(sourceStrict: true);
            var issuer = LegacyProductionHost.ConfigureIssuer(f);
            var record = await f.SeedAsync(["uploads/a.jpg", "uploads/b.jpg"]);
            var id = await LegacyReturnPostgresTests.ReadyAsync(f, record.ImagePaths.Select(i => i.Path).ToArray());
            var original = new Dictionary<string, byte[]>();
            foreach (var (entry, index) in record.ImagePaths.Select((entry, index) => (entry, index)))
            {
                using var image = new Image<Rgba32>(4 + index, 6 + index, new Rgba32(70, 90, 210)); using var bytes = new MemoryStream(); await image.SaveAsJpegAsync(bytes); original[entry.Path] = bytes.ToArray(); bytes.Position = 0;
                await minio.PutObjectAsync(new PutObjectArgs().WithBucket(bucket).WithObject(entry.Path).WithStreamData(bytes).WithObjectSize(bytes.Length).WithContentType("image/jpeg"));
            }
            f.Source.Oss.Setup(o => o.DownloadAsync(It.IsAny<string>())).Returns((string path) => oss.DownloadAsync(path));
            f.Source.Oss.Setup(o => o.ObjectExistsAsync(It.IsAny<string>())).Returns((string path) => oss.ObjectExistsAsync(path));
            f.Source.Oss.Setup(o => o.UploadAsync(It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<OssBucket>(), It.IsAny<string?>()))
                .Returns((byte[] bytes, string name, string type, OssBucket target, string? folder) => oss.UploadAsync(bytes, name, type, target, folder));
            f.Source.Oss.Setup(o => o.DeleteAsync(It.IsAny<string>())).Returns((string path) => oss.DeleteAsync(path));
            await using var proxy = await LegacyS3Proxy.StartAsync(endpoint);
            proxy.CompleteAbortedCopy = phase == "Prepared";
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            proxy.ReleaseWaiters = () => release.TrySetResult();
            var receiptGets = 0;
            proxy.BeforeRequest = async context =>
            {
                var capture = phase == "Capturing" && context.Request.Method == "GET" && context.Request.Path.Value!.EndsWith("/uploads/a.jpg", StringComparison.Ordinal);
                var copy = phase == "Prepared" && LegacyS3Proxy.IsReturnCopy(context);
                if (capture || copy) { entered.TrySetResult(); if (copy) await release.Task; else await release.Task.WaitAsync(context.RequestAborted); }
            };
            f.Source.BeforeRequest = async context =>
            {
                if (phase == "Sending" && context.Request.Path.Value!.EndsWith("/receipt", StringComparison.Ordinal) && Interlocked.Increment(ref receiptGets) == 2)
                { entered.TrySetResult(); await release.Task.WaitAsync(context.RequestAborted); }
            };
            var settings = LegacyProductionHost.Settings(f, proxy.Endpoint, bucket, issuer, true);
            await using var first = await LegacyProductionHost.StartAsync(settings);
            first.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", f.Token(issuer: issuer));
            var body = new { reviewStatus = 3, reviewerId = f.Actor, returnReason = "Reason", rootCause = "", grade = 7, subject = 1 };
            var running = first.Client.PostAsJsonAsync($"/api/mistakes/{id}/review", body);
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(25));
            Assert.Equal(phase, await f.ScalarAsync<string>("SELECT phase FROM legacy_return"));
            await CheckWireAndBffAsync(first.Client, f, id, phase, false);
            var operation = await f.ScalarAsync<string>("SELECT operation_id FROM legacy_return");
            var attemptsBefore = await f.ScalarAsync<long>("SELECT count(*) FROM legacy_return_attempt");
            var abandoned = phase == "Prepared" ? await f.ScalarAsync<string>("SELECT object_key FROM legacy_return_attempt LIMIT 1") : null;
            var evidence = Environment.GetEnvironmentVariable("LEGACY_RETURN_PROCESS_EVIDENCE");
            if (evidence is not null) await File.WriteAllTextAsync(Path.Combine(evidence, phase + "-entered.json"), JsonSerializer.Serialize(new { phase, process = first.ProcessId, operation, attemptsBefore, reachedThrough = "production review endpoint", at = DateTime.UtcNow }));
            // The first process reached this phase through its public endpoint, with production DI.
            // Stop that exact instance. No fixture reconstruction or journal phase seeding occurs.
            await first.CrashAsync();
            try { using var ignored = await running; } catch (HttpRequestException) { }
            if (phase != "Prepared") release.TrySetResult(); proxy.BeforeRequest = null; f.Source.BeforeRequest = null;
            settings["Mistake__LegacyReturns__Enabled"] = "false";
            var disabledProcess = 0;
            await using (var disabled = await LegacyProductionHost.StartAsync(settings))
            {
                disabledProcess = disabled.ProcessId;
                disabled.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", f.Token(issuer: issuer));
                var before = await f.ScalarAsync<string>("SELECT to_jsonb(t)::text FROM legacy_return t");
                using var reject = await disabled.Client.PostAsJsonAsync($"/api/mistakes/{id}/review", body);
                Assert.Equal(HttpStatusCode.ServiceUnavailable, reject.StatusCode);
                using var state = await disabled.Client.GetAsync($"/api/mistakes/returns/{id}"); Assert.Equal(HttpStatusCode.OK, state.StatusCode);
                await Task.Delay(TimeSpan.FromSeconds(21));
                Assert.Equal(before, await f.ScalarAsync<string>("SELECT to_jsonb(t)::text FROM legacy_return t"));
                Assert.Equal(attemptsBefore, await f.ScalarAsync<long>("SELECT count(*) FROM legacy_return_attempt"));
            }
            if (phase == "Sending")
            {
                // Original receipt survives legal edit/consume/delete; recovery must never POST again.
                await using var source = f.Source.Context();
                var row = await source.ReturnedRecordOperations.SingleAsync();
                var returned = await f.Source.Domain(source).GetUploadRecordAsync(row.UploadRecordId, record.StudentId); Assert.NotNull(returned);
                Assert.True(await f.Source.Domain(source).RotateUploadImageAsync(returned!.Id, record.StudentId, 0, 90));
                var edited = await f.Source.Domain(source).GetUploadRecordAsync(returned.Id, record.StudentId);
                var consumed = await f.Source.Domain(source).RemoveProcessedImagesAsync(returned.Id, [edited!.ImagePaths[0].Path]); Assert.True(consumed.Success);
                Assert.True(await f.Source.Domain(source).DeleteUploadRecordAsync(returned.Id, record.StudentId, deleteOssFiles: false));
            }
            var postsBefore = f.Source.Requests.Count(r => r.Method == "POST");
            settings["Mistake__LegacyReturns__Enabled"] = "true";
            await using var second = await LegacyProductionHost.StartAsync(settings);
            await using var third = await LegacyProductionHost.StartAsync(settings);
            second.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", f.Token(issuer: issuer));
            third.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", f.Token(issuer: issuer));
            var simultaneous = new[] { second.Client.PostAsJsonAsync($"/api/mistakes/{id}/review", body), third.Client.PostAsJsonAsync($"/api/mistakes/{id}/review", body) };
            foreach (var task in simultaneous) { using var response = await task; Assert.Contains(response.StatusCode, new[] { HttpStatusCode.Accepted, HttpStatusCode.OK }); }
            await LegacyProductionHost.WaitAsync(async () => await f.ScalarAsync<string>("SELECT phase FROM legacy_return") == "Completed", TimeSpan.FromSeconds(90));
            await CheckWireAndBffAsync(second.Client, f, id, phase, true);
            Assert.Equal(operation, await f.ScalarAsync<string>("SELECT operation_id FROM legacy_return"));
            Assert.Equal(1, await f.ScalarAsync<long>("SELECT count(*) FROM legacy_return"));
            Assert.Equal(1, await f.ScalarAsync<long>("SELECT count(*) FROM process_log WHERE action=4"));
            Assert.Equal(1, await f.Source.ScalarAsync<long>("SELECT count(*) FROM returned_record_operation"));
            Assert.Equal(phase == "Sending" ? postsBefore : 1, f.Source.Requests.Count(r => r.Method == "POST"));
            Assert.Equal(1, await f.ScalarAsync<long>("SELECT count(*) FROM mistake_practice"));
            Assert.Equal(2, await f.ScalarAsync<long>("SELECT count(*) FROM process_log"));
            Assert.Equal(0, await f.ScalarAsync<long>("SELECT count(*) FROM source_intake_group"));
            if (abandoned is not null)
            {
                release.TrySetResult();
                await LegacyProductionHost.WaitAsync(() => oss.ObjectExistsAsync(abandoned), TimeSpan.FromSeconds(15));
                await using var retained = f.Context();
                var old = await retained.LegacyReturnAttempts.SingleAsync(a => a.ObjectKey == abandoned);
                Assert.Equal("Reserved", old.Phase);
                Assert.False(await retained.LegacyReturnObjects.AnyAsync(o => o.SelectedAttemptId == old.AttemptId));
            }
            foreach (var (path, expected) in original)
            { using var stream = await oss.DownloadAsync(path); using var bytes = new MemoryStream(); await stream.CopyToAsync(bytes); Assert.Equal(expected, bytes.ToArray()); }
            await using var db = f.Context();
            foreach (var attempt in await db.LegacyReturnAttempts.ToListAsync()) Assert.True(await oss.ObjectExistsAsync(attempt.ObjectKey) || attempt.Phase == "Reserved");
            var references = new StorageReferenceStore(f.Connection, new("mistake"));
            var snapshot = await references.CaptureAsync("fixture", CancellationToken.None);
            var page = await references.GetPageAsync(snapshot.SnapshotId, 0, "fixture", CancellationToken.None);
            Assert.False(snapshot.DeletionAuthorized);
            Assert.All(original.Keys, path => Assert.Contains(path, page.Keys));
            Assert.All(await db.LegacyReturnAttempts.ToListAsync(), a => Assert.Contains(a.ObjectKey, page.Keys));
            await second.CrashAsync(); await third.CrashAsync();
            settings["Mistake__LegacyReturns__Enabled"] = "false";
            var completedDisabledProcess = 0;
            await using (var completedDisabled = await LegacyProductionHost.StartAsync(settings))
            {
                completedDisabledProcess = completedDisabled.ProcessId;
                completedDisabled.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", f.Token(issuer: issuer));
                await CheckWireAndBffAsync(completedDisabled.Client, f, id, phase, true);
                completedDisabled.Client.DefaultRequestHeaders.Authorization = null;
                using var anonymous = await completedDisabled.Client.GetAsync($"/api/mistakes/returns/{id}");
                Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
                completedDisabled.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", f.Token("user", issuer: issuer));
                using var learner = await completedDisabled.Client.GetAsync($"/api/mistakes/returns/{id}");
                Assert.Equal(HttpStatusCode.Forbidden, learner.StatusCode);
                Assert.Equal(1, await f.ScalarAsync<long>("SELECT count(*) FROM legacy_return"));
                Assert.Equal(1, await f.ScalarAsync<long>("SELECT count(*) FROM process_log WHERE action=4"));
                Assert.Equal(phase == "Sending" ? postsBefore : 1, f.Source.Requests.Count(r => r.Method == "POST"));
            }
            if (evidence is not null) await File.WriteAllTextAsync(Path.Combine(evidence, phase + ".json"), JsonSerializer.Serialize(new { phase, firstProcess = first.ProcessId, disabledProcess, secondProcess = second.ProcessId, thirdProcess = third.ProcessId, completedDisabledProcess, operation, state = "Completed", studentRecords = 1, finalLogs = 1, attemptsBefore, attemptsAfter = await db.LegacyReturnAttempts.CountAsync(), completedDisabledReplay = true, anonymousStateStatus = 401, learnerStateStatus = 403, oldLateCopySelected = false }));
        }
        finally
        {
            foreach (var item in await oss.ListObjectsAsync()) await minio.RemoveObjectAsync(new RemoveObjectArgs().WithBucket(bucket).WithObject(item.ObjectPath));
            await minio.RemoveBucketAsync(new RemoveBucketArgs().WithBucket(bucket));
        }
    }

    private static async Task CheckWireAndBffAsync(HttpClient http, SourceIntakeFixture f, Guid id, string phase, bool completed)
    {
        using var wire = await http.PostAsJsonAsync($"/api/mistakes/{id}/review", new { reviewStatus = 3, reviewerId = f.Actor, returnReason = "Reason", rootCause = "", grade = 7, subject = 1 });
        Assert.Equal(completed ? HttpStatusCode.OK : HttpStatusCode.Accepted, wire.StatusCode);
        using var raw = JsonDocument.Parse(await wire.Content.ReadAsStringAsync());
        Assert.Equal(completed, raw.RootElement.GetProperty("data").GetProperty("success").GetBoolean());
        var actual = new MistakeHttpClient(http, NullLogger<MistakeHttpClient>.Instance);
        var resolver = new Mock<ISubjectResolver>(); resolver.Setup(s => s.GetSubjectIds(It.IsAny<ClaimsPrincipal>())).Returns([1]);
        var controller = new MistakeReviewController(actual, new Mock<IStudentHttpClient>().Object, resolver.Object, NullLogger<MistakeReviewController>.Instance)
        { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", f.Actor.ToString()), new Claim("role", "teacher")], "fixture")) } } };
        var result = Assert.IsType<OkObjectResult>(await controller.ReviewItem(new() { Id = id.ToString(), ReviewStatus = 3, ReturnReason = "Reason", RootCause = "", Grade = 7, Subject = 1 }, CancellationToken.None));
        var json = JsonSerializer.SerializeToElement(result.Value, new JsonSerializerOptions(JsonSerializerDefaults.Web)); Assert.Equal(completed, json.GetProperty("success").GetBoolean());
        if (!completed) Assert.Equal("退回处理中，请稍后重试", json.GetProperty("message").GetString());
        var directory = Environment.GetEnvironmentVariable("LEGACY_RETURN_UI_EVIDENCE");
        if (directory is not null)
        {
            Directory.CreateDirectory(Path.Combine(directory, phase));
            await File.WriteAllTextAsync(Path.Combine(directory, phase, completed ? "completed.json" : "pending.json"), json.GetRawText());
            await File.WriteAllTextAsync(Path.Combine(directory, phase, completed ? "completed-provider.json" : "pending-provider.json"), raw.RootElement.GetRawText());
        }
    }
}
