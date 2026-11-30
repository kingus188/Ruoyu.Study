using System.Net;
using System.Net.Http.Json;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Xunit;

namespace WebApi.Tests;

[Collection("AI Tutor environment")]
public sealed class Shared42IntegratedProbePortal
{
    [Fact]
    public async Task ChatDetailSubmitAndRestoreAfterUploadDeletion()
    {
        var dir = Environment.GetEnvironmentVariable("SHARED42_DIR")!;
        var student = Environment.GetEnvironmentVariable("SHARED42_STUDENT")!;
        string At(string name) => Path.Combine(dir,name);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(95));
        async Task Wait(string name) { while (!File.Exists(At(name))) { if (File.Exists(At("abort"))) throw new Exception("Peer probe aborted"); await Task.Delay(80,timeout.Token); } }
        await Wait("student-url"); await Wait("node-url");
        var image = "data:image/png;base64," + File.ReadAllText(At("image"));
        using var ca = X509Certificate2.CreateFromPem(File.ReadAllText(At("ca.pem")));
        using var f = new AiTutorFactory { RealTransport = true, Url = File.ReadAllText(At("node-url")) };
        f.Students.Add(new StudentInfo {Id=student});
        f.OriginalsConfiguration["StudentService:Url"] = File.ReadAllText(At("student-url"));
        f.OriginalsConfiguration["SharedOriginals:EnabledStudents:0"] = student;
        f.OriginalsConfiguration["SharedOriginals:PortalKey"] = Environment.GetEnvironmentVariable("SHARED42_PORTAL_KEY");
        using var factory = f.WithWebHostBuilder(builder=>builder.ConfigureTestServices(s=>s.AddHttpClient("StudentSharedOriginals").ConfigurePrimaryHttpMessageHandler(()=>new HttpClientHandler {
            UseCookies=false,AllowAutoRedirect=false,UseProxy=false,
            ServerCertificateCustomValidationCallback = (_,cert,_,errors)=> {
                if(cert is null || (errors & SslPolicyErrors.RemoteCertificateNameMismatch)!=0) return false;
                using var chain = new X509Chain(); chain.ChainPolicy.TrustMode=X509ChainTrustMode.CustomRootTrust;
                chain.ChainPolicy.CustomTrustStore.Add(ca); chain.ChainPolicy.RevocationMode=X509RevocationMode.NoCheck;
                return chain.Build(cert);
            }
        })));
        using var browser = factory.CreateClient();
        Assert.IsType<TestServer>(factory.Services.GetRequiredService<IServer>());
        using var callbacks = factory.CreateClient();
        var builder = Microsoft.AspNetCore.Builder.WebApplication.CreateEmptyBuilder(new() {ContentRootPath=dir});
        Microsoft.AspNetCore.Hosting.WebHostBuilderKestrelExtensions.UseKestrel(builder.WebHost, o=>o.Listen(IPAddress.Loopback,0));
        await using var bridge = builder.Build();
        bridge.Run(async ctx=> {
            if(!ctx.Request.Path.StartsWithSegments("/api/ai-tutor/learning") || ctx.Request.Method!="POST") {ctx.Response.StatusCode=404; return;}
            using var outbound = new HttpRequestMessage(HttpMethod.Post,ctx.Request.Path.Value) {Content=new StreamContent(ctx.Request.Body)};
            outbound.Content.Headers.ContentType=new("application/json");
            outbound.Headers.TryAddWithoutValidation("X-Ruoyu-Learning-Token",ctx.Request.Headers["X-Ruoyu-Learning-Token"].ToString());
            using var response=await callbacks.SendAsync(outbound,ctx.RequestAborted);
            ctx.Response.StatusCode=(int)response.StatusCode;ctx.Response.ContentType=response.Content.Headers.ContentType?.ToString();
            await response.Content.CopyToAsync(ctx.Response.Body,ctx.RequestAborted);
        });
        await bridge.StartAsync();
        var address=bridge.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        Assert.True(IPAddress.IsLoopback(IPAddress.Parse(new Uri(address).Host))); File.WriteAllText(At("portal-url"),address);
        var root = "/api/ai-tutor/tutoring/"; var query = "?studentId="+student;
        var unauthorized = await browser.GetAsync(root+"conversations"+query); Assert.Equal(HttpStatusCode.Unauthorized,unauthorized.StatusCode);
        browser.DefaultRequestHeaders.Authorization=new("Bearer", AiTutorFactory.Token());
        async Task<string> Chat(object body,string expected) {
            using var response = await browser.PostAsJsonAsync(root+"chat"+query,body,timeout.Token);
            var text = await response.Content.ReadAsStringAsync(); Assert.True(response.IsSuccessStatusCode,$"Chat HTTP {(int)response.StatusCode}: {text}");
            Assert.Contains("event: done",text); Assert.DoesNotContain("event: error",text); Assert.Contains(expected,text);
            return Assert.Single(response.Headers.GetValues("X-Conversation-Id"));
        }
        async Task Restore(string id) {
            var detail=await browser.GetFromJsonAsync<JsonElement>(root+"conversations/"+id+query,timeout.Token);
            Assert.Equal(id,detail.GetProperty("id").GetString());
            Assert.Equal(image, detail.GetProperty("messages")[0].GetProperty("image").GetString());
        }
        var input = new { messages=new[]{new {role="user",content="讲解这张图",image}}};
        var first = await Chat(input,"probe-image-ok"); var second = await Chat(input,"probe-image-ok"); Assert.NotEqual(first,second);
        using var denied = await browser.GetAsync(root+"conversations/"+first+"?studentId="+Guid.NewGuid()); Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        await Restore(first); await Restore(second);
        File.WriteAllText(At("chats-done"),""); await Wait("sqlite-before-submit-ok");
        async Task Save(string id,string label) => Assert.Equal(id,await Chat(new {conversationId=id,
            messages=new[]{new {role="user",content=$"{label}：把刚才的图存入错题本"}}},"probe-receipt-ok"));
        await Save(first,"首次收题");
        File.WriteAllText(At("submit-done"),""); await Wait("delete-ok");
        await Restore(first); await Restore(second);
        await Save(second,"再次收题");
        using var clear = await browser.DeleteAsync(root+"conversations"+query,timeout.Token);
        Assert.Equal(HttpStatusCode.OK,clear.StatusCode);
        Assert.Equal(2,(await clear.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("deletedCount").GetInt32());
        foreach (var id in new[]{first,second}) {
            using var missing=await browser.GetAsync(root+"conversations/"+id+query,timeout.Token);
            Assert.Equal(HttpStatusCode.NotFound,missing.StatusCode);
        }
        File.WriteAllText(At("portal-done"),"");
    }
}
