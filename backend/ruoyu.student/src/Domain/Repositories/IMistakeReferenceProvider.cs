using System.Collections.Generic;
using System.Threading.Tasks;

namespace Ruoyu.Study.Student.Domain.Repositories;

public interface IMistakeReferenceProvider
{
    Task<HashSet<string>> GetAllReferencedImagePathsAsync();
}
