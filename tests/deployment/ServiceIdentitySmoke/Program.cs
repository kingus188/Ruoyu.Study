using System.Net;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Mistake.Host;
using Ruoyu.Study.Mistake.StudentClient;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Service;

namespace Ruoyu.Study.Deployment.ServiceIdentitySmoke;

public static class Program
{
    private const string StudentId = "11111111-1111-1111-1111-111111111111";
    private const string AccountId = "22222222-2222-2222-2222-222222222222";
    private const string RecordId = "33333333-3333-3333-3333-333333333333";
    public static async Task Main(string[] args)
    {
        var database = Environment.GetEnvironmentVariable("SMOKE_DATABASE")!;
        if (!database.StartsWith("service_identity_smoke_", StringComparison.Ordinal) || !database.All(character => char.IsAsciiLetterOrDigit(character) || character == '_'))
            throw new InvalidOperationException("Only a disposable smoke database is permitted.");
        var admin = Environment.GetEnvironmentVariable("STUDENT_SCAN_TEST_CONNECTION") ?? throw new InvalidOperationException("Dedicated PostgreSQL admin connection is required.");
        var connection = new NpgsqlConnectionStringBuilder(admin) { Database = database }.ConnectionString;
        if (args[0] is "create" or "drop")
        {
            NpgsqlConnection.ClearAllPools();
            await using var db = new NpgsqlConnection(admin); await db.OpenAsync();
            await using var command = new NpgsqlCommand(args[0] == "create" ? $"CREATE DATABASE \"{database}\"" : $"DROP DATABASE \"{database}\" WITH (FORCE)", db);
            await command.ExecuteNonQueryAsync(); return;
        }
        if (args[0] == "serve")
        {
            var builder = WebApplication.CreateBuilder(); builder.Logging.ClearProviders();
            builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, int.Parse(Environment.GetEnvironmentVariable("SMOKE_PORT")!), listen => listen.UseHttps(Environment.GetEnvironmentVariable("SMOKE_PFX")!, "")));
            builder.Services.AddMistakeIntegrationAuthentication(builder.Configuration);
            builder.Services.AddDbContext<StudentDbContext>(options => options.UseNpgsql(connection));
            builder.Services.AddSingleton<IOssService>(new LocalFileOssService(Environment.GetEnvironmentVariable("SMOKE_OSS")!));
            builder.Services.AddScoped<IStudentProfileRepository, StudentProfileRepository>();
            builder.Services.AddScoped<IStudentUserMappingRepository, StudentUserMappingRepository>();
            builder.Services.AddScoped<IStudentOpenSubjectRepository, StudentOpenSubjectRepository>();
            builder.Services.AddScoped<IImageUploadRecordRepository, ImageUploadRecordRepository>();
            builder.Services.AddScoped<IImageFingerprintRepository, ImageFingerprintRepository>();
            builder.Services.AddScoped<IUploadRecordRemovalTombstoneRepository, UploadRecordRemovalTombstoneRepository>();
            builder.Services.AddScoped<IReturnedRecordOperationRepository, ReturnedRecordOperationRepository>();
            builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
            builder.Services.AddScoped<StudentProfileDomainService>(); builder.Services.AddScoped<StudentUserMappingDomainService>();
            builder.Services.AddScoped<StudentOpenSubjectDomainService>(); builder.Services.AddScoped<ImageUploadDomainService>();
            builder.Services.AddScoped<ProcessingUploadScanService>(); builder.Services.AddSingleton<IUploadAnalysisQueue, UploadAnalysisQueue>();
            await using var app = builder.Build();
            await using (var scope = app.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<StudentDbContext>(); await db.Database.MigrateAsync();
                if (!await db.StudentProfiles.AnyAsync())
                {
                    db.StudentProfiles.Add(new StudentProfileEntity { Id = Guid.Parse(StudentId), Name = "Smoke learner", Grade = 1 });
                    db.StudentUserMappings.Add(new StudentUserMappingEntity { StudentId = Guid.Parse(StudentId), UserId = AccountId });
                    db.ImageUploadRecords.Add(new ImageUploadRecordEntity { Id = Guid.Parse(RecordId), StudentId = StudentId, Status = (int)UploadStatus.Processing, ImagePaths = "[{\"path\":\"uploads/source.jpg\",\"type\":\"mistake\"}]", ImageRotations = "[]", CreatedAt = DateTimeOffset.UtcNow, Version = 0 });
                    await db.SaveChangesAsync();
                }
            }
            app.UseAuthentication(); app.UseAuthorization(); app.MapStudentHttpEndpoints(); app.MapImageUploadHttpEndpoints();
            app.MapGet("/health", () => Results.Ok()); await app.RunAsync(); return;
        }
        var url = Environment.GetEnvironmentVariable("SMOKE_URL")!;
        var configuration = new ConfigurationBuilder().AddEnvironmentVariables().Build();
        using var handler = new StudentServiceTokenHandler(StudentServiceAuthenticationOptions.Read(configuration, url)) { InnerHandler = new HttpClientHandler() };
        using var http = new HttpClient(handler) { BaseAddress = new Uri(url) };
        // HttpClientHandler uses the platform CA bundle. No validation callback or insecure TLS option exists here.
        if (args[0] is "allow" or "reject")
        {
            using var response = await http.GetAsync("/api/uploads/processing/scan?pageSize=10");
            Require(response.StatusCode == (args[0] == "allow" ? HttpStatusCode.OK : HttpStatusCode.Unauthorized), "Rotation or strictness status mismatch."); return;
        }
        var client = new StudentHttpClient(http, Microsoft.Extensions.Logging.Abstractions.NullLogger<StudentHttpClient>.Instance);
        var scan = await client.ScanProcessingUploadRecordsAsync(null, 10); Require(scan.Items is not null, "Scan failed.");
        Require((await client.GetStudentsByIdentityAccountIdStrictAsync(AccountId)).Students.Single().Id == StudentId, "Account mapping changed.");
        var entries = new List<ImageEntryDto> { new() { Path = "uploads/returned.jpg", Type = "mistake" } };
        var created = await client.CreateReturnedRecordAsync(StudentId, entries, "Smoke", "Smoke", "mistake-return:smoke");
        var replay = await client.CreateReturnedRecordAsync(StudentId, entries, "Smoke", "Smoke", "mistake-return:smoke");
        Require(created.Status == CreateReturnedRecordStatus.Succeeded && replay.Replayed, "Returned callback replay changed.");
        var conflict = await client.CreateReturnedRecordAsync(StudentId, [new() { Path = "uploads/other.jpg", Type = "mistake" }], "Smoke", "Smoke", "mistake-return:smoke");
        Require(conflict.Status == CreateReturnedRecordStatus.PayloadConflict, "Returned conflict changed.");
        using var readback = await http.GetAsync("/api/uploads/returned/mistake-return:smoke"); Require(readback.StatusCode == HttpStatusCode.OK, "Readback changed.");
        using var missing = await http.GetAsync("/api/uploads/returned/missing-operation"); Require(missing.StatusCode == HttpStatusCode.NotFound, "Missing readback changed.");
        var removal = await client.RemoveProcessedImagesAsync(RecordId, ["uploads/source.jpg"]);
        var tombstone = await client.RemoveProcessedImagesAsync(RecordId, ["uploads/source.jpg"]);
        Require(removal.Success && removal.RecordDeleted && tombstone.Success && tombstone.RecordDeleted, "Removal tombstone changed.");
        Require((await client.RemoveProcessedImagesAsync(Guid.NewGuid().ToString(), ["uploads/unknown.jpg"])).ErrorKind == "unknown_record", "Unknown record changed.");
        await using var verify = new StudentDbContext(new DbContextOptionsBuilder<StudentDbContext>().UseNpgsql(connection).Options);
        Require(await verify.ReturnedRecordOperations.CountAsync() == 1 && await verify.UploadRecordRemovalTombstones.CountAsync() == 1, "Idempotent database state changed.");
        Console.WriteLine("PASS: real TLS signer/provider, scan, accounts, returned replay/conflict/readback, removal tombstone/unknown and PostgreSQL state.");
    }
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
