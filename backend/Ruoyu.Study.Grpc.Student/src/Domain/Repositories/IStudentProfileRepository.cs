using System;
using System.Threading.Tasks;
using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Domain.Repositories;

public interface IStudentProfileRepository
{
    Task AddAsync(StudentProfileModel model);
    Task<StudentProfileModel?> GetByIdAsync(Guid id);
    Task<bool> UpdateAsync(StudentProfileModel model);
}
