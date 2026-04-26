using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Domain.Services;

public class StudentProfileDomainService
{
    private readonly IStudentProfileRepository _repository;
    private readonly IStudentUserMappingRepository _mappingRepository;
    private readonly IUnitOfWork _unitOfWork;

    public StudentProfileDomainService(
        IStudentProfileRepository repository,
        IStudentUserMappingRepository mappingRepository,
        IUnitOfWork unitOfWork)
    {
        _repository = repository;
        _mappingRepository = mappingRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<StudentProfileModel> CreateAsync(string name, int grade, List<string> userIds)
    {
        var model = new StudentProfileModel
        {
            Id = Guid.NewGuid(),
            Name = name,
            Grade = grade,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            UserIds = userIds
        };

        await _repository.AddAsync(model);

        var mappings = userIds.Select(uid => new StudentUserMappingModel
        {
            StudentId = model.Id,
            UserId = uid
        }).ToList();

        await _mappingRepository.AddRangeAsync(mappings);
        await _unitOfWork.SaveChangesAsync();
        return model;
    }

    public async Task<bool> UpdateAsync(Guid id, string name, int grade, List<string>? userIds = null)
    {
        var exist = await _repository.GetByIdAsync(id);
        if (exist == null) return false;

        exist.Name = name;
        exist.Grade = grade;
        exist.UpdatedAt = DateTime.UtcNow;

        await _repository.UpdateAsync(exist);

        if (userIds != null)
        {
            await _mappingRepository.DeleteByStudentIdAsync(id);

            var mappings = userIds.Select(uid => new StudentUserMappingModel
            {
                StudentId = id,
                UserId = uid
            }).ToList();

            await _mappingRepository.AddRangeAsync(mappings);
            exist.UserIds = userIds;
        }

        await _unitOfWork.SaveChangesAsync();
        return true;
    }

    public async Task<StudentProfileModel?> GetByIdAsync(Guid id)
    {
        var profile = await _repository.GetByIdAsync(id);
        if (profile == null) return null;

        var mappings = await _mappingRepository.GetByStudentIdAsync(id);
        profile.UserIds = mappings.Select(m => m.UserId).ToList();
        return profile;
    }
}
