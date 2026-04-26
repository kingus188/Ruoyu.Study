using System;
using System.Threading.Tasks;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;

namespace Ruoyu.Study.Student.Domain.Services;

public class StudentProfileDomainService
{
    private readonly IStudentProfileRepository _repository;
    private readonly IUnitOfWork _unitOfWork;

    public StudentProfileDomainService(IStudentProfileRepository repository, IUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<StudentProfileModel> CreateAsync(string name, int grade)
    {
        var model = new StudentProfileModel
        {
            Id = Guid.NewGuid(),
            Name = name,
            Grade = grade,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _repository.AddAsync(model);
        await _unitOfWork.SaveChangesAsync();
        return model;
    }

    public async Task<bool> UpdateAsync(Guid id, string name, int grade)
    {
        var exist = await _repository.GetByIdAsync(id);
        if (exist == null) return false;

        exist.Name = name;
        exist.Grade = grade;
        exist.UpdatedAt = DateTime.UtcNow;

        await _repository.UpdateAsync(exist);
        await _unitOfWork.SaveChangesAsync();
        return true;
    }

    public async Task<StudentProfileModel?> GetByIdAsync(Guid id)
    {
        return await _repository.GetByIdAsync(id);
    }
}
