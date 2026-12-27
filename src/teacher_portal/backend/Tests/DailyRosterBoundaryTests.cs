using System.Net;
using System.Security.Claims;
using System.Text.Json.Nodes;
using FluentAssertions;
using Moq;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Xunit;

namespace TeacherWebApi.Tests;

/// <summary>Class rosters on the Daily page and the teacher-side check-in calendar.</summary>
public sealed partial class VocabularyOverviewBoundaryTests
{
    private static readonly Guid Second = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid SecondPlan = Guid.Parse("55555555-5555-5555-5555-555555555555");

    private static JsonObject CheckIns(Guid student, string from, int count, string today = "2026-10-11") => new()
    {
        ["studentId"] = student.ToString(),
        ["today"] = today,
        ["firstPlanDate"] = "2026-10-01",
        ["totalCheckInDays"] = 6,
        ["currentStreak"] = 2,
        ["days"] = new JsonArray(Enumerable.Range(0, count).Select(i => (JsonNode?)new JsonObject
        {
            ["date"] = DateOnly.Parse(from).AddDays(i).ToString("yyyy-MM-dd"),
            ["state"] = i == count - 1 ? "pending" : i % 3 == 0 ? "missed" : "checkedIn",
            ["photo"] = "secret-photo",
        }).ToArray()),
    };
    private static JsonObject ErrorPage(Guid student, int count) => new()
    {
        ["studentId"] = student.ToString(),
        ["requestNow"] = "2026-10-11T00:00:00Z",
        ["windowStart"] = "2026-09-11T00:00:00Z",
        ["windowEnd"] = "2026-10-11T00:00:00Z",
        ["page"] = 1,
        ["size"] = 1,
        ["total"] = count,
        ["thresholds"] = new JsonObject { ["windowDays"] = 30, ["minimumAttempts"] = 3, ["errorRateThreshold"] = 0.5, ["minimumForgetCount"] = 2 },
        ["stateCoverageStart"] = null, ["answerCoverageStart"] = null, ["knownStateLogCount"] = 0, ["unknownStateLogCount"] = 0, ["historyInsufficient"] = false,
        ["items"] = new JsonArray(Enumerable.Range(0, Math.Min(count, 1)).Select(i => (JsonNode?)new JsonObject
        {
            ["wordKey"] = $"word-{i}", ["meaningKey"] = $"meaning-{i}", ["word"] = $"word{i}", ["meaning"] = $"n. 词义{i}",
            ["snapshotIncomplete"] = false, ["attemptCount"] = 4, ["errorCount"] = 3, ["errorRate"] = 0.75, ["lastAnsweredAt"] = "2026-10-10T00:00:00Z",
            ["recordedForgetCount"] = 1, ["forgetCount"] = 1,
            ["stateCoverageStart"] = null, ["answerCoverageStart"] = null, ["knownStateLogCount"] = 0, ["unknownStateLogCount"] = 0, ["historyInsufficient"] = false,
            ["englishToChinese"] = new JsonObject { ["attempts"] = 2, ["errors"] = 1, ["correctRate"] = 0.5 },
            ["chineseToEnglish"] = new JsonObject { ["attempts"] = 2, ["errors"] = 2, ["correctRate"] = 0.0 },
            ["reasons"] = new JsonArray("high-error-rate"),
            ["correctOptionId"] = "secret-answer",
        }).ToArray()),
    };
    private static JsonObject Stats(Guid plan, Guid student) => new()
    {
        ["planId"] = plan.ToString(), ["missing"] = false, ["studentId"] = student.ToString(), ["status"] = "Active",
        ["totalWords"] = 10, ["learnedWords"] = 4, ["learningProgress"] = 0.4, ["checkInDays"] = 6, ["elapsedDays"] = 10,
        ["checkInRate"] = 0.6, ["previouslyLearnedWords"] = 1, ["sql"] = "secret-sql",
    };
    private static JsonObject ListeningMonth(Guid student, string month, string today, long? goalMs = 900000)
    {
        var result = ListeningMonthWithoutGoal(student, month, today);
        if (goalMs is not null) result["goalMs"] = goalMs;
        return result;
    }
    private static JsonObject ListeningMonthWithoutGoal(Guid student, string month, string today) => new()
    {
        ["studentId"] = student.ToString(),
        ["today"] = today,
        ["trackingFrom"] = "2026-09-01",
        ["month"] = month,
        ["days"] = new JsonArray(Enumerable.Range(1, DateTime.DaysInMonth(int.Parse(month[..4]), int.Parse(month[5..]))).Select(day =>
        {
            var date = $"{month}-{day:00}";
            var future = string.CompareOrdinal(date, today) > 0;
            return (JsonNode?)new JsonObject
            {
                ["date"] = date, ["listenedMs"] = future ? null : day % 2 == 0 ? 720000 : 0,
                ["completed"] = !future && day % 2 == 0, ["state"] = future ? "future" : day % 2 == 0 ? "checkedIn" : "missed", ["secret"] = "hidden",
            };
        }).ToArray()),
    };

