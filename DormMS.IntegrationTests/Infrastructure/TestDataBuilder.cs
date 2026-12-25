using DormMS.Server.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace DormMS.IntegrationTests.Infrastructure;

/// <summary>Upisuje početne podatke direktno u bazu. Podrazumevane vrednosti su validne.</summary>
public class TestDataBuilder(IServiceProvider services)
{
    public const string Password = "Test-123!";
    public const string DormMunicipality = "Medijana";

    private int _counter;

    public async Task<T> SaveAsync<T>(T entity) where T : class
    {
        using var scope = services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Add(entity);
        await context.SaveChangesAsync();
        return entity;
    }

    public Task<Dorm> CreateDormAsync() =>
        SaveAsync(new Dorm { Name = "Dom 1", Location = "Niš", Municipality = DormMunicipality });

    public Task<DormitoryRoom> CreateRoomAsync(
        int dormId, string number, int capacity = 2, GenderType gender = GenderType.Male, int occupancy = 0) =>
        SaveAsync(new DormitoryRoom
        {
            DormId = dormId,
            RoomNumber = number,
            Capacity = capacity,
            CurrentOccupancy = occupancy,
            Gender = gender,
            Status = occupancy >= capacity ? RoomStatus.FullyOccupied : RoomStatus.Available
        });

    /// <summary>Stariji budžetski student sa popunjenim profilom, prihodima i korisničkim nalogom.</summary>
    public async Task<Student> CreateStudentAsync(Action<Student>? customize = null)
    {
        var number = ++_counter;
        var student = new Student
        {
            Name = "Student",
            Surname = $"Broj{number}",
            Email = $"student{number}@test.local",
            StudentIDNumber = $"IDX-{number}",
            HomeAddress = "Ulica 1",
            MunicipalityOfResidence = "Pirot",
            JMBG = "0101990710008",
            Age = 21,
            Gender = Gender.Male,
            YearOfEnrollment = DateTime.Now.Year - 1, // druga godina
            FacultyName = "ETF",
            ESPB = 60,
            AverageGrade = 8m,
            IsBudgetStudent = true,
            ProfileStatus = StudentProfileStatus.Verified,
            FinancialStatus = new StudentFinancialStatus { TotalFamilyIncome = 400_000, FamilyMemberCount = 4 }
        };
        customize?.Invoke(student);

        var user = new User { Email = student.Email, Role = UserRole.Student, Student = student };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, Password);
        await SaveAsync(user);
        return student;
    }

    public async Task<DormManager> CreateManagerAsync(int dormId)
    {
        var manager = new DormManager
        {
            Name = "Referent",
            Surname = "Doma",
            Email = "referent@test.local",
            PhoneNumber = "0600000000",
            DormId = dormId
        };
        var user = new User { Email = manager.Email, Role = UserRole.DormManager, DormManager = manager };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, Password);
        await SaveAsync(user);
        return manager;
    }

    /// <summary>Otvoren konkurs; navedeni studenti već imaju odobrene prijave.</summary>
    public Task<Competition> CreateCompetitionAsync(
        int maxStudents = 10,
        CompetitionType type = CompetitionType.General,
        int? managerId = null,
        params Student[] approvedApplicants) =>
        SaveAsync(new Competition
        {
            Name = "Konkurs",
            Description = "Opis",
            StartDate = DateTime.Now.Date.AddDays(-1),
            EndDate = DateTime.Now.Date.AddDays(30),
            Status = CompetitionStatus.Open,
            Type = type,
            MaxStudents = maxStudents,
            CreatedByDormManagerId = managerId,
            Applications = approvedApplicants
                .Select(s => new CompetitionApplication { StudentId = s.Id, Status = ApplicationStatus.Approved })
                .ToList()
        });
}
