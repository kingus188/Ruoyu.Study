using System.Threading.Tasks;

namespace Ruoyu.Study.Student.Domain.Repositories;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync();
    void DiscardChanges();
}