    /// <summary>Two managed students; the second has a plan of its own, the first uses <see cref="Plan"/>.</summary>
    private static Factory RosterFactory(Func<string, HttpResponseMessage?>? overrideReply = null)
    {
        var factory = new Factory();
        factory.Students.Setup(s => s.FetchAsync(Teacher.ToString(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new StudentInfo { Id = Student.ToString(), Name = "A" }, new StudentInfo { Id = Second.ToString(), Name = "B" }]);
        factory.Reply = (request, _) =>
        {
            var path = request.RequestUri!.PathAndQuery;
            if (overrideReply?.Invoke(path) is { } replaced) return Task.FromResult(replaced);
            var student = path.Contains(Second.ToString()) ? Second : Student;
            if (path.Contains("/overview?"))
            {
                var overview = Overview();
                overview["studentId"] = student.ToString();
                if (student == Second) { var plan = Plan(); plan["id"] = SecondPlan.ToString(); plan["studentId"] = Second.ToString(); overview["plan"] = plan; }
                return Task.FromResult(Response(200, overview));
            }
            if (path.Contains("/check-ins?")) return Task.FromResult(Response(200, CheckIns(student, "2026-10-04", 8)));
            if (path.Contains("/error-prone?")) return Task.FromResult(Response(200, ErrorPage(student, student == Second ? 2 : 1)));
            if (path.EndsWith("/plans/stats")) return Task.FromResult(Response(200, new JsonArray(Stats(Other, Student), Stats(SecondPlan, Second))));
            return Task.FromResult(ErrorResponse(500, "UNEXPECTED"));
        };
        return factory;
    }

    [Theory]
    [InlineData("/api/admin/vocabulary/roster", "anonymous", 401)]
    [InlineData("/api/admin/vocabulary/roster", "non-teacher", 403)]
    [InlineData("/api/admin/vocabulary/roster", "no-english", 403)]
    [InlineData("/api/admin/vocabulary/roster", "invalid-identity", 403)]
    [InlineData("/api/admin/vocabulary/roster", "teacher-failure", 503)]
    [InlineData("/api/admin/vocabulary/roster", "student-failure", 503)]
    [InlineData("/api/admin/textbook-audio/roster", "anonymous", 401)]
    [InlineData("/api/admin/textbook-audio/roster", "no-english", 403)]
    [InlineData("/api/admin/textbook-audio/roster", "teacher-failure", 503)]
    public async Task Roster_DeniedOrIdentityFailure_NeverCallsStudentAsync(string path, string scenario, int status)
    {
        using var factory = RosterFactory();
        factory.BatchRoster = true;
        if (scenario == "non-teacher") factory.Teachers.Setup(d => d.IsTeacherByUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        if (scenario == "no-english") factory.Subjects.Setup(s => s.GetSubjectIdsAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>())).ReturnsAsync([1]);
        if (scenario == "teacher-failure") factory.Teachers.Setup(d => d.IsTeacherByUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("secret"));
        if (scenario == "student-failure") factory.Students.Setup(s => s.FetchAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("secret"));
        using var client = factory.Client(scenario != "anonymous", scenario == "invalid-identity" ? "invalid" : null);
        using var response = await client.GetAsync(path);
        ((int)response.StatusCode).Should().Be(status);
        factory.Calls.Should().BeEmpty();
        (await response.Content.ReadAsStringAsync()).Should().NotContain("secret");
    }

    private static JsonObject BatchRow(Guid student) => new()
    {
        ["studentId"] = student.ToString(), ["localDate"] = "2026-10-11", ["tzOffsetMinutes"] = 480,
        ["vocabularySize"] = 11, ["dueReviews"] = 1, ["errorProneTotal"] = 3,
        ["checkIns"] = CheckIns(student, "2026-10-04", 8), ["plan"] = null, ["progress"] = null,
    };

    [Theory]
    [InlineData("foreign progress")]
    [InlineData("missing row")]
    [InlineData("unavailable")]
    public async Task BatchRosterInvalidChunkPreservesAvailableIndividualFieldsAsync(string scenario)
    {
        var row = BatchRow(Student);
        row["plan"] = Plan();
        row["progress"] = Stats(Other, Second);
        using var factory = RosterFactory(path =>
        {
            if (path.EndsWith("/roster/summary"))
                return scenario switch
                {
                    "foreign progress" => Response(200, new JsonArray(row, BatchRow(Second))),
                    "missing row" => Response(200, new JsonArray(BatchRow(Student))),
                    _ => ErrorResponse(503, "VOCAB_STATISTICS_UNAVAILABLE")
                };
            if (path.EndsWith("/plans/stats")) return Response(200, new JsonArray(Stats(Other, Student)));
            return path.Contains($"{Second}/overview") ? ErrorResponse(503, "VOCAB_STATISTICS_UNAVAILABLE") : null;
        });
        factory.BatchRoster = true;
        using var client = factory.Client();
        var result = JsonNode.Parse(await client.GetStringAsync("/api/admin/vocabulary/roster"))!["data"]!;
        var rows = result["students"]!.AsArray();
        Assert.Equal(1, result["unavailableCount"]!.GetValue<int>());
        Assert.Equal(3, rows[0]!["vocabularySize"]!.GetValue<int>());
        Assert.Equal(4, rows[0]!["progress"]!["learnedWords"]!.GetValue<int>());
        Assert.False(rows[1]!["available"]!.GetValue<bool>());
        Assert.Null(rows[1]!["errorProne"]);
        Assert.NotNull(rows[1]!["checkIns"]);
        Assert.DoesNotContain("secret", result.ToJsonString());
        Assert.Equal("/api/vocabulary/roster/summary", factory.Calls.First());
    }

    [Fact]
    public async Task BatchRosterSplitsAuthorizedIdsInOrderAndRetriesOnlyFailedChunkAsync()
    {
        var ids = Enumerable.Range(0, 100).Select(_ => Guid.NewGuid()).Append(Second).ToArray();
        using var factory = RosterFactory(path => path.EndsWith("/plans/stats") ? Response(200, new JsonArray(Stats(SecondPlan, Second))) : null);
        factory.BatchRoster = true;
        factory.Students.Setup(s => s.FetchAsync(Teacher.ToString(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ids.Select(id => new StudentInfo { Id = id.ToString() }).ToList());
        var legacy = factory.Reply;
        var chunks = new List<Guid[]>();
        factory.Reply = async (request, ct) =>
        {
            if (!request.RequestUri!.AbsolutePath.EndsWith("/roster/summary")) return await legacy(request, ct);
            var batch = JsonNode.Parse(await request.Content!.ReadAsStringAsync(ct))!["studentIds"]!.AsArray()
                .Select(id => Guid.Parse(id!.GetValue<string>())).ToArray();
            chunks.Add(batch);
            return batch.Length == 1 ? ErrorResponse(503, "VOCAB_SERVICE_UNAVAILABLE")
                : Response(200, new JsonArray(batch.Select(id => (JsonNode)BatchRow(id)).ToArray()));
        };
        using var client = factory.Client();
        var result = JsonNode.Parse(await client.GetStringAsync("/api/admin/vocabulary/roster?studentId=" + Other))!["data"]!;
        Assert.Equal(ids, chunks.SelectMany(chunk => chunk).ToArray());
        Assert.Equal(new[] { 100, 1 }, chunks.Select(chunk => chunk.Length).ToArray());
        var rows = result["students"]!.AsArray();
        Assert.Equal(ids, rows.Select(row => Guid.Parse(row!["studentId"]!.GetValue<string>())).ToArray());
        Assert.All(rows.Take(100), row => Assert.Equal(11, row!["vocabularySize"]!.GetValue<int>()));
        Assert.Equal(3, rows.Last()!["vocabularySize"]!.GetValue<int>());
        Assert.DoesNotContain("secret", result.ToJsonString());
        Assert.Equal(6, factory.Calls.Count);
        Assert.False(factory.CredentialSeen);
    }

    [Fact]
    public async Task VocabularyRoster_ReadsEveryManagedStudentAndWhitelistsAsync()
    {
        using var factory = RosterFactory();
        using var client = factory.Client();
        using var response = await client.GetAsync("/api/admin/vocabulary/roster?studentId=" + Other);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        factory.CredentialSeen.Should().BeFalse();
        factory.Calls.Should().BeEquivalentTo(
            $"/api/vocabulary/students/{Student}/overview?tzOffsetMinutes=480",
            $"/api/vocabulary/students/{Student}/check-ins?from=2026-10-04&to=2026-10-11&tzOffsetMinutes=480",
            $"/api/vocabulary/students/{Student}/error-prone?page=1&size=1",
            $"/api/vocabulary/students/{Second}/overview?tzOffsetMinutes=480",
            $"/api/vocabulary/students/{Second}/check-ins?from=2026-10-04&to=2026-10-11&tzOffsetMinutes=480",
            $"/api/vocabulary/students/{Second}/error-prone?page=1&size=1",
            "/api/vocabulary/plans/stats");
        factory.Calls.Last().Should().Be("/api/vocabulary/plans/stats", "statistics wait for every plan and are read in one batch");
        var text = await response.Content.ReadAsStringAsync();
        text.Should().NotContain("secret");
        var rows = JsonNode.Parse(text)!["data"]!["students"]!.AsArray();
        rows.Select(row => row!["studentId"]!.GetValue<string>()).Should().Equal(Student.ToString(), Second.ToString());
        var first = rows[0]!;
        first["available"]!.GetValue<bool>().Should().BeTrue();
        first["localDate"]!.GetValue<string>().Should().Be("2026-10-11");
        first["vocabularySize"]!.GetValue<int>().Should().Be(3);
        first["dueReviews"]!.GetValue<int>().Should().Be(4);
        first["plan"]!["id"]!.GetValue<string>().Should().Be(Other.ToString());
        first["checkIns"]!["currentStreak"]!.GetValue<int>().Should().Be(2);
        first["checkIns"]!["days"]!.AsArray().Should().HaveCount(8);
        first["errorProne"]!["total"]!.GetValue<int>().Should().Be(1);
        first["errorProne"]!.AsObject().Select(pair => pair.Key).Should().Equal("total");
        rows[1]!["errorProne"]!["total"]!.GetValue<int>().Should().Be(2);
        first["progress"]!["learnedWords"]!.GetValue<int>().Should().Be(4);
        rows[1]!["progress"]!["learningProgress"]!.GetValue<double>().Should().Be(0.4);
    }

    [Fact]
    public async Task VocabularyRoster_EmptyClass_IsEmptyWithoutStudentCallsAsync()
    {
        using var factory = RosterFactory();
        factory.Students.Setup(s => s.FetchAsync(Teacher.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        using var client = factory.Client();
        using var response = await client.GetAsync("/api/admin/vocabulary/roster");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!["students"]!.AsArray().Should().BeEmpty();
        factory.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task VocabularyRoster_OverviewFailure_MarksOnlyThatStudentUnavailableAsync()
    {
        using var factory = RosterFactory(path => path.Contains($"{Second}/overview") ? ErrorResponse(500, "BOOM") : null);
        using var client = factory.Client();
        using var response = await client.GetAsync("/api/admin/vocabulary/roster");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var rows = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!["students"]!.AsArray();
        rows[1]!["checkIns"]!["days"]!.AsArray().Should().HaveCount(8);
        rows[1]!["vocabularySize"].Should().BeNull();
        rows[1]!["available"]!.GetValue<bool>().Should().BeFalse();
        rows[0]!["available"]!.GetValue<bool>().Should().BeTrue();
        factory.Calls.Should().Contain(call => call.Contains($"{Second}/check-ins"));
        factory.Calls.Should().NotContain(call => call.Contains($"{Second}/error-prone"));
    }

    /// <summary>The roster's first student, with the overview reply replaced.</summary>
    private static async Task<JsonNode> FirstRowWithOverviewAsync(JsonObject overview)
    {
        using var factory = RosterFactory(path => path.Contains($"{Student}/overview") ? Response(200, overview) : null);
        using var client = factory.Client();
        using var response = await client.GetAsync("/api/admin/vocabulary/roster");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var text = await response.Content.ReadAsStringAsync();
        text.Should().NotContain("secret");
        return JsonNode.Parse(text)!["data"]!["students"]![0]!;
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("plan-owner")]
    [InlineData("negative-count")]
    [InlineData("missing-stage")]
    [InlineData("invalid-date")]
    [InlineData("invalid-enum")]
    [InlineData("finished-active")]
    [InlineData("controller-owner")]
    [InlineData("missing-plan")]
    [InlineData("wrong-offset")]
    [InlineData("wrong-type")]
    [InlineData("overflow-count")]
    [InlineData("invalid-unit")]
    [InlineData("duplicate-segment-book")]
    [InlineData("segment-first-book-mismatch")]
    [InlineData("empty-segments")]
    public async Task VocabularyRoster_UnsafeOverview_MarksTheStudentUnavailableAsync(string scenario)
    {
        var value = Overview();
        switch (scenario)
        {
            case "owner": value["studentId"] = Other.ToString(); break;
            case "plan-owner": value["plan"]!["studentId"] = Other.ToString(); break;
            case "negative-count": value["vocabularySize"] = -1; break;
            case "missing-stage": value["stages"]!.AsObject().Remove("mastered"); break;
            case "invalid-date": value["localDate"] = "invalid"; break;
            case "invalid-enum": value["plan"]!["controller"] = "admin"; break;
            case "finished-active": value["plan"]!["status"] = "Ended"; break;
            case "controller-owner": value["plan"]!["controllerTeacherId"] = null; break;
            case "missing-plan": value.Remove("plan"); break;
            case "wrong-offset": value["tzOffsetMinutes"] = 0; break;
            case "wrong-type": value["stages"]!["mastered"] = "3"; break;
            case "overflow-count": value["vocabularySize"] = (long)int.MaxValue + 1; break;
            case "invalid-unit": value["plan"]!["unitIds"] = new JsonArray(123); break;
            case "duplicate-segment-book": value["plan"]!["segments"] = new JsonArray(Segment("fixture-book"), Segment("fixture-book")); break;
            case "segment-first-book-mismatch": value["plan"]!["segments"] = new JsonArray(Segment("other-book"), Segment("fixture-book")); break;
            case "empty-segments": value["plan"]!["segments"] = new JsonArray(); break;
        }
        var row = await FirstRowWithOverviewAsync(value);
        row["available"]!.GetValue<bool>().Should().BeFalse();
        row["vocabularySize"].Should().BeNull();
    }

    [Fact]
    public async Task VocabularyRoster_OverviewProjection_KeepsSegmentOrderReviewOnlyScopeAndRealZerosAsync()
    {
        var ordered = Overview();
        ordered["plan"]!["segments"] = new JsonArray(Segment("fixture-book", "unit-1"), Segment("second-book"));
        var segments = (await FirstRowWithOverviewAsync(ordered))["plan"]!["segments"]!.AsArray();
        segments.Select(segment => segment!["bookId"]!.GetValue<string>()).Should().Equal("fixture-book", "second-book");
        segments[1]!["unitIds"].Should().BeNull();

        var legacy = (await FirstRowWithOverviewAsync(Overview()))["plan"]!["segments"]!.AsArray();
        legacy.Should().ContainSingle();
        legacy[0]!["unitIds"]!.AsArray().Select(unit => unit!.GetValue<string>()).Should().Equal("unit-1");

        var reviewOnly = Overview();
        reviewOnly["plan"]!["bookId"] = ""; reviewOnly["plan"]!["unitIds"] = null;
        reviewOnly["plan"]!["segments"] = new JsonArray(); reviewOnly["plan"]!["totalWords"] = 0;
        var kept = await FirstRowWithOverviewAsync(reviewOnly);
        kept["plan"]!["segments"]!.ToJsonString().Should().Be("[]");
        kept["vocabularySize"]!.GetValue<int>().Should().Be(3);

        var empty = Overview(); empty["plan"] = null; empty["vocabularySize"] = 0; empty["dueReviews"] = 0;
        foreach (var stage in new[] { "new", "learning", "familiar", "mastered" }) empty["stages"]![stage] = 0;
        var zero = await FirstRowWithOverviewAsync(empty);
        zero["available"]!.GetValue<bool>().Should().BeTrue();
        zero["plan"].Should().BeNull(); zero["vocabularySize"]!.GetValue<int>().Should().Be(0);
    }

    [Theory]
    [InlineData("check-ins", "checkIns")]
    [InlineData("error-prone", "errorProne")]
    public async Task VocabularyRoster_PartFailure_IsNullNotZeroAsync(string failing, string field)
    {
        using var factory = RosterFactory(path => path.Contains($"{Student}/{failing}") ? Response(200, new JsonObject { ["studentId"] = Other.ToString() }) : null);
        using var client = factory.Client();
        using var response = await client.GetAsync("/api/admin/vocabulary/roster");
        var rows = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!["students"]!.AsArray();
        rows[0]!["available"]!.GetValue<bool>().Should().BeTrue();
        rows[0]!.AsObject().ContainsKey(field).Should().BeTrue();
        rows[0]![field].Should().BeNull();
        rows[1]![field].Should().NotBeNull();
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("missing")]
    [InlineData("failure")]
    public async Task VocabularyRoster_StatisticsProblems_LeaveProgressUnknownAsync(string scenario)
    {
        using var factory = RosterFactory(path => !path.EndsWith("/plans/stats") ? null : scenario switch
        {
            "owner" => Response(200, new JsonArray(Stats(Other, Second), Stats(SecondPlan, Second))),
            "missing" => Response(200, new JsonArray(new JsonObject { ["planId"] = Other.ToString(), ["missing"] = true }, Stats(SecondPlan, Second))),
            _ => ErrorResponse(503, "VOCAB_CATALOG_UNAVAILABLE"),
        });
        using var client = factory.Client();
        using var response = await client.GetAsync("/api/admin/vocabulary/roster");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var rows = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!["students"]!.AsArray();
        rows[0]!["progress"].Should().BeNull();
        if (scenario == "missing") rows[1]!["progress"]!["learnedWords"]!.GetValue<int>().Should().Be(4);
        else rows[1]!["progress"].Should().BeNull("a rejected batch proves nothing about any plan");
    }

    [Fact]
    public async Task ListeningRoster_MidMonth_ReadsOneMonthAndKeepsTheLastEightDaysAsync()
    {
        using var factory = RosterFactory(path => path.Contains("listening-calendar")
            ? Response(200, ListeningMonth(path.Contains(Second.ToString()) ? Second : Student, "2026-10", "2026-10-17")) : null);
        using var client = factory.Client();
        using var response = await client.GetAsync("/api/admin/textbook-audio/roster");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        factory.Calls.Should().BeEquivalentTo(
            $"/api/textbook-audio/listening-calendar?studentId={Student}", $"/api/textbook-audio/listening-calendar?studentId={Second}");
        var text = await response.Content.ReadAsStringAsync();
        text.Should().NotContain("hidden");
        var row = JsonNode.Parse(text)!["data"]!["students"]![0]!;
        row["today"]!.GetValue<string>().Should().Be("2026-10-17");
        row["days"]!.AsArray().Select(day => day!["date"]!.GetValue<string>()).Should().Equal(
            "2026-10-10", "2026-10-11", "2026-10-12", "2026-10-13", "2026-10-14", "2026-10-15", "2026-10-16", "2026-10-17");
        row["monthCheckIns"]!.GetValue<int>().Should().Be(8, "even days from 2 to 16 are completed");
        row["goalMs"]!.GetValue<long>().Should().Be(900000, "the roster carries Studia's check-in goal");
    }

    [Fact]
    public async Task ListeningRoster_EarlyMonth_AddsThePreviousMonthAsync()
    {
        using var factory = RosterFactory(path => !path.Contains("listening-calendar") ? null
            : Response(200, path.Contains("month=2026-10") ? ListeningMonth(Student, "2026-10", "2026-11-03", null) : ListeningMonth(Student, "2026-11", "2026-11-03", null)));
        factory.Students.Setup(s => s.FetchAsync(Teacher.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync([new StudentInfo { Id = Student.ToString() }]);
        using var client = factory.Client();
        using var response = await client.GetAsync("/api/admin/textbook-audio/roster");
        factory.Calls.Should().Equal(
            $"/api/textbook-audio/listening-calendar?studentId={Student}", $"/api/textbook-audio/listening-calendar?studentId={Student}&month=2026-10");
        var row = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!["students"]![0]!;
        row["days"]!.AsArray().Select(day => day!["date"]!.GetValue<string>()).Should().Equal(
            "2026-10-27", "2026-10-28", "2026-10-29", "2026-10-30", "2026-10-31", "2026-11-01", "2026-11-02", "2026-11-03");
        row["monthCheckIns"]!.GetValue<int>().Should().Be(1, "only November 2 is completed this month");
        row.AsObject().ContainsKey("goalMs").Should().BeFalse("a Studia without goalMs leaves the row without one");
    }

    [Theory]
    [InlineData("failure")]
    [InlineData("owner")]
    [InlineData("short")]
    public async Task ListeningRoster_BadCalendar_MarksStudentUnavailableAsync(string scenario)
    {
        using var factory = RosterFactory(path =>
        {
            if (!path.Contains("listening-calendar")) return null;
            if (scenario == "failure") return ErrorResponse(500, "BOOM");
            var month = ListeningMonth(scenario == "owner" ? Other : Student, "2026-10", "2026-10-17");
            if (scenario == "short") month["days"]!.AsArray().RemoveAt(12);
            return Response(200, month);
        });
        factory.Students.Setup(s => s.FetchAsync(Teacher.ToString(), It.IsAny<CancellationToken>())).ReturnsAsync([new StudentInfo { Id = Student.ToString() }]);
        using var client = factory.Client();
        using var response = await client.GetAsync("/api/admin/textbook-audio/roster");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var row = JsonNode.Parse(await response.Content.ReadAsStringAsync())!["data"]!["students"]![0]!;
        row["available"]!.GetValue<bool>().Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("?from=2026-10-01")]
    [InlineData("?from=2026-10-01&to=2026-10-01&to=2026-10-02")]
    [InlineData("?from=2026-10-01&TO=2026-10-02&to=2026-10-02")]
    [InlineData("?from=2026-10-02&to=2026-10-01")]
    [InlineData("?from=2026-08-01&to=2026-10-02")]
    [InlineData("?from=2026/10/01&to=2026-10-02")]
    public async Task CheckIns_InvalidRange_Is400WithoutCallsAsync(string query)
    {
        using var factory = new Factory(); using var client = factory.Client();
        using var response = await client.GetAsync($"/api/admin/vocabulary/students/{Student}/check-ins{query}");
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        factory.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task CheckIns_UnmanagedStudent_Is403WithoutCallsAsync()
    {
        using var factory = new Factory(); using var client = factory.Client();
        using var response = await client.GetAsync($"/api/admin/vocabulary/students/{Other}/check-ins?from=2026-10-01&to=2026-10-31");
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        factory.Calls.Should().BeEmpty();
    }

    [Theory]
    [InlineData("2026-10-01", "2026-10-31", 31)]
    [InlineData("9999-12-30", "9999-12-31", 2)]
    public async Task CheckIns_CanonicalOutbound_WhitelistsDaysAsync(string from, string to, int count)
    {
        using var factory = new Factory();
        factory.Reply = (_, _) => Task.FromResult(Response(200, CheckIns(Student, from, count)));
        using var client = factory.Client();
        using var response = await client.GetAsync($"/api/admin/vocabulary/students/{Student}/check-ins?FROM={from}&to={to}&tzOffsetMinutes=-300&actor=admin");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        factory.Calls.Should().ContainSingle().Which.Should().Be($"/api/vocabulary/students/{Student}/check-ins?from={from}&to={to}&tzOffsetMinutes=480");
        factory.CredentialSeen.Should().BeFalse();
        var text = await response.Content.ReadAsStringAsync();
        text.Should().NotContain("secret");
        JsonNode.Parse(text)!["data"]!["days"]!.AsArray().Should().HaveCount(count);
    }

    [Theory]
    [InlineData("count")]
    [InlineData("state")]
    [InlineData("owner")]
    public async Task CheckIns_MalformedUpstream_Is503Async(string scenario)
    {
        using var factory = new Factory();
        factory.Reply = (_, _) =>
        {
            var data = CheckIns(scenario == "owner" ? Other : Student, "2026-10-01", scenario == "count" ? 30 : 31);
            if (scenario == "state") data["days"]![3]!["state"] = "late";
            return Task.FromResult(Response(200, data));
        };
        using var client = factory.Client();
        using var response = await client.GetAsync($"/api/admin/vocabulary/students/{Student}/check-ins?from=2026-10-01&to=2026-10-31");
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("secret");
    }
}
