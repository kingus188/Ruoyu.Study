using System.Data.Common;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Claims;
using System.Security.Cryptography;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Ruoyu.Study.MistakeReviewBff.Shared;
using TeacherWebApi.Controllers;
using TeacherWebApi.Database;
using TeacherWebApi.Subjects;
using System.Text.Json.Nodes;
using Lexarbor.Learning.Database;
using Lexarbor.Learning.Database.Repositories;
using Lexarbor.Learning.Domain.Calendar;
using Lexarbor.Learning.Domain.Repositories;
using Lexarbor.Learning.Domain.Services;
using Lexarbor.Learning.Service;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using RosterBenchmark;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using TeacherWebApi.Services;

var admin = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ST05_TEST_DATABASE")
    ?? throw new InvalidOperationException("Provide a loopback PostgreSQL test admin connection in ST05_TEST_DATABASE."));
if (!IPAddress.TryParse(admin.Host, out var ip) || !IPAddress.IsLoopback(ip)) throw new InvalidOperationException("Loopback database required.");
var database = "st05_" + Guid.NewGuid().ToString("N");
await using var maintenance = new NpgsqlConnection(admin.ConnectionString);
await maintenance.OpenAsync();
await using (var create = new NpgsqlCommand($"CREATE DATABASE {database}", maintenance)) await create.ExecuteNonQueryAsync();
try
{
    admin.Database = database;
    await RunAsync(admin.ConnectionString, args.Contains("--baseline"));
}
finally
{
    NpgsqlConnection.ClearAllPools();
    await using var drop = new NpgsqlCommand($"DROP DATABASE {database} WITH (FORCE)", maintenance);
    await drop.ExecuteNonQueryAsync();
}

