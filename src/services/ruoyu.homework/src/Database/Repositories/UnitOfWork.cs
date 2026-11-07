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
        try { return await _dbContext.SaveChangesAsync(); }
        catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
        {
            throw new Ruoyu.Study.Homework.Domain.Services.HomeworkValidationException(
                "HOMEWORK_CONFLICT", "Homework changed; reload before trying again");
        }
    }
}
