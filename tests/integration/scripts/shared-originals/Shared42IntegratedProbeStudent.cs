using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Moq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class Shared42IntegratedProbeStudent
{
    [Fact]
    public async Task ServeAndReconcile()
    {
        var dir = Environment.GetEnvironmentVariable("SHARED42_DIR")!;
        var student = Environment.GetEnvironmentVariable("SHARED42_STUDENT")!;
        var key = Environment.GetEnvironmentVariable("SHARED42_PORTAL_KEY")!;
        string FileAt(string file) => Path.Combine(dir, file);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(100));
        async Task Wait(string name) { while (!File.Exists(FileAt(name))) { if (File.Exists(FileAt("abort"))) throw new Exception("Peer probe aborted"); await Task.Delay(80, timeout.Token); } }
        await using var f = await SourceSnapshotFixture.CreateAsync();
        Assert.Equal(15, await f.ScalarAsync<int>("SELECT current_setting('server_version_num')::integer / 10000"));
        await f.StartAsync();
        var config = f.App!.Services.GetRequiredService<IConfiguration>();
        config["SharedOriginals:EnabledStudents:1"] = student;
        config["SharedOriginals:PortalKey"] = key;
        File.Copy(f.WriteTrustedCa(), FileAt("ca.pem"));
        File.WriteAllText(FileAt("student-url"), f.Client!.BaseAddress!.AbsoluteUri);
        async Task<long> Count(string table) => await f.ScalarAsync<long>("SELECT count(*) FROM " + table);
        var png = Convert.FromBase64String(File.ReadAllText(FileAt("image")));
        async Task CheckObject() {
            Assert.Equal(1L, await Count("shared_original"));
            var objectFile = Assert.Single(Directory.GetFiles(Path.Combine(f.Root, "objects"), "*", SearchOption.AllDirectories));
            Assert.Equal(png, await File.ReadAllBytesAsync(objectFile));
            Assert.Equal(2L, await Count("original_hold"));
        }
        await Wait("chats-done"); await CheckObject();
        Assert.Equal(0L, await Count("image_upload_record")); Assert.Equal(0L, await Count("original_upload_hold"));
        var path = $"/api/students/{student}/conversations/";
        Assert.Equal(2, f.Requests.Count(x=>x.Method=="POST" && x.Path.StartsWith(path) && x.Path.EndsWith("/originals")));
        Assert.True(f.Requests.Count(x=>x.Method=="GET" && x.Path.StartsWith(path)) >= 2);
        File.WriteAllText(FileAt("pre-submit-ok"), "2 holds; 1 file; 0 upload records");
        await Wait("submit-done"); await CheckObject();
        Assert.Equal(1L, await Count("image_upload_record")); Assert.Equal(1L, await Count("original_upload_hold"));
        Assert.Single(f.Requests.Where(x=>x.Method=="POST" && x.Path.EndsWith("/submit")));
        var id = await f.ScalarAsync<string>("SELECT id::text FROM image_upload_record");
        f.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",key);
        (await f.Client.DeleteAsync($"/api/students/{student}/uploads/{id}")).EnsureSuccessStatusCode();
        Assert.Equal(0L, await Count("original_upload_hold")); await CheckObject();
        File.WriteAllText(FileAt("delete-ok"), "1 submitted; upload hold removed; 2 chat holds retained");
        await Wait("portal-done");
        var reads = f.Requests.Where(x=>x.Method=="GET" && x.Path.StartsWith(path)).ToList();
        var image = reads.First().Path.Split('/').Last();
        Assert.True(Guid.TryParse(image, out _)); Assert.All(reads,r=>Assert.EndsWith(image,r.Path));
        Assert.Equal(2,f.Requests.Count(x=>x.Method=="POST" && x.Path.EndsWith("/submit")));
        Assert.Equal(1L,await Count("image_upload_record")); Assert.Equal(1L,await Count("original_upload_hold"));
        var record=await f.ScalarAsync<string>("SELECT record_id::text FROM original_upload_hold");
        var objectKey=await f.ScalarAsync<string>("SELECT object_key FROM shared_original");
        // Only the fixture's object-storage signer/listener is synthetic. The Student endpoint checks record ownership.
        var builder=WebApplication.CreateEmptyBuilder(new() {ContentRootPath=dir});
        builder.WebHost.UseKestrel(o=>o.Listen(IPAddress.Loopback,0)); builder.Services.AddRouting();
        await using var objects=builder.Build();
        var ticket="/signed/"+Guid.NewGuid().ToString("N");
        objects.MapGet(ticket,async ()=>Results.Stream(await f.Files.DownloadAsync(objectKey),"image/png"));
        await objects.StartAsync();
        var origin=objects.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        var signedUri=new Uri(new Uri(origin),ticket);
        f.Oss.Setup(o=>o.GetPresignedUrlAsync(objectKey,60)).ReturnsAsync(signedUri.AbsoluteUri);
        var body=new {objectPath=objectKey,size="full",expirySeconds=60};
        string Route(string recordId) => $"/api/students/{student}/uploads/{recordId}/originals/presigned-url";
        using var denied=await f.Client.PostAsJsonAsync(Route(Guid.NewGuid().ToString()),body);
        Assert.Equal(HttpStatusCode.NotFound,denied.StatusCode);
        using var signed=await f.Client.PostAsJsonAsync(Route(record),body);
        Assert.Equal(HttpStatusCode.OK,signed.StatusCode);
        var result=(await signed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        Assert.Equal(signedUri.AbsoluteUri,result.GetProperty("url").GetString());
        using var download=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false});
        Assert.Equal(png,await download.GetByteArrayAsync(signedUri));
        Assert.Single(Directory.GetFiles(Path.Combine(f.Root,"objects"),"*",SearchOption.AllDirectories));
        File.WriteAllText(FileAt("image-id"), image);
    }
}
