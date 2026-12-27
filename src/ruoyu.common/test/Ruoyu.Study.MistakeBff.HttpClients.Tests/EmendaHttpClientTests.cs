using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;

namespace Ruoyu.Study.MistakeBff.HttpClients.Tests;

public sealed class EmendaHttpClientTests
{
    private const string Student = "student-1";
    private const string Secret = "private-service-key";
    private const string Canary = "private-body-token-url-student-canary";

    [Fact]
    public async Task ExportSignsBoundPathAndRejectsWrongMimeAndFamilyDrafts()
    {
        using var fixture = new EmendaSigningFixture();
        using var signer = new EmendaStudentAssertionSigner(fixture.Options);
        var transfer = new ExamExportCall(Guid.NewGuid(), ExamExportAction.File, Guid.NewGuid());
        var call = new ExamReportCall(Guid.NewGuid(), Guid.NewGuid(), 4, null, ExamReportAction.Export, Export: transfer);
        var path = $"/api/exam-reports/{call.Student}/{call.Exam}/4/exports/{transfer.Binding}/{transfer.Job}/file";
        bool wrong = false;
        using var http = new HttpClient(new Handler(request =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/options"))
                return new HttpResponseMessage(HttpStatusCode.Forbidden);
            Assert.EndsWith(path, request.RequestUri!.PathAndQuery);
            fixture.Verify(request.Headers.GetValues("X-Emenda-Student-Assertion").Single(), call.Student.ToString(),
                "exam-report:GET:family", path);
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent("%PDF-1.7\n%%EOF"u8.ToArray()) };
            response.Headers.Add("X-Emenda-Report-Version", "1");
            response.Content.Headers.ContentType = new(wrong ? "text/html" : "application/pdf");
            return response;
        }));
        var client = new EmendaHttpClient(http, fixture.Options, signer);
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.ReportAsync(call, default));
        fixture.Options.ExamExportsEnabled = true;
        var disabled = await Assert.ThrowsAsync<EmendaFailureException>(() => client.ReportAsync(call with
        {
            Export = new(transfer.Binding, ExamExportAction.Options)
        }, default));
        Assert.Equal(503, disabled.StatusCode);
        Assert.Equal("application/pdf", (await client.ReportAsync(call, default)).ContentType);
        wrong = true;
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.ReportAsync(call, default));
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.ReportAsync(call with
        {
            Export = new(transfer.Binding, ExamExportAction.Start, Input: new("draft", 1, Guid.NewGuid()))
        }, default));
    }

    [Fact]
    public async Task PublishedReportSignsExactReadAndProjectsOnlyStudentContent()
    {
        using var fixture = new EmendaSigningFixture();
        using var signer = new EmendaStudentAssertionSigner(fixture.Options);
        var call = new ExamReportCall(Guid.NewGuid(), Guid.NewGuid(), 2, null, ExamReportAction.Published, 3);
        var path = $"/api/exam-reports/{call.Student}/{call.Exam}/2/published";
        using var http = new HttpClient(new Handler(request =>
        {
            Assert.EndsWith(path + "?revision=3", request.RequestUri!.PathAndQuery);
            Assert.Equal("family", request.Headers.GetValues("X-Emenda-Report-Actor").Single());
            fixture.Verify(request.Headers.GetValues("X-Emenda-Student-Assertion").Single(), call.Student.ToString(),
                "exam-report:GET:family", path);
            var response = Response(new
            {
                publication = new { revision = 3, publishedAt = DateTime.UtcNow, stale = true, actor = Canary },
                document = new { version = 1, blocks = new[] { new { kind = "exam-score", line = 1, value = new { earned = 87 } } } },
                sources = new { subject = 2, score = new { earned = 87 }, corrections = Array.Empty<object>(),
                    originals = new[] { new { id = Guid.NewGuid(), position = 1, width = 20, height = 30, mime = "image/jpeg", path = Canary } }, job = Canary },
                body = Canary, profile = "exam-analysis-v1"
            });
            response.Headers.Add("X-Emenda-Report-Version", "1");
            return response;
        }));
        var client = new EmendaHttpClient(http, fixture.Options, signer);
        var result = await client.ReportAsync(call, default);
        var json = Encoding.UTF8.GetString(result.Bytes);
        Assert.DoesNotContain(Canary, json);
        Assert.Contains("\"earned\":87", json);
        Assert.Contains("\"stale\":true", json);
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.ReportAsync(call with { Action = ExamReportAction.Draft }, default));
    }

    [Theory]
    [InlineData("duplicate")]
    [InlineData("order")]
    [InlineData("scope")]
    [InlineData("freshness")]
    public async Task ReportRejectsInconsistentPublication(string problem)
    {
        using var fixture = new EmendaSigningFixture();
        using var signer = new EmendaStudentAssertionSigner(fixture.Options);
        var call = new ExamReportCall(Guid.NewGuid(), Guid.NewGuid(), 2, null, ExamReportAction.Published);
        var id = Guid.NewGuid();
        object Page(Guid key, int position) => new { id = key, position, mime = "image/png", width = 23, height = 42 };
        var publication = new JsonObject { ["revision"] = 3, ["publishedAt"] = DateTime.UtcNow };
        if (problem != "freshness") publication["stale"] = false;
        using var http = new HttpClient(new Handler(_ =>
        {
            var response = Response(new
            {
                publication, profile = "exam-analysis-v1", document = new { version = 1, blocks = Array.Empty<object>() },
                sources = new { subject = problem == "scope" ? 3 : 2, score = new { }, corrections = Array.Empty<object>(),
                    originals = new[] { Page(id, 1), Page(problem == "duplicate" ? id : Guid.NewGuid(), problem == "order" ? 3 : 2) } }
            });
            response.Headers.Add("X-Emenda-Report-Version", "1");
            return response;
        }));
        var client = new EmendaHttpClient(http, fixture.Options, signer);
        var error = await Assert.ThrowsAsync<EmendaFailureException>(() => client.ReportAsync(call, default));
        Assert.Equal(502, error.StatusCode);
    }

    [Theory]
    [InlineData(404, false, 503)]
    [InlineData(200, false, 503)]
    [InlineData(503, false, 503)]
    [InlineData(409, true, 409)]
    [InlineData(422, true, 422)]
    [InlineData(200, true, 502)]
    public async Task TeacherReportHandlesOldProvidersOutagesAndDiagnostics(int status, bool current, int expected)
    {
        using var fixture = new EmendaSigningFixture();
        using var signer = new EmendaStudentAssertionSigner(fixture.Options);
        var call = new ExamReportCall(Guid.NewGuid(), Guid.NewGuid(), 2, Guid.NewGuid(), ExamReportAction.Save,
            Edit: new(2, Guid.NewGuid(), 1, "Body", "Reason"));
        using var http = new HttpClient(new Handler(request =>
        {
            Assert.Equal(HttpMethod.Put, request.Method);
            Assert.Equal(call.Teacher.ToString(), request.Headers.GetValues("X-Emenda-Report-Actor").Single());
            fixture.Verify(request.Headers.GetValues("X-Emenda-Student-Assertion").Single(), call.Student.ToString(),
                "exam-report:PUT:" + call.Teacher, $"/api/exam-reports/{call.Student}/{call.Exam}/2/draft");
            var response = Raw(JsonSerializer.Serialize(new { success = false, errorCode = "report_revision_changed",
                currentRevision = 5, line = 2, column = 3, body = Canary }), (HttpStatusCode)status);
            if (current) response.Headers.Add("X-Emenda-Report-Version", "1");
            return response;
        }));
        var client = new EmendaHttpClient(http, fixture.Options, signer);
        if (expected >= 500)
        {
            var error = await Assert.ThrowsAsync<EmendaFailureException>(() => client.ReportAsync(call, default));
            Assert.Equal(expected, error.StatusCode);
            return;
        }
        var response = await client.ReportAsync(call, default);
        Assert.Equal(expected, response.StatusCode);
        var json = Encoding.UTF8.GetString(response.Bytes);
        Assert.DoesNotContain(Canary, json);
        Assert.Contains("\"currentRevision\":5", json);
        Assert.Contains("\"line\":2", json);
    }

    [Fact]
    public async Task OnlyAnnotationDocumentsReceiveTheLargerCollectionBudget()
    {
        using var signing = new EmendaSigningFixture();
        using var signer = new EmendaStudentAssertionSigner(signing.Options);
        using var http = new HttpClient(new Handler(_ => Response(new { document = new string('x', 180000) })));
        var client = new EmendaHttpClient(http, signing.Options, signer);
        var student = Guid.NewGuid();
        var paper = $"exams/{Guid.NewGuid()}";
        var response = await client.CollectionAsync(student, HttpMethod.Get,
            paper + "/pages/2/annotation?subject=2", null, false, default);
        Assert.True(response.Bytes.Length > 128 * 1024);
        await Assert.ThrowsAsync<EmendaFailureException>(() =>
            client.CollectionAsync(student, HttpMethod.Get, paper, null, false, default));
    }

    [Fact]
    public async Task BatchPageCheckSignsStudentAndRouteAndProjectsOnlyPublicMatchFields()
    {
        using var signing = new EmendaSigningFixture();
        var student = Guid.NewGuid();
        using var http = new HttpClient(new Handler(request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            signing.Verify(request.Headers.GetValues("X-Emenda-Student-Assertion").Single(), student.ToString(),
                "worksheet-collection:POST", $"/api/intake/extractions/collection/{student}/worksheet-pages/check");
            return Response(new[] { new { position = 1, kind = "reuse", sourcePosition = 2,
                imageId = Guid.NewGuid(), archiveId = Guid.NewGuid(), privateDetail = Canary } });
        }));
        using var signer = new EmendaStudentAssertionSigner(signing.Options);
        var client = new EmendaHttpClient(http, signing.Options, signer);
        using var body = new StringContent("{}");
        var result = await client.CollectionAsync(student, HttpMethod.Post, "worksheet-pages/check", body, false, default);
        Assert.DoesNotContain(Canary, Encoding.UTF8.GetString(result.Bytes));
        Assert.Contains("reuse", Encoding.UTF8.GetString(result.Bytes));
    }

    [Theory]
    [InlineData(1, 409)]
    [InlineData(31, 502)]
    public async Task ArchiveConflictsExposeOnlyValidPageReferences(int position, int expected)
    {
        using var signing = new EmendaSigningFixture();
        using var http = new HttpClient(new Handler(_ => new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = System.Net.Http.Json.JsonContent.Create(new { success = false, errorCode = "DUPLICATE_PAGES",
                matches = new[] { new { position, kind = "existing", archiveId = Guid.NewGuid(), sourcePosition = 2, path = Canary } } })
        }));
        using var signer = new EmendaStudentAssertionSigner(signing.Options);
        var client = new EmendaHttpClient(http, signing.Options, signer);
        using var body = new StringContent("{}");
        var send = client.CollectionAsync(Guid.NewGuid(), HttpMethod.Put, $"worksheets/{Guid.NewGuid()}", body, false, default);
        if (expected == 502)
        {
            Assert.Equal(expected, (await Assert.ThrowsAsync<EmendaFailureException>(() => send)).StatusCode);
            return;
        }
        var result = await send;
        Assert.Equal(expected, result.StatusCode);
        Assert.DoesNotContain(Canary, Encoding.UTF8.GetString(result.Bytes));
        Assert.Contains("DUPLICATE_PAGES", Encoding.UTF8.GetString(result.Bytes));
    }

    [Theory]
    [InlineData(400, "invalid_image", "WORKSHEET_INVALID_IMAGE")]
    [InlineData(422, "image_dimensions_exceeded", "WORKSHEET_DIMENSIONS_EXCEEDED")]
    [InlineData(400, "unexpected_detail", "EMENDA_INVALID_REQUEST")]
    public async Task WorksheetPageErrorsPreserveOnlyRecognizedReasons(int status, string code, string expected)
    {
        using var signing = new EmendaSigningFixture();
        using var http = new HttpClient(new Handler(_ => new HttpResponseMessage((HttpStatusCode)status)
        {
            Content = System.Net.Http.Json.JsonContent.Create(new { success = false, errorCode = code })
        }));
        using var signer = new EmendaStudentAssertionSigner(signing.Options);
        var client = new EmendaHttpClient(http, signing.Options, signer);
        using var body = new ByteArrayContent([1, 2, 3]);
        var failure = await Assert.ThrowsAsync<EmendaFailureException>(() =>
            client.CollectionAsync(Guid.NewGuid(), HttpMethod.Put, "worksheet-pages", body, false, default));
        Assert.Equal(status, failure.StatusCode);
        Assert.Equal(expected, failure.ErrorCode);
    }

    [Fact]
    public async Task CollectionUsesTheServiceRouteForAssertionsBehindAProxyPrefix()
    {
        using var signing = new EmendaSigningFixture();
        signing.Options.BaseUrl = "https://emenda.invalid/proxy/";
        var student = Guid.NewGuid();
        var path = $"/api/intake/extractions/collection/{student}/exams";
        using var http = new HttpClient(new Handler(request =>
        {
            Assert.Equal("/proxy" + path + "?page=2", request.RequestUri!.PathAndQuery);
            signing.Verify(request.Headers.GetValues("X-Emenda-Student-Assertion").Single(), student.ToString(),
                "worksheet-collection:GET", path);
            return Response(new { items = Array.Empty<object>() });
        }));
        using var signer = new EmendaStudentAssertionSigner(signing.Options);
        var client = new EmendaHttpClient(http, signing.Options, signer);
        var response = await client.CollectionAsync(student, HttpMethod.Get, "exams?page=2", null, false, default);
        Assert.Equal("application/json", response.ContentType);
    }

    [Fact]
    public async Task WorksheetLinksKeepUpstreamVariantsOnThePortalsStudentAndRevisionRoutes()
    {
        var job = Job();
        var q = job.Questions.Single();
        var source = job.Sources.Single();
        var upstream = $"/api/intake/extractions/{job.Id}";
        var sourcePath = $"/sources/{source.Id}";
        var cropPath = $"/questions/{q.Question.Id}/images/{job.Version}/0";
        EmendaDisplayLinks Links(string path) => new(path + "?size=thumbnail", path + "?size=thumbnail",
            path + "?size=small", path + "?size=medium", path);
        var crop = q.Images.Single();
        var body = job with
        {
            Sources = [source with { Links = Links(upstream + sourcePath) }],
            Questions = [q with { Images = [crop with { Links = Links(upstream + cropPath) }] }]
        };
        using var http = new HttpClient(new Handler(_ => Response(body)));
        var client = CreateClient(http, Options());
        var projected = await client.GetJobAsync(job.Id);
        var local = $"/api/emenda/extractions/{job.Id}";
        Assert.Equal(local + sourcePath + $"?studentId={Student}&size=thumbnail", projected.Sources[0].Links!.DisplayUrl);
        Assert.Equal(local + cropPath + $"?studentId={Student}&size=medium", projected.Questions[0].Images[0].Links!.FullscreenUrl);
        var itemPath = $"/api/mistakes/{q.ItemId}/images/0";
        body = body with { Questions = [q with { Images = [crop with { Links = Links(itemPath) }] }] };
        var itemImage = (await client.GetJobAsync(job.Id)).Questions[0].Images[0].Links!;
        Assert.Equal($"/api/mistake/{q.ItemId}/images/0?studentId={Student}&size=medium", itemImage.FullscreenUrl);
        body = body with { Questions = [q with { Images = [crop with { Links = Links(itemPath) with { DetailUrl = $"/api/mistakes/{Guid.NewGuid()}/images/0?size=small" } }] }] };
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.GetJobAsync(job.Id));
        body = job with { Sources = [source with { Links = Links(upstream + cropPath) }] };
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.GetJobAsync(job.Id));
    }

    [Fact]
    public async Task PrimaryImageIsOptionalAndCanOnlyLinkToTheQuestionsAuthorizedMistake()
    {
        var job = Job();
        var view = job.Questions.Single();
        var first = view.Images.Single();
        var secondRegion = first.Region with { X0 = 0.2, X1 = 0.5 };
        var itemPath = $"/api/mistakes/{view.ItemId}/images/0";
        EmendaDisplayLinks Links(string path) => new(path + "?size=thumbnail", path + "?size=thumbnail",
            path + "?size=small", path + "?size=medium", path);
        var updated = view with
        {
            Question = view.Question with { Regions = [first.Region, secondRegion] },
            Images = [first, first with { Region = secondRegion }],
            PrimaryImage = new("composite.png", 80, 110, 160, first.Sha256, Links(itemPath))
        };
        var fixture = job with { Questions = [updated] };
        using var http = new HttpClient(new Handler(_ => Response(fixture)));
        var client = CreateClient(http, Options());
        var active = Assert.Single((await client.GetJobAsync(job.Id)).Questions);
        Assert.Equal(2, active.Images.Count);
        Assert.Equal($"/api/mistake/{view.ItemId}/images/0?studentId={Student}&size=medium", active.PrimaryImage?.Links.FullscreenUrl);
        fixture = job with { Questions = [updated with { PrimaryImage = null }] };
        Assert.Null(Assert.Single((await client.GetJobAsync(job.Id)).Questions).PrimaryImage);
        fixture = job with { Questions = [updated with { Images = [first] }] };
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.GetJobAsync(job.Id));
        fixture = job with { Questions = [updated with { Images = [], PrimaryImage = updated.PrimaryImage! with
            { Links = Links($"/api/mistakes/{Guid.NewGuid()}/images/0") } }] };
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.GetJobAsync(job.Id));
    }

    [Theory]
    [InlineData("incorrect", false, false)]
    [InlineData("correct", true, false)]
    [InlineData("incorrect", false, true)]
    public async Task JobDetailAndListAcceptPrimaryImageForSingleRegion(string outcome, bool includedByRequest, bool keepCrop)
    {
        var job = Job();
        var view = job.Questions.Single();
        var crop = view.Images.Single();
        var path = $"/api/mistakes/{view.ItemId}/images/0";
        var links = new EmendaDisplayLinks(path + "?size=thumbnail", path + "?size=thumbnail",
            path + "?size=small", path + "?size=medium", path);
        job.Questions[0] = view with
        {
            Question = view.Question with { Outcome = outcome },
            IncludedByRequest = includedByRequest,
            Images = keepCrop ? [crop] : [],
            PrimaryImage = new("composite.png", 80, 110, 160, crop.Sha256, links)
        };
        using var http = new HttpClient(new Handler(request => request.RequestUri!.AbsolutePath.EndsWith("/extractions")
            ? Response(new[] { job }) : Response(job)));
        var client = CreateClient(http, Options());
        var detail = await client.GetJobAsync(job.Id);
        var listed = Assert.Single(await client.ListJobsAsync(Student, 1));
        foreach (var result in new[] { detail, listed })
        {
            var question = Assert.Single(result.Questions);
            Assert.Equal(keepCrop ? 1 : 0, question.Images.Count);
            Assert.Equal(includedByRequest, question.IncludedByRequest);
            Assert.Equal($"/api/mistake/{view.ItemId}/images/0?studentId={Student}", question.PrimaryImage?.Links.OriginalUrl);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task BatchReviewsUseOneUploadReadAndValidateVisibleBindings(bool wrongSubject)
    {
        var job = Job();
        var view = job.Questions.Single();
        var entry = new { id = view.ItemId, studentId = job.StudentId,
            subject = wrongSubject ? 0 : view.Question.Subject, sourceUploadId = $"extract:{job.Id:N}", questionId = "",
            sourceKind = MistakeSourceKind.Extraction, reviewStatus = 2, rootCause = "Fixture" };
        var calls = 0;
        using var http = new HttpClient(new Handler(req =>
        {
            calls++;
            Assert.Equal($"/prefix/api/mistakes/by-upload/extract:{job.Id:N}", req.RequestUri!.AbsolutePath);
            return Response(new { items = new[] { entry, entry with { id = Guid.NewGuid(), subject = 3 } } });
        }));
        var client = CreateClient(http, Options());
        if (wrongSubject)
            await Assert.ThrowsAsync<EmendaFailureException>(() => client.GetReviewItemsAsync(job, default));
        else
            Assert.Equal(new EmendaReviewItem(view.ItemId!.Value, 2, "Fixture"),
                Assert.Single(await client.GetReviewItemsAsync(job, default)).Value);
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData("correct", 33)]
    [InlineData("unknown", 40)]
    public async Task NonMistakeWorksheetWithoutCropsPreservesQuestionsAndValidatesGeometry(string outcome, int count)
    {
        var original = Job();
        var template = original.Questions[0];
        var questions = Enumerable.Range(1, count).Select(number => template with
        {
            Question = template.Question with { Id = Guid.NewGuid(), QuestionNumber = number.ToString(), Outcome = outcome },
            Images = [], ItemId = null
        }).ToList();
        var current = original with { Questions = questions };
        using var handler = new Handler(_ => Response(current));
        using var http = new HttpClient(handler);
        var client = CreateClient(http, Options());
        (await client.GetJobAsync(JobId)).Questions.Select(q => q.Question.Id).Should().Equal(questions.Select(q => q.Question.Id));
        var question = questions[0].Question;
        current = original with { Questions = [questions[0] with { Question = question with { Regions = [question.Regions[0] with { X1 = 1.1 }] } }] };
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.GetJobAsync(JobId));
        current = original with { Questions = [template with { Images = [] }] };
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.GetJobAsync(JobId));
    }

    [Theory]
    [InlineData("correct", 9)]
    [InlineData("unknown", null)]
    public async Task CorrectedQuestion_PreservesRetainedMistakeReceipt(string outcome, int? grade)
    {
        var original = Job();
        var view = original.Questions[0];
        var corrected = original with { Questions = [view with { Question = view.Question with { Outcome = outcome, QuestionNumber = null, Grade = grade } }] };
        using var handler = new Handler(_ => Response(corrected));
        using var http = new HttpClient(handler);
        var result = await CreateClient(http, Options()).GetJobAsync(JobId);
        result.Questions[0].ItemId.Should().Be(ItemId);
        result.Questions[0].Question.Outcome.Should().Be(outcome);
        result.Questions[0].Question.QuestionNumber.Should().BeNull();
        result.Questions[0].Question.Grade.Should().Be(grade);
    }

    [Fact]
    public async Task ExplicitCollectionRequiresAnItemAndCropsWhileOlderCorrectAnswersRemainReadable()
    {
        var job = Job();
        var question = job.Questions[0].Question with { Outcome = "correct" };
        var view = job.Questions[0] with { Question = question, IncludedByRequest = true };
        var data = JsonSerializer.SerializeToNode(job with { Questions = [view] }, Json)!;
        var wireView = data["questions"]![0]!.AsObject();
        using var http = new HttpClient(new Handler(_ => Response(data)));
        var client = CreateClient(http, Options());
        Assert.True((await client.GetJobAsync(JobId)).Questions[0].IncludedByRequest);
        wireView["images"] = new JsonArray();
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.GetJobAsync(JobId));
        wireView.Remove("includedByRequest");
        Assert.False((await client.GetJobAsync(JobId)).Questions[0].IncludedByRequest);
    }

    [Theory]
    [InlineData(true, false, "correct")]
    [InlineData(false, false, null)]
    [InlineData(true, true, null)]
    public async Task ArchiveOutcomeRequiresMatchingRetainedWorksheet(bool sameStudent, bool deleted, string? expected)
    {
        var job = Job();
        var view = job.Questions.Single();
        job.Questions[0] = view with { Question = view.Question with { Outcome = "correct", IncludedByRequest = true } };
        using var http = new HttpClient(new Handler(_ => deleted ? new HttpResponseMessage(HttpStatusCode.NotFound) : Response(job)));
        var reader = new WorksheetOutcomeReader(CreateClient(http, Options()), Options());
        var item = new MistakeItemDto { SourceKind = MistakeSourceKind.Extraction, Id = view.ItemId.ToString()!,
            StudentId = sameStudent ? job.StudentId : "another-student", SourceUploadId = $"extract:{job.Id:N}",
            QuestionId = view.Question.Id.ToString(), Subject = view.Question.Subject };
        Assert.Equal(expected, await reader.ReadAsync(item, default));
    }

    [Fact]
    public async Task ReadWorksheetPreservesAllFortyQuestionsFromOneSource()
    {
        var job = Job();
        var template = job.Questions.Single();
        var questions = Enumerable.Range(1, 40).Select(number =>
        {
            var incorrect = number % 10 == 0;
            var region = new EmendaRegion(SourceId, 0, (number - 1) / 40d, 1, number / 40d);
            var question = template.Question with { Id = Guid.NewGuid(), QuestionNumber = number.ToString(),
                Outcome = incorrect ? "incorrect" : "correct", Regions = [region] };
            return template with { Question = question, ItemId = incorrect ? Guid.NewGuid() : null,
                Images = [template.Images[0] with { Region = region }] };
        }).ToList();
        using var http = new HttpClient(new Handler(_ => Response(job with { Questions = questions })));
        var result = await CreateClient(http, Options()).GetJobAsync(JobId);
        Assert.Equal(questions.Select(v => v.Question.Id), result.Questions.Select(v => v.Question.Id));
        Assert.Equal(questions.Select(v => v.ItemId), result.Questions.Select(v => v.ItemId));
    }

    [Theory]
    [InlineData(false, 7)]
    [InlineData(true, 7)]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    public async Task LifecycleReadsAndReviews_UseStandaloneServiceAndTrueWire(bool hasText, int grade)
    {
        // v7 content members are always present; withheld or missing text and an unknown box are JSON null.
        var content = new MistakeContentDto
        {
            Version = 1,
            Statement = hasText ? "Solve x + 1 = 4." : null, StudentAnswer = hasText ? "2" : null,
            ReferenceAnswer = hasText ? "3" : null, Explanation = hasText ? "Subtract 1 from both sides." : null,
            Evidence = hasText ? "x = 2" : null,
            Images = [new MistakeContentImageDto { Path = "private/crop.png", Role = "question", Box = hasText ? [1, 2, 30, 40] : null }]
        };
        var item = new MistakeItemDto
        {
            Id = ItemId.ToString(), StudentId = Student, Subject = 1, Grade = grade,
            QuestionId = hasText ? Guid.NewGuid().ToString() : "", SourceUploadId = $"extract:{JobId:N}",
            ReviewStatus = MistakeReviewStatus.PendingReview, SourceKind = MistakeSourceKind.Extraction, Content = content,
            SourceRegions = [new MistakeSourceRegionDto { SourceImagePath = "private/crop.png", BoundingBox = null }]
        };
        Task<string>? reviewPayload = null;
        using var handler = new Handler(request =>
        {
            request.RequestUri!.Host.Should().Be("emenda.invalid");
            if (request.Method == HttpMethod.Get) return Response(item);
            request.RequestUri.AbsolutePath.Should().EndWith($"/api/intake/extractions/{JobId:D}/questions/{QuestionId:D}/review");
            reviewPayload = request.Content!.ReadAsStringAsync();
            var legacy = new { success = true, errorMessage = "", studentId = Student, sourceUploadId = item.SourceUploadId, removedImagePaths = Array.Empty<string>() };
            if (!hasText) return Response(legacy);
            return Response(new ReviewMistakeItemResult { Success = true, JobArchived = true, StudentId = Student, SourceUploadId = item.SourceUploadId });
        });
        using var http = new HttpClient(handler);
        var client = CreateClient(http, Options());
        var result = await client.GetMistakeAsync(ItemId);
        result!.QuestionId.Should().Be(item.QuestionId);
        result.Grade.Should().Be(grade);
        result.SourceKind.Should().Be(MistakeSourceKind.Extraction);
        var route = $"/api/mistake/{ItemId}/images/0?studentId={Student}";
        var expectedImage = content.Images.Single();
        expectedImage.DisplayUrl = expectedImage.DetailUrl = route + "&size=small";
        expectedImage.ThumbnailUrl = route + "&size=thumbnail";
        expectedImage.FullscreenUrl = route + "&size=medium";
        expectedImage.OriginalUrl = route;
        result.Content.Should().BeEquivalentTo(content);
        var receipt = await client.ReviewAsync(JobId, QuestionId, 2, ItemId, 2, "trusted-reviewer", null);
        receipt.Success.Should().BeTrue();
        receipt.JobArchived.Should().Be(hasText);
        receipt.JobDeleted.Should().BeFalse();
        using var payload = JsonDocument.Parse(await reviewPayload!);
        payload.RootElement.TryGetProperty("rootCause", out _).Should().BeFalse();
        payload.RootElement.GetProperty("expectedVersion").GetInt32().Should().Be(2);
        payload.RootElement.GetProperty("itemId").GetGuid().Should().Be(ItemId);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(4194305)]
    public async Task DisplayImageRejectsIncorrectDeclaredLengthAsync(long declared)
    {
        using var handler = new Handler(_ =>
        {
            var content = new ByteArrayContent([255, 216, 255, 217]);
            content.Headers.ContentType = new("image/jpeg");
            content.Headers.ContentLength = declared;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        });
        using var http = new HttpClient(handler);
        var error = await Assert.ThrowsAsync<EmendaFailureException>(() =>
            CreateClient(http, Options()).ReadMistakeImageAsync(ItemId, 0, "small"));
        error.StatusCode.Should().Be(502);
    }

    [Fact]
    public async Task DisplaySizes_UseTheClosedVocabulary_AndBoundTypedVariantBytes()
    {
        var jpeg = new byte[] { 255, 216, 255, 217 };
        var paths = new List<string>();
        using var handler = new Handler(request =>
        {
            paths.Add(request.RequestUri!.PathAndQuery);
            request.Headers.GetValues("X-Emenda-Api-Key").Should().Equal(Secret);
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(request.RequestUri.Query.Contains("size=full") ? Png : jpeg) };
            response.Content.Headers.ContentType = new(request.RequestUri.Query.Contains("size=full") ? "image/png" : "image/jpeg");
            return response;
        });
        using var http = new HttpClient(handler);
        var client = CreateClient(http, Options());
        (await client.ReadSourceVariantAsync(JobId, SourceId, "Thumbnail")).Bytes.Should().Equal(jpeg);
        (await client.ReadCropVariantAsync(JobId, QuestionId, 2, 0, "small")).ContentType.Should().Be("image/jpeg");
        (await client.ReadMistakeImageAsync(ItemId, 1, "medium")).Bytes.Should().Equal(jpeg);
        (await client.ReadMistakeImageAsync(ItemId, 1, "large")).ContentType.Should().Be("image/png");
        paths.Should().Equal(
            $"/prefix/api/intake/extractions/{JobId:D}/sources/{SourceId:D}?size=thumbnail",
            $"/prefix/api/intake/extractions/{JobId:D}/questions/{QuestionId:D}/images/2/0?size=small",
            $"/prefix/api/mistakes/{ItemId:D}/images/1?size=medium",
            $"/prefix/api/mistakes/{ItemId:D}/images/1?size=full");
        // Unknown sizes and full-size variant requests never reach Emenda.
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.ReadSourceVariantAsync(JobId, SourceId, "huge"));
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.ReadCropVariantAsync(JobId, QuestionId, 2, 0, "full"));
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.ReadMistakeImageAsync(ItemId, 0, "../x"));
        paths.Should().HaveCount(4);

        using var oversized = new Handler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([.. jpeg, .. new byte[EmendaImageSize.VariantLimit]]) };
            response.Content.Headers.ContentType = new("image/jpeg"); return response;
        });
        using var oversizedHttp = new HttpClient(oversized);
        (await Assert.ThrowsAsync<EmendaFailureException>(() => CreateClient(oversizedHttp, Options()).ReadMistakeImageAsync(ItemId, 0, "small")))
            .StatusCode.Should().Be(502);
        using var mislabeled = new Handler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Png) };
            response.Content.Headers.ContentType = new("image/png"); return response;
        });
        using var mislabeledHttp = new HttpClient(mislabeled);
        (await Assert.ThrowsAsync<EmendaFailureException>(() => CreateClient(mislabeledHttp, Options()).ReadSourceVariantAsync(JobId, SourceId, "small")))
            .StatusCode.Should().Be(502);
    }

    [Fact]
    public async Task MistakeActual404_IsNullable_ButMalformedSuccessIsNotAbsence()
    {
        using var missing = new Handler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        using var missingHttp = new HttpClient(missing);
        (await CreateClient(missingHttp, Options()).GetMistakeAsync(ItemId)).Should().BeNull();
        using var malformed = new Handler(_ => Raw("{\"success\":true,\"data\":{}}"));
        using var malformedHttp = new HttpClient(malformed);
        await Assert.ThrowsAsync<EmendaFailureException>(() => CreateClient(malformedHttp, Options()).GetMistakeAsync(ItemId));
    }
    private static readonly Guid JobId = Guid.Parse("9615d120-12be-4923-8310-d69c5db730a4");
    private static readonly Guid SourceId = Guid.Parse("9615d120-12be-4923-8310-d69c5db730a5");
    private static readonly Guid QuestionId = Guid.Parse("9615d120-12be-4923-8310-d69c5db730a6");
    private static readonly Guid ItemId = Guid.Parse("9615d120-12be-4923-8310-d69c5db730a7");
    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+a3ioAAAAASUVORK5CYII=");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task DefaultDisabled_DoesNotSendOrRequireCredentials()
    {
        var services = new ServiceCollection();
        services.AddEmendaHttpClient(new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<EmendaServiceOptions>().Enabled.Should().BeFalse();
        var failure = await Assert.ThrowsAsync<EmendaFailureException>(() => provider.GetRequiredService<IEmendaHttpClient>().GetJobAsync(JobId));
        failure.StatusCode.Should().Be(503);
        failure.ErrorCode.Should().Be("EMENDA_UNAVAILABLE");
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("https://user:password@service.example", Secret)]
    [InlineData("https://service.example?token=private", Secret)]
    [InlineData("file:///tmp/socket", Secret)]
    [InlineData("http://localhost", "bad\r\nkey")]
    [InlineData("http://localhost", "")]
    public void EnabledInvalidConfiguration_FailsWithoutExposingValues(string url, string key)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["EmendaService:Enabled"] = "true", ["EmendaService:BaseUrl"] = url, ["EmendaService:ApiKey"] = key
        }).Build();
        Action act = () => new ServiceCollection().AddEmendaHttpClient(configuration);
        act.Should().Throw<InvalidOperationException>().WithMessage("Enabled EmendaService requires a valid BaseUrl and ApiKey.");
    }

    [Fact]
    public async Task List_PreservesWireLabelsAndPartOrder_AndUsesOnlyServiceCredentials()
    {
        var job = Job();
        var second = job.Questions[0] with { Question = job.Questions[0].Question with { Id = Guid.NewGuid() }, ItemId = Guid.NewGuid() };
        job = job with { Questions = [job.Questions[0], second] };
        using var handler = new Handler(request =>
        {
            request.RequestUri!.AbsoluteUri.Should().Be("https://emenda.invalid/prefix/api/intake/extractions?studentId=student-1&page=2");
            request.Headers.GetValues("X-Emenda-Api-Key").Should().Equal(Secret);
            request.Headers.Authorization.Should().BeNull();
            request.Headers.Contains("Cookie").Should().BeFalse();
            request.Headers.Contains("X-Browser-Identity").Should().BeFalse();
            return Response(new[] { job });
        });
        using var http = new HttpClient(handler);
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Canary);
        http.DefaultRequestHeaders.Add("Cookie", Canary);
        http.DefaultRequestHeaders.Add("X-Browser-Identity", Canary);
        var result = await CreateClient(http, Options()).ListJobsAsync(Student, 2);
        result.Select(j => j.Id).Should().Equal(JobId);
        result[0].Questions.Select(q => q.Question.QuestionNumber).Should().Equal("<b>1(a)</b>", "<b>1(a)</b>");
        result[0].Questions[0].Images[0].Region.Should().Be(job.Questions[0].Question.Regions[0]);
        handler.Calls.Should().Be(1);
    }

    [Theory]
    [InlineData("wrong-student")]
    [InlineData("STUDENT-1")]
    public async Task Upload_RejectsDifferentReturnedStudentWithoutGradeComparison(string returnedStudent)
    {
        using var signing = new EmendaSigningFixture();
        using var signer = new EmendaStudentAssertionSigner(signing.Options);
        using var handler = new Handler(request => request.Method == HttpMethod.Post
            ? Response(new { id = JobId, status = "Queued" }, HttpStatusCode.Accepted)
            : Response(Job() with { StudentId = returnedStudent, Grade = 12 }));
        using var http = new HttpClient(handler);
        using var stream = new MemoryStream(Png);
        var image = new FormFile(stream, 0, Png.Length, "images", "private.png") { Headers = new HeaderDictionary(), ContentType = "image/png" };
        var error = await Assert.ThrowsAsync<EmendaFailureException>(() => new EmendaHttpClient(http, signing.Options, signer).UploadAsync(Student, [image]));
        Assert.Equal(502, error.StatusCode);
        Assert.Equal(2, handler.Calls);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"id\":\"00000000-0000-0000-0000-000000000000\",\"status\":\"Queued\"}")]
    [InlineData("{\"id\":\"9615d120-12be-4923-8310-d69c5db730a4\",\"status\":\"invented\"}")]
    public async Task Upload_InvalidAdmissionNeverFetchesJob(string summary)
    {
        using var signing = new EmendaSigningFixture();
        using var signer = new EmendaStudentAssertionSigner(signing.Options);
        using var handler = new Handler(_ => Raw("{\"success\":true,\"data\":" + summary + "}"));
        using var http = new HttpClient(handler);
        using var stream = new MemoryStream(Png);
        var image = new FormFile(stream, 0, Png.Length, "images", "photo.png") { Headers = new HeaderDictionary(), ContentType = "image/png" };
        Assert.Equal(502, (await Assert.ThrowsAsync<EmendaFailureException>(() => new EmendaHttpClient(http, signing.Options, signer).UploadAsync(Student, [image]))).StatusCode);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Upload_InvalidStudentAndReadOnlySigningConfigurationNeverSend()
    {
        var options = Options();
        using var signer = new EmendaStudentAssertionSigner(options);
        using var handler = new Handler(_ => throw new InvalidOperationException("Must not send."));
        using var http = new HttpClient(handler);
        var client = new EmendaHttpClient(http, options, signer);
        Assert.Equal(400, (await Assert.ThrowsAsync<EmendaFailureException>(() => client.UploadAsync("student/private", []))).StatusCode);
        Assert.Equal(503, (await Assert.ThrowsAsync<EmendaFailureException>(() => client.UploadAsync(Student, []))).StatusCode);
        Assert.Equal(0, handler.Calls);
    }

    [Theory]
    [InlineData(401)]
    [InlineData(403)]
    public async Task Upload_AssertionFailuresRemainPrivateAndNeverRetry(int upstream)
    {
        using var signing = new EmendaSigningFixture();
        using var signer = new EmendaStudentAssertionSigner(signing.Options);
        string? assertion = null;
        using var handler = new Handler(request =>
        {
            assertion = Assert.Single(request.Headers.GetValues("X-Emenda-Student-Assertion"));
            return new HttpResponseMessage((HttpStatusCode)upstream) { Content = new StringContent(assertion + Canary) };
        });
        using var http = new HttpClient(handler);
        using var stream = new MemoryStream(Png);
        var image = new FormFile(stream, 0, Png.Length, "images", "photo.png") { Headers = new HeaderDictionary(), ContentType = "image/png" };
        var error = await Assert.ThrowsAsync<EmendaFailureException>(() => new EmendaHttpClient(http, signing.Options, signer).UploadAsync(Student, [image]));
        Assert.Equal(502, error.StatusCode);
        Assert.DoesNotContain(assertion!, error.ToString());
        Assert.DoesNotContain(Canary, error.ToString());
        Assert.Null(error.InnerException);
        Assert.Equal(1, handler.Calls);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(12)]
    public async Task Upload_SendsOnlyImagesWithSafeNames_ThenReadsFullJob(int grade)
    {
        using var signing = new EmendaSigningFixture();
        using var signer = new EmendaStudentAssertionSigner(signing.Options);
        var bytes = Enumerable.Range(0, 30).Select(i => (byte)i).ToArray();
        using var stream = new MemoryStream(bytes);
        var files = bytes.Select((_, i) => new FormFile(stream, i, 1, "images", "../../private-name.png")
            { Headers = new HeaderDictionary(), ContentType = "image/png" }).ToArray();
        var job = Job();
        var sources = files.Select(_ => job.Sources[0] with { Id = Guid.NewGuid() }).ToList();
        using var handler = new AsyncHandler(async request =>
        {
            if (request.Method == HttpMethod.Get)
            {
                request.RequestUri!.AbsolutePath.Should().Be($"/api/intake/extractions/{JobId:D}");
                request.Headers.Contains("X-Emenda-Student-Assertion").Should().BeFalse();
                return Response(job with { Status = "Queued", Grade = grade, Version = 0, Sources = sources, Questions = [] });
            }
            request.RequestUri!.AbsolutePath.Should().Be("/api/intake/extractions/images");
            request.Headers.GetValues("X-Emenda-Api-Key").Should().Equal(signing.Options.ApiKey);
            signing.Verify(Assert.Single(request.Headers.GetValues("X-Emenda-Student-Assertion")), Student);
            var parts = ((MultipartFormDataContent)request.Content!).ToList();
            parts.Count.Should().Be(30);
            for (int i = 0; i < parts.Count; i++)
            {
                parts[i].Headers.ContentDisposition!.FileName!.Trim('"').Should().Be("image.png");
                parts[i].Headers.ContentDisposition!.Name!.Trim('"').Should().Be("images");
                using var content = new MemoryStream();
                await parts[i].CopyToAsync(content);
                content.ToArray().Should().Equal(bytes[i]);
            }
            return Response(new { id = JobId, status = "Queued", version = 0, errorCode = (string?)null, groups = Array.Empty<object>() }, HttpStatusCode.Accepted);
        });
        using var http = new HttpClient(handler);
        var result = await new EmendaHttpClient(http, signing.Options, signer).UploadAsync(Student, files);
        result.Sources.Select(s => s with { Links = null }).Should().Equal(sources);
        foreach (var source in result.Sources)
            Assert.Equal($"/api/emenda/extractions/{JobId}/sources/{source.Id}?studentId={Student}&size=small", source.Links!.DetailUrl);
        result.Status.Should().Be("Queued");
        result.Questions.Should().BeEmpty();
        result.Grade.Should().Be(grade);
        handler.Calls.Should().Be(2);
    }

    [Theory]
    [InlineData("Queued")]
    [InlineData("Failed")]
    public async Task NonCompletedJobs_AllowEmptyQuestions(string status)
    {
        using var handler = new Handler(_ => Response(Job() with { Status = status, Version = 0, Questions = [] }));
        using var http = new HttpClient(handler);
        var result = await CreateClient(http, Options()).GetJobAsync(JobId);
        result.Status.Should().Be(status);
    }

    [Theory]
    [InlineData(400, 400)]
    [InlineData(401, 502)]
    [InlineData(403, 502)]
    [InlineData(404, 404)]
    [InlineData(409, 409)]
    [InlineData(413, 413)]
    [InlineData(415, 415)]
    [InlineData(302, 502)]
    [InlineData(429, 502)]
    [InlineData(500, 502)]
    [InlineData(503, 503)]
    public async Task HttpFailures_AreSafeAndNeverBecomeEmptySuccess(int upstream, int expected)
    {
        using var handler = new Handler(_ => new HttpResponseMessage((HttpStatusCode)upstream)
        {
            Content = new StringContent(Canary), Headers = { Location = new Uri("https://private.invalid/" + Canary) }
        });
        using var http = new HttpClient(handler);
        var failure = await Assert.ThrowsAsync<EmendaFailureException>(() => CreateClient(http, Options()).ListJobsAsync(Student, 1));
        failure.StatusCode.Should().Be(expected);
        failure.ToString().Should().NotContain(Canary).And.NotContain(Secret).And.NotContain("private.invalid");
        failure.PublicMessage.Should().Be("Emenda request could not be completed.");
        failure.InnerException.Should().BeNull();
        handler.Calls.Should().Be(1);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"success\":true}")]
    [InlineData("{\"success\":false,\"data\":[]}")]
    [InlineData("{\"success\":true,\"data\":null}")]
    [InlineData("{\"success\":\"true\",\"data\":[]}")]
    [InlineData("{\"success\":true,\"success\":false,\"data\":[]}")]
    [InlineData("{\"success\":true,\"data\":[{}]}")]
    [InlineData("not-json")]
    public async Task MalformedEnvelopes_AreExplicitFailures(string body)
    {
        using var handler = new Handler(_ => Raw(body));
        using var http = new HttpClient(handler);
        var failure = await Assert.ThrowsAsync<EmendaFailureException>(() => CreateClient(http, Options()).ListJobsAsync(Student, 1));
        failure.StatusCode.Should().Be(502);
    }

    [Theory]
    [InlineData("id")]
    [InlineData("studentId")]
    [InlineData("grade")]
    [InlineData("status")]
    [InlineData("version")]
    [InlineData("createdAt")]
    [InlineData("updatedAt")]
    [InlineData("sources")]
    [InlineData("questions")]
    public async Task PartialJob_IsNotFabricatedFromClrDefaults(string field)
    {
        var node = JsonSerializer.SerializeToNode(Job(), Json)!.AsObject(); node.Remove(field);
        using var handler = new Handler(_ => Response(node));
        using var http = new HttpClient(handler);
        await Assert.ThrowsAsync<EmendaFailureException>(() => CreateClient(http, Options()).GetJobAsync(JobId));
    }

    [Fact]
    public async Task JobReadsOnlyCurrentResultWhenUpstreamIncludesHistory()
    {
        var payload = JsonSerializer.SerializeToNode(Job(), Json)!.AsObject();
        payload["attempt"] = 2;
        payload["versions"] = new JsonArray(new JsonObject { ["version"] = 1, ["actor"] = "old reviewer" });
        using var handler = new Handler(_ => Response(payload));
        using var http = new HttpClient(handler);

        var current = await CreateClient(http, Options()).GetJobAsync(JobId);
        current.Questions.Should().ContainSingle(view => view.Question.Id == QuestionId);
        var result = JsonSerializer.SerializeToNode(current, Json)!.AsObject();
        result.ContainsKey("versions").Should().BeFalse();
        result.ContainsKey("attempt").Should().BeFalse();
    }

    [Fact]
    public async Task FailedLearnerDetailPreservesAttemptsBeyondSelfServiceLimit()
    {
        var payload = JsonSerializer.SerializeToNode(Job(), Json)!.AsObject();
        payload["status"] = "Failed";
        payload["version"] = 0;
        payload["questions"] = new JsonArray();
        payload["attempt"] = 6;
        using var handler = new Handler(_ => Response(payload));
        using var http = new HttpClient(handler);
        var current = await CreateClient(http, Options()).GetJobAsync(JobId);
        current.Attempt.Should().Be(6);
        current.ForSubjects(new HashSet<int> { 1 }).Attempt.Should().BeNull();
    }

    [Fact]
    public async Task IdentityStudentSubjectOutcomeAndOrder_AreValidated()
    {
        var question = Job().Questions[0];
        var wrongRegion = question.Question.Regions[0] with { X0 = 0.2 };
        var invalid = new[]
        {
            Job() with { Id = Guid.NewGuid() }, Job() with { StudentId = "" },
            Job() with { Grade = -1 }, Job() with { Grade = 13 },
            Job() with { Questions = [question with { Question = question.Question with { Subject = 0 } }] },
            Job() with { Questions = [question with { Question = question.Question with { Outcome = "invented" } }] },
            Job() with { Questions = [question with { Images = [question.Images[0] with { Region = wrongRegion }] }] },
            Job() with { Questions = [question with { Question = question.Question with { QuestionNumber = " 1 " } }] },
            Job() with { Questions = [question with { Question = question.Question with { Statement = new string('x', 8001) } }] }
        };
        foreach (var job in invalid)
        {
            using var handler = new Handler(_ => Response(job)); using var http = new HttpClient(handler);
            await Assert.ThrowsAsync<EmendaFailureException>(() => CreateClient(http, Options()).GetJobAsync(JobId));
        }
        using var crossStudent = new Handler(_ => Response(new[] { Job() with { StudentId = "other" } }));
        using var crossHttp = new HttpClient(crossStudent);
        await Assert.ThrowsAsync<EmendaFailureException>(() => CreateClient(crossHttp, Options()).ListJobsAsync(Student, 1));
    }

    [Fact]
    public async Task JsonBudget_RejectsOversizeWithoutReturningTruncatedSuccess()
    {
        using var handler = new Handler(_ => Raw("{\"success\":true,\"data\":[],\"padding\":\"" + new string('x', 8 * 1024 * 1024) + "\"}"));
        using var http = new HttpClient(handler);
        await Assert.ThrowsAsync<EmendaFailureException>(() => CreateClient(http, Options()).ListJobsAsync(Student, 1));
    }

    [Fact]
    public async Task JobListBudget_RejectsMoreThanTwentyJobs()
    {
        using var handler = new Handler(_ => Response(Enumerable.Range(0, 21).Select(_ => Job() with { Id = Guid.NewGuid() }).ToArray()));
        using var http = new HttpClient(handler);
        await Assert.ThrowsAsync<EmendaFailureException>(() => CreateClient(http, Options()).ListJobsAsync(Student, 1));
    }

    [Fact]
    public async Task Images_UseFixedPathsAndVerifyRetainedDigest()
    {
        using var handler = new Handler(request => request.RequestUri!.AbsolutePath.EndsWith(SourceId.ToString())
            ? Image(Png) : Response(Job()));
        using var http = new HttpClient(handler);
        var result = await CreateClient(http, Options()).ReadSourceAsync(JobId, SourceId);
        result.Bytes.Should().Equal(Png); result.ContentType.Should().Be("image/png");
        handler.Calls.Should().Be(2);
    }

    [Theory]
    [InlineData("digest")]
    [InlineData("length")]
    [InlineData("type")]
    public async Task SourceBytesMismatch_IsRejected(string fault)
    {
        using var handler = new Handler(request =>
        {
            if (!request.RequestUri!.AbsolutePath.EndsWith(SourceId.ToString())) return Response(Job());
            var bytes = fault == "length" ? Png[..^1] : Png.ToArray();
            if (fault == "digest") bytes[^1] ^= 1;
            var response = Image(bytes);
            if (fault == "type") response.Content.Headers.ContentType = new MediaTypeHeaderValue("text/html");
            return response;
        });
        using var http = new HttpClient(handler);
        await Assert.ThrowsAsync<EmendaFailureException>(() => CreateClient(http, Options()).ReadSourceAsync(JobId, SourceId));
    }

    [Fact]
    public async Task Crop_UsesCurrentJobAndZeroBasedIndex()
    {
        using var handler = new Handler(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith($"/extractions/{JobId:D}")) return Response(Job());
            path.Should().EndWith($"/questions/{QuestionId:D}/images/1/0");
            return Image(Png);
        });
        using var http = new HttpClient(handler);
        var result = await CreateClient(http, Options()).ReadCropAsync(JobId, QuestionId, 1, 0);
        result.Bytes.Should().Equal(Png); handler.Calls.Should().Be(2);
    }

    [Fact]
    public async Task CropOutOfRange_NeverFetchesBytes()
    {
        using var handler = new Handler(_ => Response(Job()));
        using var http = new HttpClient(handler);
        var error = await Assert.ThrowsAsync<EmendaFailureException>(() => CreateClient(http, Options()).ReadCropAsync(JobId, QuestionId, 1, 1));
        error.StatusCode.Should().Be(404); handler.Calls.Should().Be(1);
    }

    [Fact]
    public async Task Review_RejectsInnerFailureWithoutExposingMessage()
    {
        using var handler = new Handler(_ => Response(new ReviewMistakeItemResult { Success = false, ErrorMessage = Canary }));
        using var http = new HttpClient(handler);
        var error = await Assert.ThrowsAsync<EmendaFailureException>(() => CreateClient(http, Options()).ReviewAsync(JobId, QuestionId, 1, ItemId, 2, "reviewer", null));
        error.StatusCode.Should().Be(409); error.ToString().Should().NotContain(Canary); handler.Calls.Should().Be(1);
    }

    [Fact]
    public async Task Retry_UsesExplicitRequestKeyOnce()
    {
        var key = Guid.NewGuid();
        Task<string>? payload = null;
        using var handler = new Handler(request =>
        {
            request.RequestUri!.AbsolutePath.Should().EndWith($"/{JobId:D}/retry");
            payload = request.Content!.ReadAsStringAsync();
            return Response(Job());
        });
        using var http = new HttpClient(handler);
        await CreateClient(http, Options()).RetryAsync(JobId, key);
        (await payload!).Should().Contain(key.ToString());
        handler.Calls.Should().Be(1);
    }

    [Fact]
    public async Task Start_PostsWithoutBodyAndAcceptsAwaitingAndStartedJobs()
    {
        var status = "Queued";
        using var handler = new Handler(request =>
        {
            request.Method.Should().Be(HttpMethod.Post);
            request.RequestUri!.AbsolutePath.Should().Be($"/prefix/api/intake/extractions/{JobId:D}/start");
            request.Content.Should().BeNull();
            return Response(Job() with { Status = status, Version = 0, Questions = [] });
        });
        using var http = new HttpClient(handler);
        var client = CreateClient(http, Options());
        (await client.StartAsync(JobId)).Status.Should().Be("Queued");
        status = "AwaitingStart";
        (await client.StartAsync(JobId)).Status.Should().Be("AwaitingStart");
        status = "Paused";
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.StartAsync(JobId));
        handler.Calls.Should().Be(3);
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.StartAsync(Guid.Empty));
        handler.Calls.Should().Be(3);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.MethodNotAllowed)]
    [InlineData(HttpStatusCode.NotImplemented)]
    public async Task Start_OnEmendaWithoutTheRoute_IsReportedAsUnavailable(HttpStatusCode status)
    {
        using var handler = new Handler(_ => new HttpResponseMessage(status));
        using var http = new HttpClient(handler);
        var error = await Assert.ThrowsAsync<EmendaFailureException>(() => CreateClient(http, Options()).StartAsync(JobId));
        error.StatusCode.Should().Be(503);
        error.ErrorCode.Should().Be("EMENDA_START_UNAVAILABLE");
    }

    [Fact]
    public async Task InvalidInputs_DoNotMakeRequests()
    {
        using var handler = new Handler(_ => Response(Job())); using var http = new HttpClient(handler);
        var client = CreateClient(http, Options());
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.GetJobAsync(Guid.Empty));
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.ListJobsAsync(Student, 0));
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.ListJobsAsync("", 1));
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.RetryAsync(JobId, Guid.Empty));
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.ReadCropAsync(JobId, QuestionId, 0, 0));
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.ReviewAsync(JobId, QuestionId, 1, ItemId, 3, "reviewer", ""));
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.ReviewAsync(JobId, QuestionId, 0, ItemId, 2, "reviewer", null));
        await Assert.ThrowsAsync<EmendaFailureException>(() => client.ReviewAsync(JobId, QuestionId, 1, ItemId, 2, new string('r', 37), null));
        handler.Calls.Should().Be(0);
    }

    [Fact]
    public async Task CallerCancellation_IsNotDependencyFailure_AndPreventsSending()
    {
        using var handler = new Handler(_ => Response(Job())); using var http = new HttpClient(handler);
        using var source = new CancellationTokenSource(); source.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CreateClient(http, Options()).GetJobAsync(JobId, source.Token));
        handler.Calls.Should().Be(0);
    }

    [Fact]
    public async Task TransportException_IsSanitizedWithoutRetry()
    {
        using var handler = new Handler(_ => throw new HttpRequestException(Canary)); using var http = new HttpClient(handler);
        var error = await Assert.ThrowsAsync<EmendaFailureException>(() => CreateClient(http, Options()).RetryAsync(JobId, Guid.NewGuid()));
        error.StatusCode.Should().Be(503); error.InnerException.Should().BeNull(); error.ToString().Should().NotContain(Canary); handler.Calls.Should().Be(1);
    }

    private static EmendaServiceOptions Options() => new() { Enabled = true, BaseUrl = "https://emenda.invalid/prefix/", ApiKey = Secret };
    private static EmendaHttpClient CreateClient(HttpClient http, EmendaServiceOptions options) => new(http, options, new EmendaStudentAssertionSigner(options));
    [Theory]
    [InlineData(200, true, true, 200, "jobArchived")]
    [InlineData(200, true, true, 200, "jobDeleted")]
    [InlineData(200, true, true, 200)]
    [InlineData(200, false, true, 502)]
    [InlineData(200, true, false, 502)]
    [InlineData(202, true, true, 502)]
    [InlineData(405, true, true, 503)]
    [InlineData(409, false, true, 409)]
    public async Task RemoveMistakeRequiresBoundReceiptAndCompletedCleanup(int status, bool cleaned, bool matchesTarget, int expected, string? terminalFlag = null)
    {
        var job = Job();
        var target = job.Questions.Single();
        using var http = new HttpClient(new AsyncHandler(async request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal($"/api/intake/extractions/{JobId:D}/questions/{QuestionId:D}/remove-mistake", request.RequestUri!.AbsolutePath);
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            Assert.Equal(job.Version, json.RootElement.GetProperty("expectedVersion").GetInt32());
            Assert.Equal(target.ItemId, json.RootElement.GetProperty("itemId").GetGuid());
            Assert.Equal((int)MistakeReviewStatus.PendingReview, json.RootElement.GetProperty("expectedReviewStatus").GetInt32());
            var body = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(new { jobId = JobId, studentId = Student,
                questionId = matchesTarget ? QuestionId : Guid.NewGuid(), itemId = ItemId, version = job.Version + 1, cleanupComplete = cleaned }))!;
            if (terminalFlag != null) body[terminalFlag] = true;
            return Response(body, (HttpStatusCode)status);
        }));
        var client = CreateClient(http, new() { Enabled = true, BaseUrl = "https://fixture.test", ApiKey = Secret });
        var remove = () => client.RemoveMistakeAsync(job, target, default);
        if (expected == 200) Assert.Equal((terminalFlag == "jobArchived", terminalFlag == "jobDeleted"), await remove());
        else Assert.Equal(expected, (await Assert.ThrowsAsync<EmendaFailureException>(remove)).StatusCode);
    }

    [Theory]
    [InlineData(202, "Queued", true, 202)]
    [InlineData(202, "Succeeded", true, 202)]
    [InlineData(202, "Unknown", true, 502)]
    [InlineData(202, "Running", false, 502)]
    [InlineData(200, "Queued", true, 502)]
    [InlineData(405, "Queued", true, 503)]
    [InlineData(409, "Queued", true, 409)]
    public async Task ReanalysisRequiresBoundAdmissionReceipt(int status, string state, bool matchingKey, int expected)
    {
        var job = Job();
        var key = Guid.NewGuid();
        const string instruction = "Read both pages together.";
        using var http = new HttpClient(new AsyncHandler(async request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal($"/api/intake/extractions/{JobId:D}/reanalysis-requests", request.RequestUri!.AbsolutePath);
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            var body = json.RootElement;
            Assert.Equal(key, body.GetProperty("requestKey").GetGuid());
            Assert.Equal(job.Version, body.GetProperty("expectedVersion").GetInt32());
            Assert.Equal(instruction, body.GetProperty("instruction").GetString());
            Assert.Equal(2, Assert.Single(body.GetProperty("allowedSubjects").EnumerateArray()).GetInt32());
            return Response(new { jobId = JobId, studentId = Student, requestKey = matchingKey ? key : Guid.NewGuid(),
                status = state }, (HttpStatusCode)status);
        }));
        var client = CreateClient(http, new() { Enabled = true, TaskReanalysisEnabled = true, BaseUrl = "https://fixture.test", ApiKey = Secret });
        var run = () => client.ReanalyzeAsync(job, job.Version, key, instruction, [2], default);
        if (expected == 202) Assert.Equal(state, await run());
        else Assert.Equal(expected, (await Assert.ThrowsAsync<EmendaFailureException>(run)).StatusCode);
    }

    [Theory]
    [InlineData("current", 202)]
    [InlineData("unknown status", 502)]
    [InlineData("wrong student", 502)]
    [InlineData("wrong question", 502)]
    [InlineData("wrong job", 502)]
    [InlineData("wrong item", 502)]
    [InlineData("wrong key", 502)]
    [InlineData("confirmed concurrently", 409)]
    [InlineData("synchronous response", 502)]
    [InlineData("uncertain", 202)]
    public async Task EditingQuestionSendsOnlyTheTargetAndValidatesTheReceipt(string scenario, int status)
    {
        var job = Job();
        // A question the AI could not judge is a pending mistake and can be adjusted; its judgment must not change.
        if (scenario == "uncertain") job.Questions[0] = job.Questions[0] with { Question = job.Questions[0].Question with { Outcome = "unknown" } };
        var target = job.Questions.Single();
        var key = Guid.NewGuid();
        using var http = new HttpClient(new AsyncHandler(async request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal($"/api/intake/extractions/{JobId:D}/questions/{QuestionId:D}/adjustment-requests", request.RequestUri!.AbsolutePath);
            using var doc = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            Assert.Equal(key, doc.RootElement.GetProperty("requestKey").GetGuid());
            Assert.Equal(job.Version, doc.RootElement.GetProperty("expectedVersion").GetInt32());
            Assert.Equal(target.ItemId, doc.RootElement.GetProperty("itemId").GetGuid());
            Assert.Equal("Include the last line.", doc.RootElement.GetProperty("instruction").GetString());
            Assert.False(doc.RootElement.TryGetProperty("question", out _));
            Assert.False(doc.RootElement.TryGetProperty("questions", out _));
            if (scenario == "confirmed concurrently") return new(System.Net.HttpStatusCode.Conflict);
            return Response(new
            {
                jobId = scenario == "wrong job" ? Guid.NewGuid() : JobId,
                studentId = scenario == "wrong student" ? "another" : Student,
                questionId = scenario == "wrong question" ? Guid.NewGuid() : QuestionId,
                itemId = scenario == "wrong item" ? Guid.NewGuid() : ItemId,
                requestKey = scenario == "wrong key" ? Guid.NewGuid() : key,
                status = scenario == "unknown status" ? "Unknown" : "Queued"
            }, scenario == "synchronous response" ? HttpStatusCode.OK : HttpStatusCode.Accepted);
        }));
        var client = CreateClient(http, new() { Enabled = true, BaseUrl = "https://fixture.test", ApiKey = Secret });
        var update = client.AdjustQuestionAsync(job, target, job.Version, key, "Include the last line.", default);
        if (status == 202) Assert.Equal("Queued", await update);
        else Assert.Equal(status, (await Assert.ThrowsAsync<EmendaFailureException>(() => update)).StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReadsTotalsAndMistakeIdsFromAllSummaryGroups(bool found)
    {
        var job = Job();
        var math = job.Questions.Single() with { Question = job.Questions[0].Question with { Subject = 2 } };
        job.Questions[0] = math;
        var english = math with { Question = math.Question with { Id = Guid.NewGuid(), Subject = 3 } };
        job.Questions.Add(english);
        var count = found ? 1 : 0;
        using var http = new HttpClient(new Handler(req =>
        {
            Assert.Equal(HttpMethod.Get, req.Method);
            Assert.Equal($"/prefix/api/intake/extractions/{job.Id:D}/summary", req.RequestUri!.AbsolutePath);
            return Response(new { job.Id, job.Status, job.Version, groups = new[] {
                new { summary = new { subject = 2, total = 4, incorrect = count }, mistakes = found ? new[] { new { questionId = math.Question.Id } } : [] },
                new { summary = new { subject = 3, total = 2, incorrect = count }, mistakes = found ? new[] { new { questionId = english.Question.Id } } : [] } } });
        }));
        var client = CreateClient(http, Options());
        var result = await client.WithResultSummaryAsync(job, default);
        Assert.Equal(new EmendaResultCounts(6, found ? 2 : 0, 0, 0, found ? 2 : 0), result.Summary);
        Assert.Equal(found ? new[] { math.Question.Id, english.Question.Id } : [], result.Questions.Select(q => q.Question.Id).ToArray());
        foreach (var (subject, total, target) in new[] { (2, 4, math), (3, 2, english) })
        {
            var scoped = await client.WithResultSummaryAsync(job, default, new HashSet<int> { subject });
            Assert.Equal(new EmendaResultCounts(total, count, 0, 0, count), scoped.Summary);
            Assert.Equal(found ? new[] { target.Question.Id } : [], scoped.Questions.Select(q => q.Question.Id).ToArray());
            Assert.Empty(scoped.Sources); // Both subject groups use the same original.
        }
    }

    [Theory]
    [InlineData(true, false, false, 2)]
    [InlineData(false, false, false, 1)]
    [InlineData(false, true, false, 2)]
    [InlineData(true, true, false, 3)]
    [InlineData(true, true, true, 2)]
    public async Task EachListedMistakeCountsOnce(bool hasIncorrect, bool hasUnknown, bool requestedRemoved, int expectedCount)
    {
        var job = Job();
        var correct = job.Questions.Single() with {
            ItemDeleted = requestedRemoved,
            Question = job.Questions[0].Question with {
                Id = Guid.NewGuid(), Outcome = "correct", QuestionNumber = "6", IncludedByRequest = true }
        };
        if (!hasIncorrect) job.Questions.Clear();
        job.Questions.Add(correct);
        if (hasUnknown)
        {
            var source = Job().Questions.Single();
            job.Questions.Add(source with {
                ItemId = Guid.NewGuid(),
                Question = source.Question with { Id = Guid.NewGuid(), Outcome = "unknown", StudentAnswer = null, Evidence = "" }
            });
        }
        var wire = JsonSerializer.SerializeToNode(job, Json)!;
        // Emenda sends includedByRequest on the nested question.
        foreach (var row in wire["questions"]!.AsArray()) row!.AsObject().Remove("includedByRequest");
        using var http = new HttpClient(new Handler(req => req.RequestUri!.AbsolutePath.EndsWith("/summary")
            ? Response(new { job.Id, job.Status, job.Version, groups = new[] { new {
                summary = new { subject = 1, total = 6, incorrect = hasIncorrect ? 1 : 0 },
                mistakes = job.Questions.Select(q => new { questionId = q.Question.Id, includedByRequest = q.IncludedByRequest }) } } })
            : Response(wire)));
        var client = CreateClient(http, Options());
        var result = await client.WithResultSummaryAsync(await client.GetJobAsync(JobId), default);
        Assert.Equal(new EmendaResultCounts(6, hasIncorrect ? 1 : 0, hasUnknown ? 1 : 0, requestedRemoved ? 0 : 1, expectedCount), result.Summary);
        Assert.Equal(expectedCount, result.Questions.Count);
        Assert.DoesNotContain(result.Questions, q => q.ItemDeleted);
        Assert.Equal(hasUnknown, result.Questions.Any(q => q.Question.Outcome == "unknown"));
        if (requestedRemoved)
        {
            Assert.DoesNotContain(result.Questions, q => q.IncludedByRequest);
        }
        else
        {
            var requested = Assert.Single(result.Questions, q => q.IncludedByRequest);
            Assert.Equal("6", requested.Question.QuestionNumber);
            Assert.Equal("correct", requested.Question.Outcome);
        }
    }

    [Theory]
    [InlineData("stale")]
    [InlineData("foreign")]
    [InlineData("invalid count")]
    [InlineData("wrong group subject")]
    public async Task RejectsInconsistentUploadSummary(string scenario)
    {
        var job = Job();
        using var http = new HttpClient(new Handler(_ => Response(new { job.Id, job.Status,
            version = scenario == "stale" ? job.Version + 1 : job.Version,
            groups = new[] { new { summary = new { subject = scenario == "wrong group subject" ? 2 : 1, total = 1, incorrect = scenario == "invalid count" ? 0 : 1 },
                mistakes = new[] { new { questionId = scenario == "foreign" ? Guid.NewGuid() : QuestionId } } } } })));
        await Assert.ThrowsAsync<EmendaFailureException>(() => CreateClient(http, Options()).WithResultSummaryAsync(job, default));
    }

    [Fact]
    public void SubjectProjectionHidesSharedOriginalButKeepsTheAssignedQuestionAndItsCrop()
    {
        var job = Job();
        var own = job.Questions.Single();
        var other = own with { Question = own.Question with { Id = Guid.NewGuid(), Subject = 2 } };
        var mixed = job with { Questions = [own, other] };

        var projected = mixed.ForSubjects(new HashSet<int> { 1 });

        projected.Questions.Should().Equal(own);
        projected.Sources.Should().BeEmpty();
        job.ForSubjects(new HashSet<int> { 1 }).Sources.Should().Equal(job.Sources);
    }

    private static EmendaJob Job()
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Png));
        var region = new EmendaRegion(SourceId, 0, 0, 1, 1);
        var question = new EmendaQuestion(QuestionId, "<b>1(a)</b>", 1, "statement", "student answer", "reference", "explanation", "incorrect", "evidence", [region]);
        return new EmendaJob(JobId, Student, 7, "Succeeded", 1, null, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow,
            [new EmendaSource(SourceId, "private/source.png", "image/png", Png.Length, hash, 1, 1, null)],
            [new EmendaQuestionView(question, ItemId, false, [new EmendaCrop("private/crop.png", 1, 1, SourceId, region, Png.Length, hash)])]);
    }
    private static HttpResponseMessage Response(object data, HttpStatusCode status = HttpStatusCode.OK) => Raw(JsonSerializer.Serialize(new { success = true, data }, Json), status);
    private static HttpResponseMessage Raw(string body, HttpStatusCode status = HttpStatusCode.OK) => new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    private static HttpResponseMessage Image(byte[] bytes) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) { Headers = { ContentType = new MediaTypeHeaderValue("image/png") } } };
    private sealed class AsyncHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return respond(request);
        }
    }
    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++; return Task.FromResult(respond(request));
        }
    }
}
