using Ruoyu.Infrastructure.Study.Database.Entity.Student;

namespace Ruoyu.Domain.Study;

public static class Task
{
    public static bool NeedsGrading(this TaskItemView self)
    {
        return self.SubmissionDate.HasValue
            && (self.GradingDate.HasValue == false || self.SubmissionDate.Value > self.GradingDate);
    }
}