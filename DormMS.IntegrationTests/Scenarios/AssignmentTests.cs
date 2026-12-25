using System.Net;
using System.Net.Http.Json;
using DormMS.IntegrationTests.Infrastructure;
using DormMS.Server.DTOs;
using DormMS.Server.Models;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace DormMS.IntegrationTests.Scenarios;

/// <summary>Glavni tok sistema: rangiranje prijavljenih, pa raspodela soba.</summary>
public class AssignmentTests(DormMsApiFactory factory) : IntegrationTestBase(factory)
{
    private static Task<HttpResponseMessage> RankAsync(HttpClient client, int competitionId) =>
        client.PostAsJsonAsync("/api/assignment/rank-older", new AssignmentRequestDto { CompetitionId = competitionId });

    private static Task<HttpResponseMessage> AssignAsync(HttpClient client, int competitionId) =>
        client.PostAsJsonAsync("/api/assignment/assign-older", new AssignmentRequestDto { CompetitionId = competitionId });

    private Task<Student> CreateStudentAsync(decimal grade, string faculty = "ETF", Gender gender = Gender.Male) =>
        Data.CreateStudentAsync(s =>
        {
            s.AverageGrade = grade;
            s.FacultyName = faculty;
            s.Gender = gender;
        });

    private Task<Dictionary<int, AssignmentStatus>> GetStatusesAsync() =>
        QueryAsync(db => db.RankingResults.ToDictionaryAsync(r => r.StudentId, r => r.Status));

    [Fact]
    public async Task Rank_SplitsQuotaByFacultyAndPicksBestStudents()
    {
        // ETF ima 4 prijavljena, MED 2, a mesta su 3: kvote su 2 i 1
        var etf7 = await CreateStudentAsync(7m);
        var etf10 = await CreateStudentAsync(10m);
        var etf8 = await CreateStudentAsync(8m);
        var etf9 = await CreateStudentAsync(9m);
        var med6 = await CreateStudentAsync(6m, "MED");
        var med7 = await CreateStudentAsync(7.5m, "MED");
        var competition = await Data.CreateCompetitionAsync(
            maxStudents: 3, approvedApplicants: [etf7, etf10, etf8, etf9, med6, med7]);
        var admin = await LoginAsAdminAsync();

        var response = await RankAsync(admin, competition.Id);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var ranking = await response.Content.ReadFromJsonAsync<OlderStudentsRankingResultDto>();
        ranking!.RankingsByFaculty["ETF"].Select(s => s.StudentId)
            .Should().Equal(etf10.Id, etf9.Id, etf8.Id, etf7.Id);

        (await GetStatusesAsync()).Should().BeEquivalentTo(new Dictionary<int, AssignmentStatus>
        {
            [etf10.Id] = AssignmentStatus.Assigned,
            [etf9.Id] = AssignmentStatus.Assigned,
            [etf8.Id] = AssignmentStatus.Waitlisted,
            [etf7.Id] = AssignmentStatus.Waitlisted,
            [med7.Id] = AssignmentStatus.Assigned,
            [med6.Id] = AssignmentStatus.Waitlisted
        });
    }

    [Fact]
    public async Task Rank_IgnoresUnapprovedAndSelfFinancedStudents()
    {
        var eligible = await CreateStudentAsync(8m);
        var selfFinanced = await Data.CreateStudentAsync(s => s.IsBudgetStudent = false);
        var pending = await CreateStudentAsync(10m);
        var competition = await Data.CreateCompetitionAsync(approvedApplicants: [eligible, selfFinanced]);
        await Data.SaveAsync(new CompetitionApplication
        {
            StudentId = pending.Id, CompetitionId = competition.Id, Status = ApplicationStatus.Pending
        });
        var admin = await LoginAsAdminAsync();

        (await RankAsync(admin, competition.Id)).EnsureSuccessStatusCode();

        (await GetStatusesAsync()).Keys.Should().Equal(eligible.Id);
    }

