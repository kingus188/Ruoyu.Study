using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database.Entities;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Database.Repositories;

public class ImageFingerprintRepository : IImageFingerprintRepository
{
    private readonly StudentDbContext _dbContext;

    public ImageFingerprintRepository(StudentDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddRangeAsync(List<ImageFingerprintModel> models)
    {
        var entities = models.Select(m => new ImageFingerprintEntity
        {
            Id = m.Id,
            Hash = m.Hash,
            StudentId = m.StudentId,
            UploadRecordId = m.UploadRecordId,
            ImageIndex = m.ImageIndex,
            OssPath = m.OssPath,
            CreatedAt = m.CreatedAt
        }).ToList();
        await _dbContext.Set<ImageFingerprintEntity>().AddRangeAsync(entities).ConfigureAwait(false);
    }

    public async Task<List<ImageFingerprintModel>> GetByHashesAndStudentIdAsync(List<string> hashes, string studentId)
    {
        var entities = await _dbContext.Set<ImageFingerprintEntity>()
            .Where(f => hashes.Contains(f.Hash) && f.StudentId == studentId)
            .ToListAsync().ConfigureAwait(false);

        return entities.Select(e => new ImageFingerprintModel
        {
            Id = e.Id,
            Hash = e.Hash,
            StudentId = e.StudentId,
            UploadRecordId = e.UploadRecordId,
            ImageIndex = e.ImageIndex,
            OssPath = e.OssPath,
            CreatedAt = e.CreatedAt
        }).ToList();
    }

    public async Task RemoveByUploadRecordIdAsync(Guid uploadRecordId)
    {
        var entities = await _dbContext.Set<ImageFingerprintEntity>()
            .Where(f => f.UploadRecordId == uploadRecordId)
            .ToListAsync().ConfigureAwait(false);
        _dbContext.Set<ImageFingerprintEntity>().RemoveRange(entities);
    }

    public async Task RemoveByOssPathAsync(string ossPath)
    {
        var entities = await _dbContext.Set<ImageFingerprintEntity>()
            .Where(f => f.OssPath == ossPath)
            .ToListAsync().ConfigureAwait(false);
        _dbContext.Set<ImageFingerprintEntity>().RemoveRange(entities);
    }

    public async Task<bool> ExistsByOssPathAsync(string ossPath)
    {
        return await _dbContext.Set<ImageFingerprintEntity>()
            .AnyAsync(f => f.OssPath == ossPath).ConfigureAwait(false);
    }

    public async Task<List<string>> GetAllOssPathsAsync()
    {
        return await _dbContext.Set<ImageFingerprintEntity>()
            .Select(f => f.OssPath)
            .Distinct()
            .ToListAsync().ConfigureAwait(false);
    }

    public async Task<List<ImageFingerprintModel>> GetOrphanedAsync(int batchSize)
    {
        var entities = await _dbContext.Set<ImageFingerprintEntity>()
            .Where(f => f.UploadRecordId == null)
            .Take(batchSize)
            .ToListAsync().ConfigureAwait(false);

        return entities.Select(e => new ImageFingerprintModel
        {
            Id = e.Id,
            Hash = e.Hash,
            StudentId = e.StudentId,
            UploadRecordId = e.UploadRecordId,
            ImageIndex = e.ImageIndex,
            OssPath = e.OssPath,
            CreatedAt = e.CreatedAt
        }).ToList();
    }

    public async Task UpdateOssPathAsync(string oldPath, string newPath)
    {
        var entities = await _dbContext.Set<ImageFingerprintEntity>()
            .Where(f => f.OssPath == oldPath)
            .ToListAsync().ConfigureAwait(false);

        foreach (var entity in entities)
        {
            entity.OssPath = newPath;
        }
    }
}
