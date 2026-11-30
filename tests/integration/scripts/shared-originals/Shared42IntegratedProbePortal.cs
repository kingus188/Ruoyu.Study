using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Xunit;

namespace WebApi.Tests;

[Collection("AI Tutor environment")]
public sealed class Shared42IntegratedProbePortal
{
    [Fact]
    public async Task SharedChatsRestoreWithoutEnablingLegacyMistakeWrites()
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
        var blocked = new ConcurrentQueue<HttpStatusCode>();
        var modelWrites = new ConcurrentQueue<HttpStatusCode>();
        bridge.Run(async ctx=> {
            if(!ctx.Request.Path.StartsWithSegments("/api/ai-tutor/learning") || ctx.Request.Method!="POST") {ctx.Response.StatusCode=404; return;}
            var path = ctx.Request.Path.Value!;
            var token = ctx.Request.Headers["X-Ruoyu-Learning-Token"].ToString();
            var body = await JsonSerializer.DeserializeAsync<JsonElement>(ctx.Request.Body, cancellationToken: ctx.RequestAborted);
            async Task<HttpResponseMessage> Callback(string route, object payload) {
                using var request = new HttpRequestMessage(HttpMethod.Post, route) { Content = JsonContent.Create(payload) };
                request.Headers.Add("X-Ruoyu-Learning-Token", token);
                return await callbacks.SendAsync(request, ctx.RequestAborted);
            }
            const string mistakes = "/api/ai-tutor/learning/mistakes";
            using var response = await Callback(path, body);
            if (path == mistakes) modelWrites.Enqueue(response.StatusCode);
            if (path.EndsWith("/originals/attach") && response.IsSuccessStatusCode) {
                // The same live chat capability just authorized a real attach for this conversation.
                var descriptor = await response.Content.ReadFromJsonAsync<JsonElement>();
                var conversationId = body.GetProperty("conversationId").GetGuid();
                var imageId = descriptor.GetProperty("imageId").GetGuid();
                foreach (var payload in new object[] { new { conversationId, imageId }, new { image } }) {
                    using var rejected = await Callback(mistakes, payload);
                    blocked.Enqueue(rejected.StatusCode);
                }
            }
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
        // Portal's fallback authorization can return 401 before the framework's 405 handler.
        // Check the real endpoint catalog as well, so a new unauthorized writer cannot pass.
        var learning = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText?.Trim('/') == "api/ai-tutor/learning/mistakes").ToArray();
        Assert.Contains(learning, e => e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Contains("GET") == true);
        Assert.DoesNotContain(learning, e => e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Contains("POST") != false);
        var rejectedStatuses = new[] { HttpStatusCode.Unauthorized, HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed };
        Assert.Equal(4, blocked.Count); Assert.All(blocked, status => Assert.Contains(status, rejectedStatuses));
        File.WriteAllLines(At("chats-done"), [first, second]); await Wait("sqlite-chats-ok");
        Assert.Equal(first, await Chat(new { conversationId=first,
            messages=new[]{new {role="user",content="把刚才的图存入错题本"}} }, "probe-save-rejected"));
        Assert.Contains(Assert.Single(modelWrites), rejectedStatuses);
        File.WriteAllText(At("model-done"), ""); await Wait("emenda-ready");
        factory.Services.GetRequiredService<IConfiguration>()["SharedOriginals:EnabledStudents:0"] = null;
        await Restore(first); await Restore(second);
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
