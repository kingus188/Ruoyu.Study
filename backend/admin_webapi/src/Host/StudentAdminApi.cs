using Microsoft.AspNetCore.Http.HttpResults;
using Admin.WebApi.Models;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Services;

namespace Admin.WebApi;

internal static class StudentAdminApi
{
    private const string GroupPath = "/api/admin";
    private const string AppIdHeader = "X-Admin-AppId";
    private const string AppSecretHeader = "X-Admin-AppSecret";

    public static void MapStudentAdminApi(this WebApplication app, int adminApiPort)
    {
        var group = app.MapGroup(GroupPath);

        group.AddEndpointFilterFactory((_, next) => invocationContext =>
            ValidateRequestAsync(invocationContext, next, adminApiPort));

        var students = group.MapGroup("/students");

        students.MapGet("", ListStudentsAsync);
        students.MapGet("{studentId:guid}", GetStudentAsync);
        students.MapPost("", CreateStudentAsync);
        students.MapPut("{studentId:guid}", UpdateStudentAsync);
        students.MapDelete("{studentId:guid}", DeleteStudentAsync);

        students.MapGet("{studentId:guid}/accounts", GetIdentityAccountsByStudentIdAsync);
        students.MapPost("{studentId:guid}/accounts", LinkIdentityAccountToStudentAsync);
        students.MapDelete("{studentId:guid}/accounts/{accountId:guid}", UnlinkIdentityAccountFromStudentAsync);

        group.MapGet("accounts/{accountId:guid}/students", GetStudentsByIdentityAccountIdAsync);
    }

