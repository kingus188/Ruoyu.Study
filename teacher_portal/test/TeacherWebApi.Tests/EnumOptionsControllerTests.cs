using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Xunit;
using Ruoyu.Study.Common.Constants;
using TeacherWebApi.Controllers;
using TeacherWebApi.Models;

namespace TeacherWebApi.Tests;

public class EnumOptionsControllerTests
{
    private readonly EnumOptionsController _controller;

    public EnumOptionsControllerTests()
    {
        _controller = new EnumOptionsController();
    }

    [Fact]
    public void GetAll_ShouldReturnAllOptions()
    {
        // Act
        var result = _controller.GetAll() as OkObjectResult;

        // Assert
        result.Should().NotBeNull();
        result.StatusCode.Should().Be(200);
        var value = result.Value;
        value.Should().NotBeNull();
    }

    [Fact]
    public void GetAll_ShouldContainUploadStatuses()
    {
        // Act
        var result = _controller.GetAll() as OkObjectResult;
        var value = result.Value;

        // Assert
        value.GetType().GetProperty("uploadStatuses").GetValue(value).Should().NotBeNull();
        var uploadStatuses = value.GetType().GetProperty("uploadStatuses").GetValue(value) as List<EnumOption>;
        uploadStatuses.Should().NotBeNull();
        uploadStatuses.Count.Should().BeGreaterThan(0);
    }

    [Fact]
    public void GetAll_ShouldContainGrades()
    {
        // Act
        var result = _controller.GetAll() as OkObjectResult;
        var value = result.Value;

        // Assert
        value.GetType().GetProperty("grades").GetValue(value).Should().NotBeNull();
        var grades = value.GetType().GetProperty("grades").GetValue(value) as List<EnumOption>;
        grades.Should().NotBeNull();
        grades.Count.Should().BeGreaterThan(0);
    }

    [Fact]
    public void GetAll_ShouldContainSubjects()
    {
        // Act
        var result = _controller.GetAll() as OkObjectResult;
        var value = result.Value;

        // Assert
        value.GetType().GetProperty("subjects").GetValue(value).Should().NotBeNull();
        var subjects = value.GetType().GetProperty("subjects").GetValue(value) as List<EnumOption>;
        subjects.Should().NotBeNull();
        subjects.Count.Should().BeGreaterThan(0);
    }

    [Fact]
    public void GetAll_ShouldContainReviewStatuses()
    {
        // Act
        var result = _controller.GetAll() as OkObjectResult;
        var value = result.Value;

        // Assert
        value.GetType().GetProperty("reviewStatuses").GetValue(value).Should().NotBeNull();
        var reviewStatuses = value.GetType().GetProperty("reviewStatuses").GetValue(value) as List<EnumOption>;
        reviewStatuses.Should().NotBeNull();
        reviewStatuses.Count.Should().BeGreaterThan(0);
    }

    [Fact]
    public void GetAll_ShouldContainErrorTypes()
    {
        // Act
        var result = _controller.GetAll() as OkObjectResult;
        var value = result.Value;

        // Assert
        value.GetType().GetProperty("errorTypes").GetValue(value).Should().NotBeNull();
        var errorTypes = value.GetType().GetProperty("errorTypes").GetValue(value) as List<EnumOption>;
        errorTypes.Should().NotBeNull();
        errorTypes.Count.Should().BeGreaterThan(0);
    }
}
