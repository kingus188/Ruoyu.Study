using System.Net.Http.Json;
using System.Text.Json;
using Ruoyu.Study.Common.Learning;
using Ruoyu.Study.Student.Domain.Models;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class LearningDayTests
{
    [Theory]
    [InlineData("2026-10-27T15:59:59Z", "2026-10-27")]
    [InlineData("2026-10-27T16:00:00Z", "2026-10-28")]
    [InlineData("2026-10-28T00:00:00+14:00", "2026-10-27")]
    public void BeijingDateUsesTheServerInstant(string instant, string expected) =>
        Assert.Equal(expected, LearningDay.From(DateTimeOffset.Parse(instant)).ToString("yyyy-MM-dd"));

    [Fact]
    public async Task VocabularyTodayIgnoresForgedDeviceDatesAndRollsAtServerBeijingMidnight()
    {
        await using var fixture = await FreeReviewFixture.CreateAsync();
        await fixture.PlanAsync(VocabPlanStatus.Active);
        await fixture.StartHttpAsync();
        fixture.Clock.Now = new DateTimeOffset(2026, 10, 11, 15, 59, 59, TimeSpan.Zero);
        var path = $"/api/vocabulary/students/{fixture.StudentId}/today?localDate=2099-01-01&tzOffsetMinutes=-720";
        var before = await fixture.Client.GetFromJsonAsync<JsonElement>(path);
        Assert.Equal("2026-10-11", before.GetProperty("data").GetProperty("localDate").GetString());
        fixture.Clock.Now = fixture.Clock.Now.AddSeconds(1);
        var after = await fixture.Client.GetFromJsonAsync<JsonElement>(path);
        Assert.Equal("2026-10-12", after.GetProperty("data").GetProperty("localDate").GetString());
    }
}
