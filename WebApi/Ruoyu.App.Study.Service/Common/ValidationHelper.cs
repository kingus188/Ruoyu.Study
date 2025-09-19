using Microsoft.AspNetCore.Mvc;
using Ruoyu.App.Service.Injection;

namespace Ruoyu.App.Study.Service.Common;

internal static class ValidationHelper
{
    internal static ActionResult ValidateGradeAndSubject(int grade, int subject)
    {
        // Validate grade using GradeProvider's Min/Max
        if (grade is < GradeProvider.Min or > GradeProvider.Max)
        {
            return new BadRequestObjectResult($"Grade must be between {GradeProvider.Min} and {GradeProvider.Max}.");
        }

        if (subject < SubjectProvider.Min || subject > SubjectProvider.Max)
        {
            return new BadRequestObjectResult($"Subject must be between {SubjectProvider.Min} and {SubjectProvider.Max}.");
        }

        // If both checks pass
        return null;
    }

    /// <summary>
    /// Validates question ID parameter
    /// </summary>
    /// <param name="id">Question ID to validate</param>
    /// <returns>ActionResult with validation errors or null if validation passes</returns>
    internal static ActionResult ValidateQuestionId(string id)
    {
        return string.IsNullOrWhiteSpace(id) ? new BadRequestObjectResult("Question ID is required") : null;
    }

    /// <summary>
    /// Validates pagination parameters
    /// </summary>
    /// <param name="pageNumber">Page number to validate</param>
    /// <param name="pageSize">Page size to validate</param>
    /// <returns>ActionResult with validation errors or null if validation passes</returns>
    internal static ActionResult ValidatePage30(int pageNumber, int pageSize)
    {
        if (pageNumber < 1)
        {
            return new BadRequestObjectResult("Page number must be greater than 0");
        }

        if (pageSize < 1)
        {
            return new BadRequestObjectResult("Page size must be greater than 0");
        }

        if (pageSize > 30)
        {
            return new BadRequestObjectResult($"Page size cannot exceed 30");
        }

        return null;
    }
}