    private static async ValueTask<object?> ValidateRequestAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next,
        int adminApiPort)
    {
        var httpContext = context.HttpContext;
        if (httpContext.Connection.LocalPort != adminApiPort)
            return TypedResults.NotFound();

        var appId = httpContext.Request.Headers[AppIdHeader].ToString();
        var appSecret = httpContext.Request.Headers[AppSecretHeader].ToString();
        if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(appSecret))
            return TypedResults.Unauthorized();

        var credentials = httpContext.RequestServices.GetRequiredService<AdminCredentials>();
        if (appId != credentials.AppId || !BCrypt.Net.BCrypt.Verify(appSecret, credentials.AppSecret))
            return TypedResults.Json(new ErrorResponse("Invalid admin credentials"), statusCode: StatusCodes.Status401Unauthorized);

        return await next(context);
    }

    private static bool IsValidGuid(string value) => Guid.TryParse(value, out _);

    private static async Task<Ok<PagedResponse<StudentDto>>> ListStudentsAsync(
        string? name,
        int? grade,
        int? page,
        int? pageSize,
        StudentProfileDomainService profileService)
    {
        var normalizedPage = page.GetValueOrDefault(1) < 1 ? 1 : page.GetValueOrDefault(1);
        var normalizedPageSize = Math.Clamp(pageSize.GetValueOrDefault(20), 1, 100);

        var (items, totalCount) = await profileService.ListAsync(
            string.IsNullOrWhiteSpace(name) ? null : name,
            grade,
            normalizedPage,
            normalizedPageSize).ConfigureAwait(false);

        var dtos = items.Select(ToDto).ToList();
        return TypedResults.Ok(new PagedResponse<StudentDto>(dtos, totalCount, normalizedPage, normalizedPageSize));
    }

    private static async Task<Results<Ok<StudentDto>, NotFound<ErrorResponse>>> GetStudentAsync(
        Guid studentId,
        StudentProfileDomainService profileService)
    {
        var model = await profileService.GetByIdAsync(studentId).ConfigureAwait(false);
        if (model == null)
            return TypedResults.NotFound(new ErrorResponse("Student not found."));

        return TypedResults.Ok(ToDto(model));
    }

    private static async Task<Results<Ok<StudentDto>, BadRequest<ErrorResponse>>> CreateStudentAsync(
        CreateStudentRequest request,
        StudentProfileDomainService profileService)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return TypedResults.BadRequest(new ErrorResponse("Name is required."));

        if (request.IdentityAccountIds == null || request.IdentityAccountIds.Count == 0)
            return TypedResults.BadRequest(new ErrorResponse("At least one Identity Account ID is required."));

        var invalidIds = request.IdentityAccountIds.Where(id => !IsValidGuid(id)).ToList();
        if (invalidIds.Count > 0)
            return TypedResults.BadRequest(new ErrorResponse($"Invalid Identity Account ID format: {string.Join(", ", invalidIds)}"));

        var model = await profileService.CreateAsync(request.Name.Trim(), request.Grade, request.IdentityAccountIds).ConfigureAwait(false);
        return TypedResults.Ok(ToDto(model));
    }

    private static async Task<Results<Ok<OperationResponse>, NotFound<ErrorResponse>, BadRequest<ErrorResponse>>> UpdateStudentAsync(
        Guid studentId,
        UpdateStudentRequest request,
        StudentProfileDomainService profileService)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return TypedResults.BadRequest(new ErrorResponse("Name is required."));

        if (request.IdentityAccountIds != null)
        {
            var invalidIds = request.IdentityAccountIds.Where(id => !IsValidGuid(id)).ToList();
            if (invalidIds.Count > 0)
                return TypedResults.BadRequest(new ErrorResponse($"Invalid Identity Account ID format: {string.Join(", ", invalidIds)}"));
        }

        var result = await profileService.UpdateAsync(studentId, request.Name.Trim(), request.Grade, request.IdentityAccountIds).ConfigureAwait(false);
        if (!result)
            return TypedResults.NotFound(new ErrorResponse("Student not found."));

        return TypedResults.Ok(new OperationResponse(true, "Student updated successfully."));
    }

    private static async Task<Results<Ok<OperationResponse>, NotFound<ErrorResponse>>> DeleteStudentAsync(
        Guid studentId,
        StudentProfileDomainService profileService)
    {
        var result = await profileService.DeleteAsync(studentId).ConfigureAwait(false);
        if (!result)
            return TypedResults.NotFound(new ErrorResponse("Student not found."));

        return TypedResults.Ok(new OperationResponse(true, "Student deleted."));
    }

    private static async Task<Ok<IReadOnlyList<string>>> GetIdentityAccountsByStudentIdAsync(
        Guid studentId,
        StudentUserMappingDomainService mappingService)
    {
        var accountIds = await mappingService.GetUserIdsByStudentIdAsync(studentId).ConfigureAwait(false);
        return TypedResults.Ok((IReadOnlyList<string>)accountIds);
    }

    private static async Task<Results<Ok<OperationResponse>, NotFound<ErrorResponse>, BadRequest<ErrorResponse>>> LinkIdentityAccountToStudentAsync(
        Guid studentId,
        LinkUserRequest request,
        StudentUserMappingDomainService mappingService)
    {
        if (string.IsNullOrWhiteSpace(request.IdentityAccountId))
            return TypedResults.BadRequest(new ErrorResponse("Identity Account ID is required."));

        if (!IsValidGuid(request.IdentityAccountId))
            return TypedResults.BadRequest(new ErrorResponse("Invalid Identity Account ID format. Must be a valid GUID."));

        var result = await mappingService.LinkUserAsync(studentId, request.IdentityAccountId).ConfigureAwait(false);
        if (!result)
            return TypedResults.NotFound(new ErrorResponse("Student not found or account already linked."));

        return TypedResults.Ok(new OperationResponse(true, "Identity account linked to student successfully."));
    }

    private static async Task<Results<Ok<OperationResponse>, NotFound<ErrorResponse>, BadRequest<ErrorResponse>>> UnlinkIdentityAccountFromStudentAsync(
        Guid studentId,
        Guid accountId,
        StudentUserMappingDomainService mappingService)
    {
        var result = await mappingService.UnlinkUserAsync(studentId, accountId.ToString()).ConfigureAwait(false);
        if (!result)
            return TypedResults.NotFound(new ErrorResponse("Student/mapping not found, or student must have at least one linked account."));

        return TypedResults.Ok(new OperationResponse(true, "Identity account unlinked from student."));
    }

    private static async Task<Ok<IReadOnlyList<StudentDto>>> GetStudentsByIdentityAccountIdAsync(
        Guid accountId,
        StudentUserMappingDomainService mappingService)
    {
        var profiles = await mappingService.GetStudentsByUserIdAsync(accountId.ToString()).ConfigureAwait(false);
        var dtos = profiles.Select(ToDto).ToList();
        return TypedResults.Ok((IReadOnlyList<StudentDto>)dtos);
    }

    private static StudentDto ToDto(StudentProfileModel model) => new(
        model.Id.ToString(),
        model.Name,
        model.Grade,
        model.UserIds,
        new DateTimeOffset(model.CreatedAt).ToUnixTimeSeconds(),
        new DateTimeOffset(model.UpdatedAt).ToUnixTimeSeconds());
}
