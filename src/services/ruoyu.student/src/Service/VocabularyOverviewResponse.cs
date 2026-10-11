using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Service;

internal sealed record VocabularyOverviewResponse(bool Success, VocabularyOverviewResponse.DataDto Data)
{
    internal sealed record DataDto(Guid StudentId, DateTimeOffset RequestNow, DateOnly LocalDate,
        int TzOffsetMinutes, int VocabularySize, VocabularyOverviewStages Stages, int DueReviews, PlanDto? Plan);

    internal sealed record PlanDto(Guid Id, Guid StudentId, string BookId, List<string>? UnitIds,
        int DailyNewWords, string Controller, Guid? ControllerTeacherId, string Status, DateOnly StartDate,
        int TotalWords, int Version, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

    public static VocabularyOverviewResponse From(VocabularyOverview overview)
    {
        var plan = overview.Plan;
        return new(true, new DataDto(overview.StudentId, overview.RequestNow, overview.LocalDate,
            overview.TzOffsetMinutes, overview.VocabularySize, overview.Stages, overview.DueReviews,
            plan is null ? null : new PlanDto(plan.Id, plan.StudentId, plan.BookId, plan.UnitIds,
                plan.DailyNewWords, plan.Controller.ToString(), plan.ControllerTeacherId, plan.Status.ToString(),
                plan.StartDate, plan.TotalWords, plan.Version, plan.CreatedAt, plan.UpdatedAt)));
    }
}
