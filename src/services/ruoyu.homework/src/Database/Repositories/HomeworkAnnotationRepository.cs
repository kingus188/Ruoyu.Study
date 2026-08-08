using Mapster;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Homework.Database.Entities;
using Ruoyu.Study.Homework.Domain.Models;
using Ruoyu.Study.Homework.Domain.Repositories;

namespace Ruoyu.Study.Homework.Database.Repositories;

public class HomeworkAnnotationRepository : IHomeworkAnnotationRepository
{
    private readonly HomeworkDbContext _dbContext;
    public HomeworkAnnotationRepository(HomeworkDbContext dbContext) => _dbContext = dbContext;

    public async Task<List<HomeworkAnnotationModel>> GetByHomeworkIdAsync(Guid homeworkId)
        => (await _dbContext.HomeworkAnnotations.AsNoTracking().Include(x => x.Revisions)
            .Where(x => x.HomeworkId == homeworkId).ToListAsync()).Adapt<List<HomeworkAnnotationModel>>();

    public async Task<HomeworkAnnotationModel?> GetByHomeworkAndSourceAsync(Guid homeworkId, string sourceImagePath)
        => (await _dbContext.HomeworkAnnotations.Include(x => x.Revisions)
            .SingleOrDefaultAsync(x => x.HomeworkId == homeworkId && x.SourceImagePath == sourceImagePath))
            ?.Adapt<HomeworkAnnotationModel>();

    public async Task<HomeworkAnnotationModel?> GetByIdAsync(Guid id)
        => (await _dbContext.HomeworkAnnotations.Include(x => x.Revisions).SingleOrDefaultAsync(x => x.Id == id))
            ?.Adapt<HomeworkAnnotationModel>();

    public async Task<HomeworkAnnotationRevisionModel?> GetRevisionAsync(Guid revisionId)
        => (await _dbContext.HomeworkAnnotationRevisions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == revisionId))
            ?.Adapt<HomeworkAnnotationRevisionModel>();

    public Task AddAsync(HomeworkAnnotationModel annotation)
    {
        _dbContext.HomeworkAnnotations.Add(annotation.Adapt<HomeworkAnnotationEntity>());
        return Task.CompletedTask;
    }

    public Task AddRevisionAsync(HomeworkAnnotationRevisionModel revision)
    {
        _dbContext.HomeworkAnnotationRevisions.Add(revision.Adapt<HomeworkAnnotationRevisionEntity>());
        return Task.CompletedTask;
    }

    public async Task UpdateAsync(HomeworkAnnotationModel annotation)
    {
        var entity = await _dbContext.HomeworkAnnotations.FindAsync(annotation.Id)
            ?? throw new InvalidOperationException("Homework annotation does not exist");
        entity.CurrentRevisionId = annotation.CurrentRevisionId;
        entity.CurrentRevisionNumber = annotation.CurrentRevisionNumber;
        entity.UpdatedAt = annotation.UpdatedAt;
    }

    public Task<List<string>> GetRenderedImageReferencesAsync()
        => _dbContext.HomeworkAnnotationRevisions.AsNoTracking()
            .Select(x => x.RenderedImagePath).Distinct().ToListAsync();
}
