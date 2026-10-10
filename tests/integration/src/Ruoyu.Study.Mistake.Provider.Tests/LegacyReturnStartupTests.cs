using System.Net;
using System.Net.Sockets;

namespace Ruoyu.Study.Mistake.Service.Tests;

public sealed class LegacyReturnStartupTests
{
    [Theory]
    [InlineData("maybe", "Mistake:LegacyReturns:Enabled must be true or false")]
    [InlineData("true", "Legacy returns are not available in this version")]
    [InlineData("TRUE", "Legacy returns are not available in this version")]
    public async Task ActualHostRejectsActivationBeforeDatabaseOrObjectInitializationAsync(string flag,string diagnostic)
    {
        var settings=new Dictionary<string,string?>
        {
            ["Mistake__ConfigMode"]="Local",["ConnectionStrings__MistakeLocal"]="invalid",
            ["Mistake__LegacyReturns__Enabled"]=flag,["Mistake__Student__Enabled"]="false"
        };
        foreach(var arguments in new[]{Array.Empty<string>(),new[]{"--upgrade-empty-db"}})
        {
            var result=await LocalBootstrapPostgresTests.RunHostAsync(arguments,settings,includeLocalOss:false);
            Assert.NotEqual(0,result.ExitCode);Assert.Contains(diagnostic,result.Output);
            Assert.DoesNotContain("Database: PostgreSQL",result.Output);Assert.DoesNotContain("OSS: Internal",result.Output);
            Assert.DoesNotContain("Local mode requires ConnectionStrings",result.Output);
        }
    }

    [Theory]
    [InlineData(null)][InlineData("false")]
    public async Task ActualHostDefaultAndFalseStartWithoutReturnWorkerAsync(string? flag)
    {
        await using var f=await SourceIntakeFixture.CreateAsync();
        using var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();var port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
        var settings=new Dictionary<string,string?>
        {
            ["Mistake__ConfigMode"]="Local",["ConnectionStrings__MistakeLocal"]=f.Connection,
            ["Mistake__Http__Port"]=port.ToString(),["Mistake__LegacyReturns__Enabled"]=flag,["Mistake__Student__Enabled"]="false",
            ["UploadPollingWorker__Enabled"]="false"
        };
        var result=await LocalBootstrapPostgresTests.RunHostAsync([],settings,waitForStartup:true);
        Assert.Contains("Mistake database schema verified at target version 12",result.Output);
        Assert.Contains($"Endpoint: HTTP={port}",result.Output);
        Assert.DoesNotContain("LegacyReturnWorker",result.Output);
        Assert.Null(typeof(Ruoyu.Study.Mistake.Host.Services.Intake.DisabledLegacyReturnService).Assembly.GetType("Ruoyu.Study.Mistake.Host.Services.Intake.LegacyReturnService"));
        Assert.Null(typeof(Ruoyu.Study.Mistake.Host.Services.Intake.DisabledLegacyReturnService).Assembly.GetType("Ruoyu.Study.Mistake.Host.Services.Intake.LegacyReturnWorker"));
    }
}
