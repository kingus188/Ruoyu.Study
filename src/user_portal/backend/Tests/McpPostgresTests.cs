using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Npgsql;
using WebApi.Mcp;
using Xunit;

namespace WebApi.Tests;

public sealed class McpPostgresTests
{
    private sealed class DatabaseFactAttribute : FactAttribute
    {
        public DatabaseFactAttribute()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MCP_TEST_ADMIN_CONNECTION")))
                Skip = "Set MCP_TEST_ADMIN_CONNECTION to an isolated PostgreSQL admin database.";
        }
    }

    private static JsonElement Body(IResult result) =>
        JsonSerializer.SerializeToElement(Assert.IsAssignableFrom<IValueHttpResult>(result).Value);

    [DatabaseFact]
    public async Task RestorePreservesScopeAndAllowsOwnerOnlyReplacementAsync()
    {
        var admin = Environment.GetEnvironmentVariable("MCP_TEST_ADMIN_CONNECTION")!;
        await using var db = new NpgsqlConnection(admin);
        await db.OpenAsync();
        var original = "portal_" + Guid.NewGuid().ToString("N");
        var restored = original + "_restored";
        var directory = Directory.CreateTempSubdirectory();
        async Task ExecuteAsync(string sql)
        {
            await using var cmd = new NpgsqlCommand(sql, db);
            await cmd.ExecuteNonQueryAsync();
        }
        McpGrants Store(string name) => new(TimeProvider.System, directory.FullName,
            new NpgsqlConnectionStringBuilder(admin) { Database = name, Pooling = false }.ConnectionString);
        var ct = CancellationToken.None;
        try
        {
            await ExecuteAsync($"CREATE DATABASE {original}");
            var path = Path.Combine(directory.FullName, "grants.json");
            await File.WriteAllTextAsync(path, "{}", ct);
            var grant = new McpGrants.Grant(Guid.NewGuid(), "owner", "student", "phone", ["mistake_summary", "list_homework"], "1234");
            var token = "rmcp_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
            var json = JsonSerializer.Serialize(new Dictionary<string, McpGrants.Grant> { [digest] = grant });
            await File.WriteAllTextAsync(path, json.Replace("mistake_summary", "unknown"), ct);
            await Assert.ThrowsAsync<InvalidDataException>(() => Store(original).InitializeAsync(ct));
            await File.WriteAllTextAsync(path, json, ct);
            await Task.WhenAll(Store(original).InitializeAsync(ct), Store(original).InitializeAsync(ct));
            Assert.Throws<InvalidOperationException>(() => new McpGrants(TimeProvider.System, directory.FullName));
            await ExecuteAsync($"CREATE DATABASE {restored} TEMPLATE {original}");
            File.Delete(path);
            File.Delete(path + ".migrated");
            var store = Store(restored);
            await store.InitializeAsync(ct);
            var imported = Assert.Single(await store.ListAsync(grant.Owner, ct));
            Assert.False(imported.AllStudents);
            Assert.Equal(grant.Id, imported.Id);
            Assert.Equal(grant.Tools, imported.Tools);
            Assert.Equal(grant.StudentId, imported.StudentId);
            Assert.Equal(grant.Phone, imported.Phone);
            Assert.Equal(grant.DeviceSuffix, imported.DeviceSuffix);
            Assert.Empty(await store.ListAsync("other", ct));
            Assert.Equal(grant.Id, (await store.FindAsync(token, ct))?.Id);
            var begin = Body(await store.BeginAsync(ct));
            var code = begin.GetProperty("code").GetString()!;
            var device = begin.GetProperty("device").GetString()!;
            Assert.False(await store.ApproveAsync(code, grant with { Owner = "other" }, true, ct));
            Assert.False(await store.ApproveAsync(code, grant with { StudentId = "other" }, true, ct));
            Assert.False(await store.ApproveAsync(code, grant with { Tools = ["list_mistakes"] }, true, ct));
            Assert.True(await store.ApproveAsync(code, grant, true, ct));
            var replacement = Body(await store.RedeemAsync(code, device, ct)).GetProperty("token").GetString()!;
            Assert.Null(await store.FindAsync(token, ct));
            Assert.Equal(grant.Id, (await store.FindAsync(replacement, ct))?.Id);
            Assert.False(await store.RevokeAsync("other", grant.Id, ct));
            var pending = Body(await store.BeginAsync(ct));
            var pendingCode = pending.GetProperty("code").GetString()!;
            Assert.True(await store.ApproveAsync(pendingCode, grant, true, ct));
            Assert.True(Assert.Single(await store.ListAsync(grant.Owner, ct)).Pending);
            Assert.True(await Store(restored).RevokeAsync(grant.Owner, grant.Id, ct));
            var denied = await store.RedeemAsync(pendingCode, pending.GetProperty("device").GetString()!, ct);
            Assert.Equal(401, Assert.IsAssignableFrom<IStatusCodeHttpResult>(denied).StatusCode);
            Assert.Null(await store.FindAsync(replacement, ct));
            await File.WriteAllTextAsync(path, json, ct);
            await Store(restored).InitializeAsync(ct);
            Assert.Empty(await store.ListAsync(grant.Owner, ct));
            var fresh = Body(await store.BeginAsync(ct));
            var newCode = fresh.GetProperty("code").GetString()!;
            var account = grant with { Id = Guid.NewGuid(), StudentId = "", AllStudents = true };
            Assert.True(await store.ApproveAsync(newCode, account, false, ct));
            var issued = Body(await store.RedeemAsync(newCode, fresh.GetProperty("device").GetString()!, ct));
            var saved = await Store(restored).FindAsync(issued.GetProperty("token").GetString()!, ct);
            Assert.NotNull(saved);
            Assert.True(saved.AllStudents);
            Assert.Equal("", saved.StudentId);
            Assert.Equal(account.Tools, saved.Tools);
            var renew = Body(await store.BeginAsync(ct));
            var renewCode = renew.GetProperty("code").GetString()!;
            Assert.False(await store.ApproveAsync(renewCode, account with { AllStudents = false }, true, ct));
            Assert.True(await store.ApproveAsync(renewCode, account, true, ct));
            var renewed = Body(await store.RedeemAsync(renewCode, renew.GetProperty("device").GetString()!, ct));
            Assert.True((await store.FindAsync(renewed.GetProperty("token").GetString()!, ct))?.AllStudents);
        }
        finally
        {
            await ExecuteAsync($"DROP DATABASE IF EXISTS {restored}");
            await ExecuteAsync($"DROP DATABASE IF EXISTS {original}");
            directory.Delete(true);
        }
    }
}
