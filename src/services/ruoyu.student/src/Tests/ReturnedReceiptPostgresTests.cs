using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class ReturnedReceiptPostgresTests
{
    private const string Operation = "receipt:pg-1";
    private static string Route(string operation = Operation) => $"/api/integrations/mistake/returns/{operation}/receipt";

    [Fact]
    public async Task OriginalCommittedReceiptSurvivesRecordEditsDeletionAndHttpsRestartAsync()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync();
        await f.SeedAsync(["uploads/猫😀:|.jpg", "uploads/a.jpg"]);
        await f.StartAsync();
        var payload = new { operationId = Operation, imageEntries = ReturnedReceiptTests.UnicodeEntries(), comments = "备注:|😀", returnReason = "退回中文|:" };
        using var create = await f.SendAsync(HttpMethod.Post, "/api/students/" + Uri.EscapeDataString("学😀") + "/uploads/returned",
            "uploads.return", JsonContent.Create(payload));
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        using var createJson = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        Assert.True(createJson.RootElement.GetProperty("data").GetProperty("success").GetBoolean());
        string digest;
        string createdAt;
        Guid recordId;
        await using (var context = f.Context())
        {
            var row = await context.ReturnedRecordOperations.AsNoTracking().SingleAsync();
            digest = row.PayloadDigest; recordId = row.UploadRecordId;
            createdAt = row.CreatedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'");
            Assert.Equal("141ae46614cbe29dcd08b781eb417f749ab49822e12d7faa3f387ae14f919153", digest);
        }
        using var old = await f.SendAsync(HttpMethod.Get, "/api/uploads/returned/" + Operation, "uploads.return");
        using var oldJson = JsonDocument.Parse(await old.Content.ReadAsStringAsync());
        var oldData = oldJson.RootElement.GetProperty("data");
        Assert.Equal(new[] { "createdAt", "operationId", "record", "studentId", "uploadRecordId" }, oldData.EnumerateObject().Select(p => p.Name).Order().ToArray());
        Assert.Equal(JsonValueKind.Object, oldData.GetProperty("record").ValueKind);
        var queries = new ReceiptQueries();
        await f.StartAsync(commands: queries);
        var receipt = await ReadAsync(f);
        using var json = JsonDocument.Parse(receipt);
        var data = json.RootElement.GetProperty("data");
        Assert.True(json.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal(new[] { "createdAt", "digestVersion", "operationId", "payloadDigest", "studentId", "uploadRecordId" }, data.EnumerateObject().Select(p => p.Name).Order().ToArray());
        Assert.Equal(Operation, data.GetProperty("operationId").GetString());
        Assert.Equal("学😀", data.GetProperty("studentId").GetString());
        Assert.Equal(recordId.ToString(), data.GetProperty("uploadRecordId").GetString());
        Assert.Equal(createdAt, data.GetProperty("createdAt").GetString());
        Assert.Equal(digest, data.GetProperty("payloadDigest").GetString());
        Assert.Equal("returned-payload-v1", data.GetProperty("digestVersion").GetString());
        var downloads = f.Downloads.Count;
        await using (var context = f.Context())
        {
            var repo = new ImageUploadRecordRepository(context);
            var record = (await repo.GetByIdAsync(recordId))!;
            record.Comments = "edited"; record.ReturnReason = "consumed";
            record.ImagePaths = [new() { Path = "uploads/edited.jpg", Type = "homework" }];
            await repo.UpdateAsync(record); await context.SaveChangesAsync();
        }
        Assert.Equal(receipt, await ReadAsync(f));
        await using (var context = f.Context())
        {
            await new ImageUploadRecordRepository(context).DeleteAsync(recordId);
            await context.SaveChangesAsync();
        }
        Assert.Equal(receipt, await ReadAsync(f));
        await f.StartAsync(enabled: false, strict: true, commands: queries);
        Assert.Equal(receipt, await ReadAsync(f));
        Assert.Equal(receipt, await ReadAsync(f));
        Assert.All(queries.Text, query =>
        {
            Assert.StartsWith("SELECT", query, StringComparison.Ordinal);
            Assert.Contains("returned_record_operation", query);
            Assert.DoesNotContain("image_upload_record", query);
        });
        Assert.Equal(downloads, f.Downloads.Count); Assert.Empty(f.Deletes);
        using var afterDelete = await f.SendAsync(HttpMethod.Get, "/api/uploads/returned/" + Operation, "uploads.return");
        using var afterDeleteJson = JsonDocument.Parse(await afterDelete.Content.ReadAsStringAsync());
        Assert.Equal(JsonValueKind.Null, afterDeleteJson.RootElement.GetProperty("data").GetProperty("record").ValueKind);
        using var replay = await f.SendAsync(HttpMethod.Post, "/api/students/" + Uri.EscapeDataString("学😀") + "/uploads/returned",
            "uploads.return", JsonContent.Create(payload));
        using var replayJson = JsonDocument.Parse(await replay.Content.ReadAsStringAsync());
        Assert.False(replayJson.RootElement.GetProperty("data").GetProperty("success").GetBoolean());
        Assert.Equal(1L, await f.ScalarAsync<long>("SELECT count(*) FROM returned_record_operation"));
        Assert.Equal(0L, await f.ScalarAsync<long>($"SELECT count(*) FROM image_upload_record WHERE id='{recordId}'"));
        // Removing the mutable-record table is a direct proof the new query has no hidden dependency.
        await f.SqlAsync("DROP TABLE image_upload_record CASCADE");
        Assert.Equal(receipt, await ReadAsync(f));
    }

    [Fact]
    public async Task NullAndEmptyHttpFieldsRetainOriginalV1DigestAndConflictsAsync()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync();
        await f.SeedAsync(["uploads/A"]); await f.StartAsync();
        var entries = new[] { new { path = "uploads/A", type = "mistake" } };
        using var create = await f.SendAsync(HttpMethod.Post, "/api/students/s/uploads/returned", "uploads.return",
            JsonContent.Create(new { operationId = Operation, imageEntries = entries, comments = (string?)null, returnReason = (string?)null }));
        using var firstJson = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        Assert.True(firstJson.RootElement.GetProperty("data").GetProperty("success").GetBoolean());
        using var replay = await f.SendAsync(HttpMethod.Post, "/api/students/s/uploads/returned", "uploads.return",
            JsonContent.Create(new { operationId = Operation, imageEntries = entries, comments = "", returnReason = "" }));
        using var replayJson = JsonDocument.Parse(await replay.Content.ReadAsStringAsync());
        Assert.True(replayJson.RootElement.GetProperty("data").GetProperty("replayed").GetBoolean());
        using var receipt = JsonDocument.Parse(await ReadAsync(f));
        Assert.Equal("407a1f76d8e7719465e2149ae854c71fabbbea3da62ffacede9cde2356cdf80c", receipt.RootElement.GetProperty("data").GetProperty("payloadDigest").GetString());
        using var conflict = await f.SendAsync(HttpMethod.Post, "/api/students/s/uploads/returned", "uploads.return",
            JsonContent.Create(new { operationId = Operation, imageEntries = entries, comments = "changed", returnReason = "" }));
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal(1L, await f.ScalarAsync<long>("SELECT count(*) FROM returned_record_operation"));
    }

    [Fact]
    public async Task OnlyCommittedRowsAreVisibleAndLegacyOperationsAreNotBackfilledAsync()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync(); await f.StartAsync();
        await AssertErrorAsync(f, "unknown", 404, "return_receipt_not_found");
        await using var connection = new NpgsqlConnection(f.Connection); await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var command = new NpgsqlCommand($"INSERT INTO returned_record_operation VALUES ('{Operation}','student-a','{new string('a', 64)}','{Guid.NewGuid()}',now())", connection, transaction))
            await command.ExecuteNonQueryAsync();
        await AssertErrorAsync(f, Operation, 404, "return_receipt_not_found");
        await transaction.CommitAsync();
        var receipt = await ReadAsync(f); Assert.Equal(receipt, await ReadAsync(f));
        await f.SeedAsync(["uploads/legacy.jpg"]);
        await using (var context = f.Context())
            Assert.Equal(ReturnedRecordOperationOutcome.Created,
                (await f.Domain(context).CreateReturnedRecordAsync("student-a", [new() { Path = "uploads/legacy.jpg", Type = "mistake" }], "legacy")).Outcome);
        await AssertErrorAsync(f, "legacy", 404, "return_receipt_not_found");
        await AssertErrorAsync(f, new string('a', 129), 400, "invalid_operation_id");
        using var boundary = await f.SendAsync(HttpMethod.Get, Route(new string('a', 128)), "uploads.return");
        Assert.Equal(HttpStatusCode.NotFound, boundary.StatusCode);
        Assert.Equal(1L, await f.ScalarAsync<long>("SELECT count(*) FROM returned_record_operation"));
        Assert.Empty(f.Deletes);
    }

    [Fact]
    public async Task BadPersistedRowsMissingTableAndDatabaseFailureFailClosedAsync()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync(); await f.StartAsync();
        var id = Guid.NewGuid();
        await f.SqlAsync($"INSERT INTO returned_record_operation VALUES ('{Operation}','student-a','{new string('a', 64)}','{id}',now())");
        foreach (var mutation in new[] { "payload_digest=''", "payload_digest='abc'", $"payload_digest='{new string('A', 64)}'",
            $"payload_digest='{new string('g', 64)}'", "student_id=' '", "upload_record_id='00000000-0000-0000-0000-000000000000'", "created_at='-infinity'", "created_at='infinity'" })
        {
            await f.SqlAsync($"UPDATE returned_record_operation SET {mutation} WHERE operation_id='{Operation}'");
            await AssertErrorAsync(f, Operation, 503, "return_receipt_unavailable");
            await f.SqlAsync($"UPDATE returned_record_operation SET student_id='student-a',payload_digest='{new string('a', 64)}',upload_record_id='{id}',created_at=now() WHERE operation_id='{Operation}'");
        }
        Assert.Equal(1L, await f.ScalarAsync<long>("SELECT count(*) FROM returned_record_operation"));
        Assert.Empty(f.Downloads); Assert.Empty(f.Deletes);
        await f.SqlAsync("DROP TABLE returned_record_operation");
        await AssertErrorAsync(f, Operation, 503, "return_receipt_unavailable");
        await f.StartAsync(databaseConnection: "Host=127.0.0.1;Port=1;Database=unavailable;Username=private;Password=private;Timeout=1");
        await AssertErrorAsync(f, Operation, 503, "return_receipt_unavailable");
        Assert.Empty(f.Downloads); Assert.Empty(f.Deletes);
    }

    [Fact]
    public async Task RequestAbortCancelsActualPostgresQueryWithoutWritesAsync()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync();
        var queries = new ReceiptQueries(); await f.StartAsync(commands: queries);
        await using var connection = new NpgsqlConnection(f.Connection); await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var command = new NpgsqlCommand("LOCK TABLE returned_record_operation IN ACCESS EXCLUSIVE MODE", connection, transaction))
            await command.ExecuteNonQueryAsync();
        using var cancellation = new CancellationTokenSource();
        var pending = f.SendAsync(HttpMethod.Get, Route(), "uploads.return", cancellationToken: cancellation.Token);
        await queries.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(queries.Token.CanBeCanceled);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        for (var attempt = 0; attempt < 50 && !queries.Token.IsCancellationRequested; attempt++) await Task.Delay(20);
        Assert.True(queries.Token.IsCancellationRequested);
        await transaction.RollbackAsync();
        await AssertErrorAsync(f, Operation, 404, "return_receipt_not_found");
        Assert.Equal(0L, await f.ScalarAsync<long>("SELECT count(*) FROM returned_record_operation"));
        Assert.Empty(f.Downloads); Assert.Empty(f.Deletes);
    }

    private static async Task<string> ReadAsync(SourceSnapshotFixture f)
    { using var response = await f.SendAsync(HttpMethod.Get, Route(), "uploads.return"); Assert.Equal(HttpStatusCode.OK, response.StatusCode); return await response.Content.ReadAsStringAsync(); }

    private static async Task AssertErrorAsync(SourceSnapshotFixture f, string operation, int status, string kind)
    {
        using var response = await f.SendAsync(HttpMethod.Get, Route(operation), "uploads.return");
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal($"{{\"success\":false,\"errorKind\":\"{kind}\"}}", await response.Content.ReadAsStringAsync());
    }

    private sealed class ReceiptQueries : DbCommandInterceptor
    {
        internal ConcurrentQueue<string> Text { get; } = new();
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal CancellationToken Token { get; private set; }
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        { Text.Enqueue(command.CommandText); Token = cancellationToken; Entered.TrySetResult(); return ValueTask.FromResult(result); }
    }
}
