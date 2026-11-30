using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Xunit;
using Moq;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class SharedOriginalHttpTests
{
    internal static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGP4z8AAAAMBAQDJ/pLvAAAAAElFTkSuQmCC");
    private static ByteArrayContent Image()
    {
        var body = new ByteArrayContent(Png);
        body.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return body;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DirectAndChatSubmitShareOneObjectAndRecordInEitherOrder(bool directFirst)
    {
        await using var f = await SourceSnapshotFixture.CreateAsync(); await f.StartAsync();
        var client = f.Client!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", f.Name);
        var chat = $"/api/students/student-a/conversations/{Guid.NewGuid()}/originals";
        var uploads = "/api/students/student-a/uploads";
        var stage = $"uploads/staging/{Guid.NewGuid():N}/upload.jpg";
        await f.Files.WriteAsync(stage, Png);
        Task<HttpResponseMessage> Direct() => client.PostAsJsonAsync(uploads + "/by-paths", new { stagingPaths = new[]{stage}, clientHashes = new[]{new string('b',64)} });
        async Task<JsonElement> Result(HttpResponseMessage response) => (await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        JsonElement created = default;
        if (directFirst) created = await Result(await Direct());
        var image = await Result(await client.PostAsync(chat, Image()));
        var id = image.GetProperty("imageId").GetGuid();
        var submit = $"{chat}/{id}/submit";
        if (!directFirst) created = await Result(await client.PostAsync(submit, null));
        Assert.True(created.GetProperty("success").GetBoolean());
        var record = created.GetProperty("record").GetProperty("id").GetString();
        Assert.Equal(id, created.GetProperty("record").GetProperty("imageEntries")[0].GetProperty("imageId").GetGuid());
        var otherChat = $"/api/students/student-a/conversations/{Guid.NewGuid()}/originals";
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync($"{otherChat}/{id}/from-upload/{Guid.NewGuid()}", null)).StatusCode);
        Assert.Equal(id, (await Result(await client.PostAsync($"{otherChat}/{id}/from-upload/{record}", null))).GetProperty("imageId").GetGuid());
        var repeated = await Result(directFirst ? await client.PostAsync(submit, null) : await Direct());
        Assert.Equal(record,repeated.GetProperty("duplicates")[0].GetProperty("uploadRecordId").GetString());
        Assert.Equal(1L,await f.ScalarAsync<long>("SELECT count(*) FROM shared_original"));
        Assert.Equal(1L,await f.ScalarAsync<long>("SELECT count(*) FROM original_upload_hold"));
        var key = await f.ScalarAsync<string>("SELECT object_key FROM shared_original");
        Assert.StartsWith("uploads/originals/", key);
        Assert.Equal(Png,await f.Client!.GetByteArrayAsync(chat + "/" + id));
        f.Oss.Setup(o => o.GetPresignedUrlAsync(key, 300)).ReturnsAsync("https://example.invalid/test");
        var signed = await Result(await client.PostAsJsonAsync($"{uploads}/{record}/originals/presigned-url",new {objectPath=key,expirySeconds=99999,size="full"}));
        Assert.Equal(300,signed.GetProperty("expirySeconds").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound,(await client.PostAsJsonAsync($"{uploads}/{Guid.NewGuid()}/originals/presigned-url",new {objectPath=key})).StatusCode);
        var denied = await client.PostAsJsonAsync("/api/oss/presigned-url", new {objectPath=key, size="small"});
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        (await client.DeleteAsync(uploads + "/" + record)).EnsureSuccessStatusCode();
        Assert.Equal(0L,await f.ScalarAsync<long>("SELECT count(*) FROM original_upload_hold"));
        Assert.Equal(Png,await client.GetByteArrayAsync(chat + "/" + id));
        Assert.DoesNotContain(key, f.Deletes);
        Assert.Equal(0L,await f.ScalarAsync<long>("SELECT count(*) FROM image_fingerprint"));
    }

    [Fact]
    public async Task UnavailableStorageNeverPublishesAndLostPutResponseDoesNotWriteAgain()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync(); await f.StartAsync();
        var client = f.Client!; client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", f.Name);
        var chat = $"/api/students/student-a/conversations/{Guid.NewGuid()}/originals";
        int downloads=0;
        f.BeforeDownload = _ => ++downloads == 2 ? throw new IOException("Simulated response failure after put.") : Task.CompletedTask;
        Assert.Equal(HttpStatusCode.InternalServerError, (await client.PostAsync(chat,Image())).StatusCode);
        Assert.Equal(0L,await f.ScalarAsync<long>("SELECT count(*) FROM shared_original"));
        Assert.Equal(0L,await f.ScalarAsync<long>("SELECT count(*) FROM original_hold"));
        f.BeforeDownload=null;
        var success=await client.PostAsync(chat,Image()); success.EnsureSuccessStatusCode();
        Assert.Single(f.Oss.Invocations.Where(i=>i.Method.Name=="UploadAsync"));
        var image=(await success.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("imageId").GetGuid();
        var key=await f.ScalarAsync<string>("SELECT object_key FROM shared_original");
        await f.Files.WriteAsync(key,new byte[Png.Length]);
        Assert.Equal(HttpStatusCode.InternalServerError,(await client.GetAsync(chat+"/"+image)).StatusCode);
        Assert.Equal(HttpStatusCode.InternalServerError,(await client.PostAsync(chat+"/"+image+"/submit",null)).StatusCode);
        Assert.Equal(0L,await f.ScalarAsync<long>("SELECT count(*) FROM image_upload_record"));
        Assert.Single(f.Oss.Invocations.Where(i=>i.Method.Name=="UploadAsync"));
    }

    [Fact]
    public async Task ConcurrentChatAndJobHoldsDoNotSubmitAndOnlyTheirOwnerCanRead()
    {
        await using var f = await SourceSnapshotFixture.CreateAsync();
        await f.StartAsync();
        var conversation = Guid.NewGuid();
        var chat = $"/api/students/student-a/conversations/{conversation}/originals";
        var job = $"/api/students/student-a/emenda-jobs/{Guid.NewGuid()}/originals";
        Assert.Equal(HttpStatusCode.Unauthorized, (await f.Client!.PostAsync(chat, Image())).StatusCode);
        f.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", f.Name);
        var posts = await Task.WhenAll(f.Client.PostAsync(chat, Image()), f.Client.PostAsync(chat, Image()), f.SendAsync(HttpMethod.Post, job, "originals.hold", Image()));
        foreach (var post in posts) post.EnsureSuccessStatusCode();
        var descriptors = await Task.WhenAll(posts.Select(async post => (await post.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data")));
        var id = descriptors[0].GetProperty("imageId").GetGuid();
        Assert.All(descriptors, d => { Assert.Equal(id, d.GetProperty("imageId").GetGuid()); Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Png)), d.GetProperty("sha256").GetString()); });
        Assert.Equal(0L, await f.ScalarAsync<long>("SELECT count(*) FROM image_upload_record"));
        Assert.Equal(2L, await f.ScalarAsync<long>("SELECT count(*) FROM original_hold"));
        Assert.Equal(Png, await f.Client.GetByteArrayAsync(chat + "/" + id));
        Assert.Equal(HttpStatusCode.NotFound,(await f.Client.GetAsync(chat.Replace("student-a", "student-b") + "/" + id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await f.Client.GetAsync(chat.Replace(conversation.ToString(), Guid.NewGuid().ToString()) + "/" + id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await f.SendAsync(HttpMethod.Get, job + "/" + id, "uploads.scan")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await f.SendAsync(HttpMethod.Delete, job.Replace("student-a", "student-b") + "/" + id, "originals.hold")).StatusCode);
        Assert.Equal(Png, await (await f.SendAsync(HttpMethod.Get, job + "/" + id, "originals.hold")).Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.OK,(await f.SendAsync(HttpMethod.Delete, job + "/" + id, "originals.hold")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await f.SendAsync(HttpMethod.Get, job + "/" + id, "originals.hold")).StatusCode);
        Assert.Equal(Png, await f.Client.GetByteArrayAsync(chat + "/" + id));
        var submissions = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => f.Client.PostAsync($"{chat}/{id}/submit", null)));
        var outcomes = await Task.WhenAll(submissions.Select(async s => (await s.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data")));
        Assert.Single(outcomes.Where(o => o.GetProperty("success").GetBoolean()));
        Assert.Equal(1L, await f.ScalarAsync<long>("SELECT count(*) FROM image_upload_record"));
        Assert.Equal(1L, await f.ScalarAsync<long>("SELECT count(*) FROM original_upload_hold"));
    }
}
