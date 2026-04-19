using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Domain.Tests;

public class TestBase : IDisposable
{
    protected StudentDbContext _dbContext;
    protected IStudentProfileRepository _profileRepository;
    protected IStudentVocabularyRepository _vocabularyRepository;
    protected ICheckInRepository _checkInRepository;
    protected IVocabularyDailyStatRepository _dailyStatRepository;
    protected IUnitOfWork _unitOfWork;

    public TestBase()
    {
        var options = new DbContextOptionsBuilder<StudentDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;

        _dbContext = new StudentDbContext(options);
        _dbContext.Database.OpenConnection();
        _dbContext.Database.EnsureCreated();

        _profileRepository = new StudentProfileRepository(_dbContext);
        _vocabularyRepository = new StudentVocabularyRepository(_dbContext);
        _checkInRepository = new CheckInRepository(_dbContext);
        _dailyStatRepository = new VocabularyDailyStatRepository(_dbContext);
        _unitOfWork = new UnitOfWork(_dbContext);
    }

    public void Dispose()
    {
        _dbContext.Database.CloseConnection();
        _dbContext.Dispose();
    }
}
