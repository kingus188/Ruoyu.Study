using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Database.Repositories;

public class UnitOfWork : IUnitOfWork
{
    private readonly StudentDbContext _dbContext;

    public UnitOfWork(StudentDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public void DiscardChanges() => _dbContext.ChangeTracker.Clear();

    public async Task<int> SaveChangesAsync()
    {
        try { return await _dbContext.SaveChangesAsync().ConfigureAwait(false); }
        catch { DiscardChanges(); throw; }
    }
}
