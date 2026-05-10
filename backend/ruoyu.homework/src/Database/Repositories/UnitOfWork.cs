using System.Threading.Tasks;
using Ruoyu.Study.Homework.Domain.Repositories;

namespace Ruoyu.Study.Homework.Database.Repositories;

public class UnitOfWork : IUnitOfWork
{
    private readonly HomeworkDbContext _dbContext;

    public UnitOfWork(HomeworkDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<int> SaveChangesAsync()
    {
        return await _dbContext.SaveChangesAsync();
    }
}