static async Task RunAsync(string connection, bool baselineOnly)
{
    var builder = WebApplication.CreateBuilder();
    builder.WebHost.UseUrls("http://127.0.0.1:0");
    builder.Logging.ClearProviders();
    builder.Logging.AddSimpleConsole();
    builder.Logging.SetMinimumLevel(LogLevel.Error);
    var config = builder.Configuration;
    var services = builder.Services;
    var counter = new CommandCounter();
    var storage = new LearningStorage(connection, counter);
    var students = Enumerable.Range(0, 30).Select(_ => Guid.NewGuid()).ToArray();
    var teacher = Guid.NewGuid();
    var store = await Seed.CreateAsync(connection, storage, students, teacher);
    var key = new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32));
    services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        options.TokenValidationParameters = new TokenValidationParameters
        {
            IssuerSigningKey = key, ValidIssuer = "roster-benchmark", ValidAudience = "teacher-benchmark",
            ValidateIssuerSigningKey = true
        });
    services.AddAuthorization();
    services.AddControllers().ConfigureApplicationPartManager(parts =>
    {
        parts.ApplicationParts.Clear();
        parts.ApplicationParts.Add(new AssemblyPart(typeof(AdminDailyRosterController).Assembly));
        parts.FeatureProviders.Clear();
        parts.FeatureProviders.Add(new RosterControllerFeature());
    });
    services.AddDbContext<TeacherDbContext>(options => options.UseNpgsql(connection));
    services.AddScoped<TeacherDbService>();
    services.AddScoped<ISubjectResolver, TeacherSubjectResolver>();
    services.AddScoped<TeacherVocabularyAuthorization>();
    services.AddScoped(_ => new LearningDbContext(storage.Options("roster-benchmark")));
    services.AddSingleton<TimeProvider>(new FixedClock());
    services.AddSingleton(LearningCalendar.Default);
    services.AddOptions();
    services.AddScoped<IMemoryCardRepository, MemoryCardRepository>();
    services.AddScoped<IMemoryReviewLogRepository, MemoryReviewLogRepository>();
    services.AddScoped<IUnitOfWork, UnitOfWork>();
    services.AddScoped<VocabularyMemoryService>();
    services.AddScoped<IVocabularyOverviewRepository, VocabularyOverviewRepository>();
    services.AddScoped<IVocabularyCheckInRepository>(sp => sp.GetRequiredService<VocabularyCheckInRepository>());
    services.AddScoped<IVocabularyPlanStatsRepository, VocabularyPlanStatsRepository>();
    services.AddScoped<IVocabularyErrorProneRepository, VocabularyErrorProneRepository>();
    services.AddScoped<VocabularyOverviewService>();
    services.AddScoped<VocabularyRosterRepository>();
    services.AddScoped<VocabularyCheckInRepository>();
    services.AddScoped<VocabularyCheckInService>();
    services.AddScoped<VocabularyPlanStatsService>();
    services.AddScoped<VocabularyErrorProneService>();
    services.AddSingleton<IVocabularyScopeEntryReader, FixtureBook>();
    Uri? gatewayEndpoint = null;
    int studentCalls = 0, providerCalls = 0;
    services.AddStudentHttpClient("http://localhost");
    services.AddHttpClient<IStudentHttpClient, StudentHttpClient>(client => client.BaseAddress = new Uri(config["Lexarbor:BaseUrl"]!));
    services.AddScoped<IStudentInfoFetcher, StudentInfoFetcher>();
    services.AddScoped<ListeningCalendarProxy>();
    services.AddSingleton<StudentStatisticsBudget>();
    services.AddTransient<StudentStatisticsHandler>();
    services.AddHttpClient<VocabularyStatisticsProxyService>(client => client.BaseAddress = gatewayEndpoint!)
        .AddHttpMessageHandler(() => new GatewayCounter(() => Interlocked.Increment(ref studentCalls)))
        .AddHttpMessageHandler<StudentStatisticsHandler>();
    services.AddScoped<DailyRosterService>();
    await using var app = builder.Build();
    var classSize = 4;
    app.Use(async (ctx, next) =>
    {
        if (ctx.Request.Path.StartsWithSegments("/learning/v1"))
        {
            Interlocked.Increment(ref providerCalls);
            ctx.Response.Headers["X-Learning-Store"] = store.ToString();
        }
        else if (!ctx.Request.Path.StartsWithSegments("/api/admin"))
            Interlocked.Increment(ref studentCalls);
        await next();
    });
    app.MapGet("/api/accounts/{id:guid}/students", (Guid id) =>
        new { success = true, data = new { students = students.Take(id == teacher ? classSize : 0).Select(student => new { id = student }) } });
    app.UseAuthentication();
    app.UseAuthorization();
    app.MapControllers();
    var provider = app.MapGroup("/learning/v1");
    provider.MapVocabularyOverview();
    provider.MapVocabularyRoster();
    provider.MapVocabularyCheckIn();
    provider.MapVocabularyErrorProne();
    provider.MapVocabularyPlanStats();
    await app.StartAsync();
    config["Lexarbor:BaseUrl"] = app.Urls.Single();
    var gatewayAssembly = Environment.GetEnvironmentVariable("STUDIA_ROSTER_GATEWAY_DLL")
        ?? throw new InvalidOperationException("Set STUDIA_ROSTER_GATEWAY_DLL to Studia's built RosterGateway.dll.");
    var start = new ProcessStartInfo("dotnet")
    {
        UseShellExecute = false, CreateNoWindow = true,
        RedirectStandardInput = true, RedirectStandardOutput = true
    };
    start.ArgumentList.Add(gatewayAssembly);
    start.Environment["ConnectionStrings__Benchmark"] = connection;
    start.Environment["Lexarbor__BaseUrl"] = app.Urls.Single();
    start.Environment["Lexarbor__AllowInsecureHttp"] = "true";
    start.Environment["Lexarbor__Learning__ApiKey"] = "synthetic-benchmark";
    using var gateway = Process.Start(start) ?? throw new InvalidOperationException("Cannot launch Studia benchmark participant.");
    // The child stops on stdin EOF, including when the benchmark exits on an exception.
    using var gatewayInput = gateway.StandardInput;
    var address = await gateway.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(30));
    gatewayEndpoint = new Uri(address ?? throw new InvalidOperationException("Studia benchmark participant exited during startup."));
    using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

    var jwt = new JwtSecurityToken("roster-benchmark", "teacher-benchmark",
        [new Claim("sub", teacher.ToString())], expires: DateTime.UtcNow.AddHours(1),
        signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(jwt));

    const int trials = 50;
    const int warmups = 4;
    foreach (var size in new[] { 4, 30 })
    {
        classSize = size;
        JsonNode? reference = null;
        var measurements = new Dictionary<bool, List<double>>();
        foreach (var batch in new[] { false, true }) measurements[batch] = [];
        for (var iteration = -warmups; iteration < trials; iteration++)
        {
            foreach (var batch in baselineOnly ? new[] { false } : new[] { iteration % 2 == 0, iteration % 2 != 0 })
            {
                config["Teacher:Statistics:BatchVocabularyRoster"] = batch.ToString();
                studentCalls = providerCalls = counter.Count = 0;
                var timer = Stopwatch.StartNew();
                var bytes = await client.GetByteArrayAsync("/api/admin/vocabulary/roster");
                timer.Stop();
                var result = JsonNode.Parse(bytes)!;
                var rows = result["data"]!["students"]!.AsArray();
                if (rows.Count != size || rows.Any(r => !(bool)r!["available"]! || r["errorProne"] is null || r["checkIns"] is null || (r["plan"] is null) != (r["progress"] is null)))
                    throw new InvalidOperationException($"Incomplete roster: {rows.Count} rows, first={rows.FirstOrDefault()}");
                var expectedProviderCalls = batch ? 1 : 3 * size + 1;
                if (providerCalls != expectedProviderCalls || studentCalls != expectedProviderCalls + 1)
                    throw new InvalidOperationException($"Unexpected fan-out: {studentCalls} Student, {providerCalls} Lexarbor.");
                if (rows.Any(row => row!["errorProne"]!["total"]!.GetValue<int>() != 2)
                    || rows.Count(row => row!["progress"] is not null) != size - size / 5)
                    throw new InvalidOperationException("Seeded error counts or plan coverage differ.");
                var first = rows[0]!;
                if (first["vocabularySize"]!.GetValue<int>() != 11 || first["dueReviews"]!.GetValue<int>() != 15
                    || first["progress"]!["learnedWords"]!.GetValue<int>() != 31
                    || first["checkIns"]!["totalCheckInDays"]!.GetValue<int>() != 2)
                    throw new InvalidOperationException("The first student's seeded counts or check-in history differ.");
                reference ??= result;
                if (!JsonNode.DeepEquals(reference, result)) throw new InvalidOperationException("Roster fields differ.");
                if (iteration >= 0) measurements[batch].Add(timer.Elapsed.TotalMilliseconds);
                if (iteration == trials - 1) Console.WriteLine($"students={size} batch={batch} studentHttp={studentCalls} lexarborHttp={providerCalls} learnerDbReads={counter.Count}");
            }
        }
        foreach (var (mode, times) in measurements.Where(p => p.Value.Count > 0))
        {
            times.Sort();
            Console.WriteLine($"students={size} batch={mode} n={times.Count} p50={times[(int)Math.Ceiling(times.Count * .50) - 1]:F2}ms p95={times[(int)Math.Ceiling(times.Count * .95) - 1]:F2}ms");
        }
    }
}

internal sealed class GatewayCounter(Action count) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        count();
        return base.SendAsync(request, ct);
    }
}

internal sealed class RosterControllerFeature : ControllerFeatureProvider
{
    protected override bool IsController(TypeInfo typeInfo) => typeInfo.AsType() == typeof(AdminDailyRosterController);
}

internal sealed class FixedClock : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => new(2026, 11, 29, 4, 0, 0, TimeSpan.Zero);
}

internal sealed class CommandCounter : DbCommandInterceptor
{
    public int Count;
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
        CommandEventData data, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
    {
        Interlocked.Increment(ref Count);
        return ValueTask.FromResult(result);
    }
}
