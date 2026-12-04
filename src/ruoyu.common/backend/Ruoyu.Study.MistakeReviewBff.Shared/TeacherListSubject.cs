using Microsoft.Extensions.Primitives;

namespace Ruoyu.Study.MistakeReviewBff.Shared;

public static class TeacherListSubject
{
    // The services paginate one subject at a time. An omitted filter opens the first assigned subject.
    public static bool TrySelect(IReadOnlyCollection<int> allowed, StringValues requested, out int subject)
    {
        subject = allowed.Where(id => id is >= 1 and <= 9).Order().FirstOrDefault();
        if (StringValues.IsNullOrEmpty(requested)) return subject != 0;
        return requested.Count == 1 && int.TryParse(requested[0], out subject)
            && subject is >= 1 and <= 9 && allowed.Contains(subject);
    }
}
