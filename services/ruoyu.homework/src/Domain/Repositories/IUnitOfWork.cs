using System.Threading.Tasks;

namespace Ruoyu.Study.Homework.Domain.Repositories;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync();
}
