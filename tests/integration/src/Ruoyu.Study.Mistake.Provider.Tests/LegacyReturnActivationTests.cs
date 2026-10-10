namespace Ruoyu.Study.Mistake.Service.Tests;

public sealed class LegacyReturnActivationTests
{
    [Theory]
    [InlineData("invalid_switch", "Mistake:LegacyReturns:Enabled must be true or false")]
    [InlineData("student", "Legacy returns require Student")]
    [InlineData("strict", "Legacy returns require Student")]
    [InlineData("resource", "Legacy returns require Student")]
    [InlineData("credentials", "Legacy returns require RS256 Student service credentials and HTTPS")]
    [InlineData("issuer", "IdentityService:Issuer")]
    [InlineData("audience", "IdentityService:Audience")]
    [InlineData("signer", "PrivateKeyPath")]
    [InlineData("service_issuer", "ServiceAuthentication:Issuer")]
    [InlineData("service_audience", "ServiceAuthentication:Audience")]
    [InlineData("service_subject", "ServiceAuthentication:Subject")]
    [InlineData("https", "Legacy returns require RS256 Student service credentials and HTTPS")]
    public async Task ActualHostRejectsUnsafeActivationBeforeDatabaseOrObjectInitializationAsync(string condition,string diagnostic)
    {
        await using var f=await SourceIntakeFixture.CreateAsync();
        var settings=new Dictionary<string,string?>
        {
            ["Mistake__ConfigMode"]="Local",["ConnectionStrings__MistakeLocal"]=f.Connection,
            ["Mistake__LegacyReturns__Enabled"]="true",["Mistake__Student__Enabled"]="true",
            ["IdentityService__MistakeApiStrictAuth"]="true",["IdentityService__MistakeApiResourceAuth"]="true",
            ["IdentityService__Authority"]="https://issuer.invalid",["IdentityService__Issuer"]="https://issuer.invalid",
            ["IdentityService__Audience"]="intake-users",["IdentityService__RequireHttpsMetadata"]="true",
            ["Mistake__Local__Student__Url"]=f.Source.Client!.BaseAddress!.ToString(),
            ["Mistake__Student__ServiceAuthentication__Enabled"]="true",
            ["Mistake__Student__ServiceAuthentication__KeyId"]="fixture",
            ["Mistake__Student__ServiceAuthentication__PrivateKeyPath"]=f.Source.WritePrivateSigningKey()
        };
        switch(condition)
        {
            case "invalid_switch":settings["Mistake__LegacyReturns__Enabled"]="maybe";break;
            case "student":settings["Mistake__Student__Enabled"]="false";break;
            case "strict":settings["IdentityService__MistakeApiStrictAuth"]="false";settings["IdentityService__MistakeApiResourceAuth"]="false";break;
            case "resource":settings["IdentityService__MistakeApiResourceAuth"]="false";break;
            case "credentials":settings["Mistake__Student__ServiceAuthentication__Enabled"]="false";break;
            case "issuer": settings["IdentityService__Issuer"]=""; break;
            case "audience": settings["IdentityService__Audience"]=""; break;
            case "signer": settings["Mistake__Student__ServiceAuthentication__PrivateKeyPath"]=""; break;
            case "service_issuer": settings["Mistake__Student__ServiceAuthentication__Issuer"]=""; break;
            case "service_audience": settings["Mistake__Student__ServiceAuthentication__Audience"]=""; break;
            case "service_subject": settings["Mistake__Student__ServiceAuthentication__Subject"]=""; break;
            case "https":settings["Mistake__Local__Student__Url"]="http://127.0.0.1:1/";settings["Mistake__Student__ServiceAuthentication__AllowInsecureHttp"]="true";break;
        }
        foreach(var arguments in new[]{Array.Empty<string>(),new[]{"--upgrade-empty-db"}})
        {
            var result=await LocalBootstrapPostgresTests.RunHostAsync(arguments,settings);
            Assert.NotEqual(0,result.ExitCode);Assert.Contains(diagnostic,result.Output);
            Assert.DoesNotContain("Database: PostgreSQL",result.Output);Assert.DoesNotContain("OSS: Internal",result.Output);
            Assert.DoesNotContain("Mistake empty database upgrade verified",result.Output);
        }
        Assert.Empty(f.Reads);Assert.Empty(f.SideEffects);
    }
}
