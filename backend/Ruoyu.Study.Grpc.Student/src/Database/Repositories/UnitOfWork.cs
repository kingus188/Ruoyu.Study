using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Database.Repositories;

internal class UnitOfWork : IUnitOfWork
{
    private readonly StudentDbContext _dbContext;

    public UnitOfWork(StudentDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<int> SaveChangesAsync()
    {
        return await _dbContext.SaveChangesAsync().ConfigureAwait(false);
    }
}
