using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Ruoyu.Study.Common.Constants;
using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace Ruoyu.Study.PortalAuthBff.Shared.Controllers;

/// <summary>
/// Shared <c>GET api/enum-options</c> endpoint. Differences between portals are driven by
/// <see cref="EnumOptionsSettings"/>: <c>IncludeClassifications</c> controls whether the
/// <c>classifications</c> group is returned (user_portal only), and
/// <c>UseFullGradeDisplayNames</c> controls whether grades use <c>FullDisplayNames</c>
/// ("小学一年级", user_portal) or <c>DisplayNames</c> ("一年级", teacher/assistant).
/// Response keys are camelCase to match the teacher/assistant convention.
/// </summary>
[Route("api/enum-options")]
[ApiController]
public class EnumOptionsController : ControllerBase
{
    private static readonly List<EnumOption> UploadStatuses = UploadStatusConstants.EnglishNames
        .Select(kvp => new EnumOption(kvp.Key, kvp.Value, UploadStatusConstants.DisplayNames[kvp.Key]))
        .ToList();

    private static readonly List<EnumOption> GradesShort = GradeConstants.EnglishNames
        .Select(kvp => new EnumOption(kvp.Key, kvp.Value, GradeConstants.DisplayNames[kvp.Key]))
        .ToList();

    private static readonly List<EnumOption> GradesFull = GradeConstants.EnglishNames
        .Select(kvp => new EnumOption(kvp.Key, kvp.Value, GradeConstants.FullDisplayNames[kvp.Key]))
        .ToList();

    private static readonly List<EnumOption> Subjects = SubjectConstants.EnglishNames
        .Select(kvp => new EnumOption(kvp.Key, kvp.Value, SubjectConstants.DisplayNames[kvp.Key]))
        .ToList();

    private static readonly List<EnumOption> Classifications = ClassificationConstants.EnglishNames
        .Select(kvp => new EnumOption(kvp.Key, kvp.Value, ClassificationConstants.DisplayNames[kvp.Key]))
        .ToList();

    private static readonly List<EnumOption> ReviewStatuses = ReviewStatusConstants.EnglishNames
        .Select(kvp => new EnumOption(kvp.Key, kvp.Value, ReviewStatusConstants.DisplayNames[kvp.Key]))
        .ToList();

    private readonly EnumOptionsSettings _settings;

    public EnumOptionsController(IOptions<EnumOptionsSettings> options)
    {
        _settings = options.Value;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult GetAll()
    {
        var grades = _settings.UseFullGradeDisplayNames ? GradesFull : GradesShort;

        if (_settings.IncludeClassifications)
        {
            return Ok(new
            {
                uploadStatuses = UploadStatuses,
                grades,
                subjects = Subjects,
                classifications = Classifications,
                reviewStatuses = ReviewStatuses,
            });
        }

        return Ok(new
        {
            uploadStatuses = UploadStatuses,
            grades,
            subjects = Subjects,
            reviewStatuses = ReviewStatuses,
        });
    }
}
