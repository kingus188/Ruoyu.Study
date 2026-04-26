using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Domain.Services;

public class StudentUserMappingDomainService
{
    private readonly IStudentUserMappingRepository _mappingRepository;
    private readonly IStudentProfileRepository _profileRepository;
    private readonly IUnitOfWork _unitOfWork;

    public StudentUserMappingDomainService(
        IStudentUserMappingRepository mappingRepository,
        IStudentProfileRepository profileRepository,
        IUnitOfWork unitOfWork)
    {
        _mappingRepository = mappingRepository;
        _profileRepository = profileRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<bool> LinkUserAsync(Guid studentId, string userId)
    {
        var profile = await _profileRepository.GetByIdAsync(studentId);
        if (profile == null) return false;

        var exists = await _mappingRepository.ExistsAsync(studentId, userId);
        if (exists) return true;

        await _mappingRepository.AddAsync(new StudentUserMappingModel
        {
            StudentId = studentId,
            UserId = userId
        });
        await _unitOfWork.SaveChangesAsync();
        return true;
    }

    public async Task<bool> UnlinkUserAsync(Guid studentId, string userId)
    {
        var profile = await _profileRepository.GetByIdAsync(studentId);
        if (profile == null) return false;

        var exists = await _mappingRepository.ExistsAsync(studentId, userId);
        if (!exists) return false;

        var count = await _mappingRepository.CountByStudentIdAsync(studentId);
        if (count <= 1) return false;

        await _mappingRepository.DeleteAsync(studentId, userId);
        await _unitOfWork.SaveChangesAsync();
        return true;
    }

    public async Task<List<string>> GetUserIdsByStudentIdAsync(Guid studentId)
    {
        var mappings = await _mappingRepository.GetByStudentIdAsync(studentId);
        return mappings.Select(m => m.UserId).ToList();
    }

    public async Task<List<StudentProfileModel>> GetStudentsByUserIdAsync(string userId)
    {
        var mappings = await _mappingRepository.GetByUserIdAsync(userId);
        var profiles = new List<StudentProfileModel>();

        foreach (var mapping in mappings)
        {
            var profile = await _profileRepository.GetByIdAsync(mapping.StudentId);
            if (profile != null)
                profiles.Add(profile);
        }

        return profiles;
    }
}