    [Fact]
    public async Task Rank_WhenAlreadyRanked_IsRejectedAndKeepsResults()
    {
        var student = await CreateStudentAsync(8m);
        var competition = await Data.CreateCompetitionAsync(approvedApplicants: student);
        var admin = await LoginAsAdminAsync();
        (await RankAsync(admin, competition.Id)).EnsureSuccessStatusCode();

        var response = await RankAsync(admin, competition.Id);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await GetStatusesAsync()).Should().HaveCount(1);
        (await QueryAsync(db => db.Competitions.SingleAsync())).Status.Should().Be(CompetitionStatus.Completed);
    }

    [Fact]
    public async Task Assign_PlacesStudentsByGenderAndUpdatesOccupancy()
    {
        var dorm = await Data.CreateDormAsync();
        var maleRoom = await Data.CreateRoomAsync(dorm.Id, "001", capacity: 2, GenderType.Male);
        var femaleRoom = await Data.CreateRoomAsync(dorm.Id, "002", capacity: 2, GenderType.Female);
        var male1 = await CreateStudentAsync(9m);
        var male2 = await CreateStudentAsync(8m);
        var female = await CreateStudentAsync(7m, gender: Gender.Female);
        var competition = await Data.CreateCompetitionAsync(approvedApplicants: [male1, male2, female]);
        var admin = await LoginAsAdminAsync();
        (await RankAsync(admin, competition.Id)).EnsureSuccessStatusCode();

        var response = await AssignAsync(admin, competition.Id);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var roomByStudent = await QueryAsync(db => db.Students.ToDictionaryAsync(s => s.Id, s => s.DormitoryRoomId));
        roomByStudent[male1.Id].Should().Be(maleRoom.Id);
        roomByStudent[male2.Id].Should().Be(maleRoom.Id);
        roomByStudent[female.Id].Should().Be(femaleRoom.Id);

        var rooms = await QueryAsync(db => db.DormitoryRooms.ToDictionaryAsync(r => r.Id));
        rooms[maleRoom.Id].CurrentOccupancy.Should().Be(2);
        rooms[maleRoom.Id].Status.Should().Be(RoomStatus.FullyOccupied);
        rooms[femaleRoom.Id].CurrentOccupancy.Should().Be(1);
        rooms[femaleRoom.Id].Status.Should().Be(RoomStatus.Available);

        (await QueryAsync(db => db.Notifications.CountAsync())).Should().Be(3);
    }

    [Fact]
    public async Task Assign_WhenRoomsRunOut_GivesPriorityToHigherPoints()
    {
        // Jedno muško mesto za dva studenta; slobodna ženska soba ne sme da se iskoristi
        var dorm = await Data.CreateDormAsync();
        var maleRoom = await Data.CreateRoomAsync(dorm.Id, "001", capacity: 1, GenderType.Male);
        var femaleRoom = await Data.CreateRoomAsync(dorm.Id, "002", capacity: 2, GenderType.Female);
        var weaker = await CreateStudentAsync(7m);
        var stronger = await CreateStudentAsync(10m);
        var competition = await Data.CreateCompetitionAsync(approvedApplicants: [weaker, stronger]);
        var admin = await LoginAsAdminAsync();
        (await RankAsync(admin, competition.Id)).EnsureSuccessStatusCode();

        var response = await AssignAsync(admin, competition.Id);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var statuses = await GetStatusesAsync();
        statuses[stronger.Id].Should().Be(AssignmentStatus.Assigned);
        statuses[weaker.Id].Should().Be(AssignmentStatus.AssignedNoRoomAvailable);

        var roomByStudent = await QueryAsync(db => db.Students.ToDictionaryAsync(s => s.Id, s => s.DormitoryRoomId));
        roomByStudent[stronger.Id].Should().Be(maleRoom.Id);
        roomByStudent[weaker.Id].Should().BeNull();
        (await QueryAsync(db => db.DormitoryRooms.SingleAsync(r => r.Id == femaleRoom.Id)))
            .CurrentOccupancy.Should().Be(0);
    }

    [Fact]
    public async Task Assign_WhenAlreadyAssigned_IsRejectedAndKeepsOccupancy()
    {
        var dorm = await Data.CreateDormAsync();
        await Data.CreateRoomAsync(dorm.Id, "001", capacity: 3);
        var student = await CreateStudentAsync(8m);
        var competition = await Data.CreateCompetitionAsync(approvedApplicants: student);
        var admin = await LoginAsAdminAsync();
        (await RankAsync(admin, competition.Id)).EnsureSuccessStatusCode();
        (await AssignAsync(admin, competition.Id)).EnsureSuccessStatusCode();

        var response = await AssignAsync(admin, competition.Id);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await QueryAsync(db => db.DormitoryRooms.SingleAsync())).CurrentOccupancy.Should().Be(1);
    }
}
