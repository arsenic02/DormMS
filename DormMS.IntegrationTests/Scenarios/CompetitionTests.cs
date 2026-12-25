using System.Net;
using System.Net.Http.Json;
using DormMS.IntegrationTests.Infrastructure;
using DormMS.Server.DTOs;
using DormMS.Server.Models;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace DormMS.IntegrationTests.Scenarios;

public class CompetitionTests(DormMsApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task Update_WhenDormExists_SavesChanges()
    {
        await Data.CreateDormAsync();
        var competition = await Data.CreateCompetitionAsync(maxStudents: 10);
        var admin = await LoginAsAdminAsync();

        var response = await admin.PutAsJsonAsync($"/api/competition/{competition.Id}", new CompetitionUpdateDto
        {
            Name = "Izmenjen naziv",
            Description = "Nov opis",
            StartDate = competition.StartDate,
            EndDate = competition.EndDate,
            Status = CompetitionStatus.Open,
            Type = CompetitionType.General,
            MaxStudents = 25
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var saved = await QueryAsync(db => db.Competitions.SingleAsync());
        saved.Name.Should().Be("Izmenjen naziv");
        saved.MaxStudents.Should().Be(25);
    }

    // ---------- Prijava na konkurs ----------

    private async Task<HttpResponseMessage> ApplyAsync(Student student, Competition competition)
    {
        var client = await LoginAsync(student.Email);
        return await client.PostAsJsonAsync(
            $"/api/competitionapplication/{competition.Id}/apply", new CompetitionApplicationCreateDto());
    }

    private Task<int> CountApplicationsAsync() => QueryAsync(db => db.CompetitionApplications.CountAsync());

    [Fact]
    public async Task Apply_WhenEligible_CreatesPendingApplication()
    {
        var student = await Data.CreateStudentAsync();
        var competition = await Data.CreateCompetitionAsync();

        var response = await ApplyAsync(student, competition);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var application = await QueryAsync(db => db.CompetitionApplications.SingleAsync());
        application.StudentId.Should().Be(student.Id);
        application.CompetitionId.Should().Be(competition.Id);
        application.Status.Should().Be(ApplicationStatus.Pending);
    }

    [Fact]
    public async Task Apply_FreshmanToGeneralCompetition_IsRejected()
    {
        var freshman = await Data.CreateStudentAsync(s => s.YearOfEnrollment = DateTime.Now.Year);
        var competition = await Data.CreateCompetitionAsync(type: CompetitionType.General);

        var response = await ApplyAsync(freshman, competition);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("samo starijim studentima");
        (await CountApplicationsAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Apply_Twice_IsRejectedSecondTime()
    {
        var student = await Data.CreateStudentAsync();
        var competition = await Data.CreateCompetitionAsync();
        (await ApplyAsync(student, competition)).EnsureSuccessStatusCode();

        var response = await ApplyAsync(student, competition);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Već ste se prijavili");
        (await CountApplicationsAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Apply_WhenStudentLivesInDormMunicipality_IsRejected()
    {
        var dorm = await Data.CreateDormAsync();
        var manager = await Data.CreateManagerAsync(dorm.Id);
        var competition = await Data.CreateCompetitionAsync(managerId: manager.Id);
        var student = await Data.CreateStudentAsync(
            s => s.MunicipalityOfResidence = TestDataBuilder.DormMunicipality.ToUpperInvariant());

        var response = await ApplyAsync(student, competition);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("iz opštine");
        (await CountApplicationsAsync()).Should().Be(0);
    }
}
