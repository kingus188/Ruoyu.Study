using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;

namespace WebApi.Services;

/// <summary>
/// User Portal authorization boundary for student-scoped requests.
/// It resolves the students accessible to the authenticated account and verifies that the
/// client-selected studentId belongs to that set. The BFF forwards only the verified ID.
/// </summary>
public sealed class StudentAuthorizationService
{
    private readonly IStudentInfoFetcher _studentInfoFetcher;
    private readonly ILogger<StudentAuthorizationService> _logger;

    public StudentAuthorizationService(
        IStudentInfoFetcher studentInfoFetcher,
        ILogger<StudentAuthorizationService> logger)
    {
        _studentInfoFetcher = studentInfoFetcher;
        _logger = logger;
    }

    /// <summary>
    /// Resolves the authenticated account ID from ClaimTypes.NameIdentifier or "sub".
    /// </summary>
    public static string? GetAccountId(ClaimsPrincipal user)
    {
        return user.FindFirst(ClaimTypes.NameIdentifier)?.Value
               ?? user.FindFirst("sub")?.Value;
    }

    /// <summary>
    /// Verifies that the authenticated account may access the requested student.
    /// Returns the canonical server-side student ID, or null when access must be denied.
    /// </summary>
    public async Task<string?> ValidateAsync(
        ClaimsPrincipal user,
        string? requestedStudentId,
        CancellationToken cancellationToken)
        => (await ResolveAsync(user, requestedStudentId, cancellationToken))?.Id;

    /// <summary>Returns trusted student fields after the same ownership check.</summary>
    public async Task<StudentInfo?> ResolveAsync(
        ClaimsPrincipal user,
        string? requestedStudentId,
        CancellationToken cancellationToken)
    {
        var accountId = GetAccountId(user);
        if (string.IsNullOrWhiteSpace(accountId))
        {
            _logger.LogWarning("StudentAuthorization: missing account id in claims");
            return null;
        }

        List<StudentInfo> allowedStudents;
        try
        {
            allowedStudents = await _studentInfoFetcher.FetchAsync(accountId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                "Student authorization failed because the student information service was unavailable; access denied. ErrorType={ErrorType}",
                exception.GetType().Name);
            return null;
        }

        var allowedIds = allowedStudents.Select(s => s.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(requestedStudentId))
        {
            _logger.LogWarning("Student authorization denied because the request did not include a student ID");
            return null;
        }

        if (!allowedIds.Contains(requestedStudentId))
        {
            _logger.LogWarning("Student authorization denied because the requested student is not accessible");
            return null;
        }

        // Return the canonical server-side ID to avoid forwarding client casing differences.
        var canonical = allowedStudents.First(s =>
            string.Equals(s.Id, requestedStudentId, StringComparison.OrdinalIgnoreCase));
        return canonical;
    }

    /// <summary>
    /// Builds the stable 403 response used by Homework BFF endpoints.
    /// </summary>
    public static IActionResult Forbidden(string message)
        => new ObjectResult(new { success = false, errorCode = "HOMEWORK_FORBIDDEN", message })
        {
            StatusCode = 403,
        };

    /// <summary>
    /// Builds the stable 403 response used by student-owned upload and mistake endpoints.
    /// </summary>
    public static IActionResult StudentForbidden()
        => new ObjectResult(new { success = false, errorCode = "STUDENT_FORBIDDEN", message = "无权访问该学生的数据" })
        {
            StatusCode = 403,
        };
}
