using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Database.Repositories;

internal class StudentProfileRepository : IStudentProfileRepository
{
    private readonly StudentDbContext _dbContext;

    public StudentProfileRepository(StudentDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(StudentProfileModel model)
    {
        var entity = new StudentProfileEntity
        {
            Id = model.Id,
            Name = model.Name,
            Grade = model.Grade,
            CreatedAt = model.CreatedAt,
            UpdatedAt = model.UpdatedAt
        };
        await _dbContext.StudentProfiles.AddAsync(entity).ConfigureAwait(false);
    }

    public async Task<StudentProfileModel?> GetByIdAsync(Guid id)
    {
        var entity = await _dbContext.StudentProfiles.FindAsync(id).ConfigureAwait(false);
        if (entity == null) return null;

        return new StudentProfileModel
        {
            Id = entity.Id,
            Name = entity.Name,
            Grade = entity.Grade,
            CreatedAt = entity.CreatedAt,
            UpdatedAt = entity.UpdatedAt
        };
    }

    public async Task<bool> UpdateAsync(StudentProfileModel model)
    {
        var entity = await _dbContext.StudentProfiles.FindAsync(model.Id).ConfigureAwait(false);
        if (entity == null) return false;

        entity.Name = model.Name;
        entity.Grade = model.Grade;
        entity.UpdatedAt = model.UpdatedAt;
        return true;
    }
}
