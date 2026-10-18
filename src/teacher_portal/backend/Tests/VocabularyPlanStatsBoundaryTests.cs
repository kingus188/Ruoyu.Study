using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Moq;
using Ruoyu.Study.MistakeReviewBff.Shared;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using TeacherWebApi.Database;
using TeacherWebApi.Services;
using Xunit;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace TeacherWebApi.Tests;

public sealed class VocabularyPlanStatsBoundaryTests
{
    private static readonly Guid Teacher = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Student = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Other = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static string Path => $"/api/admin/vocabulary/plans/stats?studentId={Student}";
    private static string Input => new JsonObject { ["planIds"] = new JsonArray(Other.ToString()) }.ToJsonString();
    private static JsonObject Batch() => new() { ["plans"] = new JsonArray(new JsonObject { ["id"] = Other.ToString(), ["studentId"] = Student.ToString() }) };
    private static JsonObject Row() => new() { ["planId"] = Other.ToString(), ["missing"] = false, ["studentId"] = Student.ToString(), ["status"] = "Active", ["totalWords"] = 10, ["learnedWords"] = 12, ["learningProgress"] = 1.2, ["checkInDays"] = 3, ["elapsedDays"] = 2, ["checkInRate"] = 1.5, ["previouslyLearnedWords"] = 4, ["correctOptionId"] = "secret" };
    private static JsonArray Stats() => new(Row());
    private static HttpResponseMessage Response(int status, JsonNode data, bool success = true) => new((HttpStatusCode)status) { Content = new StringContent(new JsonObject { ["success"] = success, ["data"] = data, ["sql"] = "secret" }.ToJsonString()) };
    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string? body = null, string? path = null, CancellationToken ct = default) => client.PostAsync(path ?? Path, new StringContent(body ?? Input, System.Text.Encoding.UTF8, "application/json"), ct);
    [Theory]
    [InlineData("anonymous",401)] [InlineData("non-teacher",403)] [InlineData("no-english",403)] [InlineData("unmanaged",403)] [InlineData("invalid-identity",403)] [InlineData("teacher-failure",503)] [InlineData("subject-failure",503)] [InlineData("student-failure",503)]
    public async Task Http_IdentityDenied_NeverCallsDownstreamAsync(string scenario,int status)
    {
        using var factory = new Factory();
        if(scenario=="non-teacher") factory.Teachers.Setup(d=>d.IsTeacherByUserId(It.IsAny<string>())).Returns(false);
        if(scenario=="no-english") factory.Subjects.Setup(s=>s.GetSubjectIds(It.IsAny<ClaimsPrincipal>())).Returns([1]);
        if(scenario=="unmanaged") factory.Students.Setup(s=>s.FetchAsync(It.IsAny<string>(),It.IsAny<CancellationToken>())).ReturnsAsync([new StudentInfo { Id=Other.ToString() }]);
        if(scenario=="teacher-failure") factory.Teachers.Setup(d=>d.IsTeacherByUserId(It.IsAny<string>())).Throws(new InvalidOperationException("secret"));
        if(scenario=="subject-failure") factory.Subjects.Setup(s=>s.GetSubjectIds(It.IsAny<ClaimsPrincipal>())).Throws(new InvalidOperationException("secret"));
        if(scenario=="student-failure") factory.Students.Setup(s=>s.FetchAsync(It.IsAny<string>(),It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("secret"));
        using var client=factory.Client(scenario!="anonymous",scenario=="invalid-identity"?"invalid":null); using var response=await PostAsync(client);
        ((int)response.StatusCode).Should().Be(status);factory.Calls.Should().BeEmpty();(await response.Content.ReadAsStringAsync()).Should().NotContain("secret");
    }
    [Theory]
    [InlineData("{}")] [InlineData("[]")] [InlineData("null")] [InlineData("{bad")]
    [InlineData("{\"planIds\":null}")] [InlineData("{\"planIds\":[]}")] [InlineData("{\"planIds\":[null]}")] [InlineData("{\"planIds\":[1]}")]
    [InlineData("{\"planIds\":[\"bad\"]}")] [InlineData("{\"planIds\":[\"00000000-0000-0000-0000-000000000000\"]}")]
    [InlineData("duplicate")] [InlineData("case-conflict")] [InlineData("over-limit")]
    [InlineData("offset-null")] [InlineData("offset-string")] [InlineData("offset-fraction")] [InlineData("offset-low")] [InlineData("offset-high")] [InlineData("offset-overflow")] [InlineData("offset-conflict")]
    public async Task Http_StrictInput_NoDownstreamAsync(string scenario)
    {
        var input=scenario;
        if(scenario=="duplicate"||scenario=="case-conflict") input=Input.TrimEnd('}')+",\""+(scenario=="duplicate"?"planIds":"PLANIDS")+"\":[]}";
        if(scenario=="over-limit") input=new JsonObject { ["planIds"]=new JsonArray(Enumerable.Repeat(Other.ToString(),101).Select(s=>(JsonNode)JsonValue.Create(s)!).ToArray()) }.ToJsonString();
        if(scenario.StartsWith("offset-")) input=Input.TrimEnd('}')+",\"tzOffsetMinutes\":"+(scenario switch { "offset-null"=>"null", "offset-string"=>"\"0\"", "offset-fraction"=>"1.5", "offset-low"=>"-721", "offset-high"=>"841", "offset-overflow"=>"2147483648", _=>"0,\"TZOFFSETMINUTES\":0" })+"}";
        using var factory=new Factory();using var client=factory.Client();using var response=await PostAsync(client,input);response.StatusCode.Should().Be(HttpStatusCode.BadRequest);factory.Calls.Should().BeEmpty();
    }
    [Theory] [InlineData("")] [InlineData("?studentId=bad")] [InlineData("?studentId=00000000-0000-0000-0000-000000000000")] [InlineData("?studentId=22222222-2222-2222-2222-222222222222&STUDENTID=22222222-2222-2222-2222-222222222222")]
    public async Task Http_InvalidStudentQuery_NoDownstreamAsync(string query) { using var f=new Factory();using var c=f.Client();using var r=await PostAsync(c,path:"/api/admin/vocabulary/plans/stats"+query);r.StatusCode.Should().Be(HttpStatusCode.BadRequest);f.Calls.Should().BeEmpty(); }
    [Theory] [InlineData(-720)] [InlineData(840)] [InlineData(0)]
    public async Task Http_CanonicalBodyCredentialFreeOrderAndWhitelistAsync(int offset)
    {
        using var f=new Factory();using var c=f.Client();var input=new JsonObject { ["planIds"]=new JsonArray(Other.ToString("B").ToUpperInvariant(),Teacher.ToString(),Other.ToString()),["tzOffsetMinutes"]=offset,["actor"]="admin",["teacherId"]="secret" }.ToJsonString();
        f.Reply=(request,_)=>Task.FromResult(Response(200,request.RequestUri!.AbsolutePath.EndsWith("batch-get")?Batch():new JsonArray(Row(),new JsonObject { ["planId"]=Teacher.ToString(),["missing"]=true,["secret"]="secret" })));
        using var r=await PostAsync(c,input,Path+"&actor=admin&teacherId=secret");r.StatusCode.Should().Be(HttpStatusCode.OK);f.Calls.Should().Equal("/api/vocabulary/plans/batch-get","/api/vocabulary/plans/stats");f.CredentialSeen.Should().BeFalse();
        foreach(var text in f.Bodies) JsonNode.Parse(text)!["planIds"]!.AsArray().Select(id=>id!.GetValue<string>()).Should().Equal(Other.ToString(),Teacher.ToString());
        f.Bodies[0].Should().NotContain("tzOffsetMinutes");JsonNode.Parse(f.Bodies[1])!["tzOffsetMinutes"]!.GetValue<int>().Should().Be(offset);f.Bodies.Should().NotContain(text=>text.Contains("secret"));
        var textOut=await r.Content.ReadAsStringAsync();textOut.Should().NotContain("secret");var rows=JsonNode.Parse(textOut)!["data"]!;rows[0]!["learningProgress"]!.GetValue<double>().Should().Be(1.2);rows[1]!.AsObject().Count.Should().Be(2);
    }
    [Theory] [InlineData("foreign",403)] [InlineData("unknown",503)] [InlineData("duplicate",503)] [InlineData("id",503)] [InlineData("owner",503)] [InlineData("shape",503)]
    public async Task Http_BatchUnsafe_NeverCallsStatsAsync(string scenario,int status)
    {
        using var f=new Factory();var data=Batch();var row=data["plans"]![0]!;
        if(scenario=="foreign") row["studentId"]=Teacher.ToString();if(scenario=="unknown") row["id"]=Teacher.ToString();if(scenario=="duplicate")data["plans"]!.AsArray().Add(row.DeepClone());if(scenario=="id")row["id"]="bad";if(scenario=="owner")row.AsObject().Remove("studentId");if(scenario=="shape")data["plans"]=new JsonObject();
        f.Reply=(_,_)=>Task.FromResult(Response(200,data));using var c=f.Client();using var r=await PostAsync(c);((int)r.StatusCode).Should().Be(status);f.Calls.Should().ContainSingle();
    }
    [Theory] [InlineData("foreign")] [InlineData("unknown")] [InlineData("duplicate")] [InlineData("incomplete")] [InlineData("new-plan")] [InlineData("missing-flag")] [InlineData("missing-count")] [InlineData("null-count")] [InlineData("negative")] [InlineData("overflow")] [InlineData("status")] [InlineData("type")] [InlineData("elapsed-zero")] [InlineData("prior-count")] [InlineData("negative-rate")] [InlineData("shape")] [InlineData("false-success")]
    public async Task Http_StatsUnsafe_Fixed503Async(string scenario)
    {
        using var f=new Factory();var row=Row();var rows=new JsonArray(row);
        if(scenario=="foreign")row["studentId"]=Teacher.ToString();if(scenario=="unknown")row["planId"]=Teacher.ToString();if(scenario=="duplicate")rows.Add(row.DeepClone());if(scenario=="incomplete")rows.Clear();if(scenario=="missing-flag")row.Remove("missing");if(scenario=="missing-count")row.Remove("learnedWords");if(scenario=="null-count")row["totalWords"]=null;if(scenario=="negative")row["learnedWords"]=-1;if(scenario=="overflow")row["totalWords"]=2147483648L;if(scenario=="status")row["status"]="Unknown";if(scenario=="type")row["missing"]="false";if(scenario=="elapsed-zero")row["elapsedDays"]=0;if(scenario=="prior-count")row["previouslyLearnedWords"]=13;if(scenario=="negative-rate")row["learningProgress"]=-1;
        f.Reply=(request,_)=>Task.FromResult(request.RequestUri!.AbsolutePath.EndsWith("batch-get")?Response(200,scenario=="new-plan"?new JsonObject { ["plans"]=new JsonArray() }:Batch()):Response(200,scenario=="shape"?new JsonObject():rows,scenario!="false-success"));using var c=f.Client();using var r=await PostAsync(c);r.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);(await r.Content.ReadAsStringAsync()).Should().NotContain("secret");
    }
    [Theory] [InlineData("Active",false)] [InlineData("Completed",false)] [InlineData("Ended",false)] [InlineData("Active",true)]
    public async Task Http_TrueStatusZeroTotalDeletionRaceAsync(string status,bool missing) {using var f=new Factory();var row=Row();row["status"]=status;row["totalWords"]=0;row["learningProgress"]=0;if(missing)row=new JsonObject { ["planId"]=Other.ToString(),["missing"]=true };f.Reply=(request,_)=>Task.FromResult(Response(200,request.RequestUri!.AbsolutePath.EndsWith("batch-get")?Batch():new JsonArray(row)));using var c=f.Client();using var r=await PostAsync(c);r.StatusCode.Should().Be(HttpStatusCode.OK);var output=JsonNode.Parse(await r.Content.ReadAsStringAsync())!["data"]![0]!;output["missing"]!.GetValue<bool>().Should().Be(missing);if(!missing)output["totalWords"]!.GetValue<int>().Should().Be(0);}
    [Theory] [InlineData("batch-get")] [InlineData("stats")]
    public async Task Http_CancelEachStageAsync(string stage) {using var f=new Factory();var called=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var cancelled=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);f.Reply=async(request,ct)=>{if(!request.RequestUri!.AbsolutePath.EndsWith(stage))return Response(200,Batch());called.SetResult();try{await Task.Delay(Timeout.Infinite,ct);}catch(OperationCanceledException){cancelled.SetResult();throw;}throw new InvalidOperationException();};using var c=f.Client();using var source=new CancellationTokenSource();var pending=PostAsync(c,ct:source.Token);await called.Task.WaitAsync(TimeSpan.FromSeconds(10));source.Cancel();await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>pending);await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(10));f.Calls.Should().HaveCount(stage=="batch-get"?1:2);}
    [Theory]
    [InlineData("batch-get","network",503)] [InlineData("stats","network",503)]
    [InlineData("batch-get","timeout",503)] [InlineData("stats","timeout",503)]
    [InlineData("batch-get","invalid-json",503)] [InlineData("stats","invalid-json",503)]
    [InlineData("batch-get","wrong-http",503)] [InlineData("stats","wrong-http",503)]
    [InlineData("batch-get","false-success",503)] [InlineData("stats","false-success",503)]
    [InlineData("batch-get","400",400)] [InlineData("stats","400",400)]
    [InlineData("batch-get","403",403)] [InlineData("stats","403",403)]
    [InlineData("batch-get","404",404)] [InlineData("stats","404",404)]
    [InlineData("batch-get","503",503)] [InlineData("stats","503",503)]
    [InlineData("batch-get","500",503)] [InlineData("stats","500",503)]
    public async Task Http_EachStageErrorsFixedAsync(string stage,string scenario,int expected)
    {
        using var f=new Factory();f.Reply=(request,_)=>{
            if(!request.RequestUri!.AbsolutePath.EndsWith(stage))return Task.FromResult(Response(200,Batch()));
            if(scenario=="network")throw new HttpRequestException("secret");if(scenario=="timeout")throw new OperationCanceledException("secret");
            if(scenario=="invalid-json")return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("secret-invalid")});
            if(scenario=="wrong-http")return Task.FromResult(Response(201,stage=="batch-get"?Batch():Stats()));
            if(scenario=="false-success")return Task.FromResult(Response(200,stage=="batch-get"?Batch():Stats(),false));
            var status=int.Parse(scenario);var code=status switch{400=>"VOCAB_PLAN_IDS_INVALID",403=>"VOCAB_PLAN_FORBIDDEN",404=>"VOCAB_PLAN_NOT_FOUND",503=>"VOCAB_CATALOG_UNAVAILABLE",_=>"secret"};
            return Task.FromResult(new HttpResponseMessage((HttpStatusCode)status){Content=new StringContent(new JsonObject{["success"]=false,["code"]=code,["message"]="secret"}.ToJsonString())});
        };
        using var c=f.Client();using var r=await PostAsync(c);((int)r.StatusCode).Should().Be(expected);(await r.Content.ReadAsStringAsync()).Should().NotContain("secret");f.Calls.Should().HaveCount(stage=="batch-get"?1:2);
    }
    [Fact]
    public async Task Http_Raw100DuplicatesAcceptAndAllMissingStillRequireAuthorizationAsync()
    {
        using var f=new Factory();f.Reply=(request,_)=>Task.FromResult(Response(200,request.RequestUri!.AbsolutePath.EndsWith("batch-get")?new JsonObject{["plans"]=new JsonArray()}:new JsonArray(new JsonObject{["planId"]=Other.ToString(),["missing"]=true})));
        var input=new JsonObject{["planIds"]=new JsonArray(Enumerable.Repeat(Other.ToString(),100).Select(id=>(JsonNode)JsonValue.Create(id)!).ToArray())}.ToJsonString();using var c=f.Client();using var r=await PostAsync(c,input);r.StatusCode.Should().Be(HttpStatusCode.OK);f.Calls.Should().HaveCount(2);JsonNode.Parse(f.Bodies[1])!["planIds"]!.AsArray().Count.Should().Be(1);
    }
    [Fact]
    public async Task Http_IdentityCancellationPropagatesBeforeBatchAsync()
    {
        using var f=new Factory();var called=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var cancelled=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.Students.Setup(x=>x.FetchAsync(It.IsAny<string>(),It.IsAny<CancellationToken>())).Returns(async(string _,CancellationToken ct)=>{called.SetResult();try{await Task.Delay(Timeout.Infinite,ct);}catch(OperationCanceledException){cancelled.SetResult();throw;}return null!;});
        using var c=f.Client();using var source=new CancellationTokenSource();var pending=PostAsync(c,ct:source.Token);await called.Task.WaitAsync(TimeSpan.FromSeconds(10));source.Cancel();await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>pending);await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(10));f.Calls.Should().BeEmpty();
    }
    private sealed class Factory : WebApplicationFactory<Program>
    {
        public Mock<TeacherDbService> Teachers { get; } = new(Mock.Of<IServiceProvider>(), Mock.Of<ILogger<TeacherDbService>>());
        public Mock<ISubjectResolver> Subjects { get; } = new();
        public Mock<IStudentInfoFetcher> Students { get; } = new();
        public List<string> Calls { get; } = [];
        public List<string> Bodies { get; } = [];
        public bool CredentialSeen { get; private set; }
        public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Reply { get; set; } = (request, _) => Task.FromResult(Response(200, request.RequestUri!.AbsolutePath.EndsWith("batch-get") ? Batch() : Stats()));
        public Factory()
        {
            Teachers.Setup(d => d.IsTeacherByUserId(Teacher.ToString())).Returns(true);
            Subjects.Setup(s => s.GetSubjectIds(It.IsAny<ClaimsPrincipal>())).Returns([3]);
            Students.Setup(s => s.FetchAsync(Teacher.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync([new StudentInfo { Id = Student.ToString(), Name = "Fixture" }]);
        }
        public HttpClient Client(bool loggedIn = true, string? identity = null)
        {
            var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
            if (loggedIn) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(claims: [new Claim("sub", identity ?? Teacher.ToString())])));
            return client;
        }
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            var database = "vocabulary-overview-" + Guid.NewGuid();
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<DbContextOptions<TeacherDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<TeacherDbContext>>(); services.AddDbContext<TeacherDbContext>(o => o.UseInMemoryDatabase(database));
                services.RemoveAll<TeacherDbService>(); services.AddSingleton(Teachers.Object);
                services.RemoveAll<ISubjectResolver>(); services.AddSingleton(Subjects.Object);
                services.RemoveAll<IStudentInfoFetcher>(); services.AddSingleton(Students.Object);
                services.AddHttpClient<VocabularyStatisticsProxyService>().ConfigurePrimaryHttpMessageHandler(() => new Handler(this));
                services.AddAuthentication(BoundaryTestAuthHandler.AuthenticationScheme).AddScheme<AuthenticationSchemeOptions, BoundaryTestAuthHandler>(BoundaryTestAuthHandler.AuthenticationScheme, null);
            });
        }
        private sealed class Handler(Factory factory) : HttpMessageHandler
        {
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            {
                factory.Calls.Add(request.RequestUri!.PathAndQuery);
                factory.CredentialSeen |= request.Headers.Any(h => h.Key.Contains("Authorization", StringComparison.OrdinalIgnoreCase) || h.Key.Contains("App", StringComparison.OrdinalIgnoreCase));
                factory.Bodies.Add(await request.Content!.ReadAsStringAsync(ct));
                return await factory.Reply(request, ct);
            }
        }
    }
}
