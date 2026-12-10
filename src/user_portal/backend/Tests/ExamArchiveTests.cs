using System.Net;
using System.Net.Http.Json;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Xunit;

namespace WebApi.Tests;

[Collection("AI Tutor environment")]
public sealed class ExamArchiveTests
{
    [Fact]
    public async Task DeniesForeignStudentAndForwardsOnePageToEmenda()
    {
        using var factory = new AiTutorFactory();
        var student = Guid.NewGuid();
        factory.Students.Add(new StudentInfo { Id = student.ToString() });
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        using var bytes = new ByteArrayContent([1, 2, 3]);
        bytes.Headers.ContentType = new("image/png");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsync($"/api/students/{Guid.NewGuid()}/worksheet-pages", bytes)).StatusCode);
        Assert.Empty(factory.Emenda.Invocations);
        factory.Emenda.Setup(c => c.CollectionAsync(student, HttpMethod.Put, "worksheet-pages", It.IsAny<HttpContent>(),
            false, It.IsAny<CancellationToken>())).Returns(async (Guid _, HttpMethod _, string _, HttpContent body, bool _, CancellationToken ct) =>
        {
            Assert.Equal("image/png", body.Headers.ContentType?.MediaType);
            Assert.Equal(new byte[] { 1, 2, 3 }, await body.ReadAsByteArrayAsync(ct));
            return new EmendaCollectionResponse("{}"u8.ToArray(), "application/json");
        });
        (await client.PutAsync($"/api/students/{student}/worksheet-pages", bytes)).EnsureSuccessStatusCode();
        Assert.Single(factory.Emenda.Invocations);
        Assert.Empty(factory.Originals.Calls);
    }
}
