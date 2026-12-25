using System.Net;
using System.Net.Http.Json;
using DormMS.IntegrationTests.Infrastructure;
using DormMS.Server.DTOs;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace DormMS.IntegrationTests.Scenarios;

public class AuthTests(DormMsApiFactory factory) : IntegrationTestBase(factory)
{
    private static RegisterRequestDto CreateRegistration(string email = "novi@test.local", string index = "RA1") => new()
    {
        Email = email,
        Password = TestDataBuilder.Password,
        Name = "Novi",
        Surname = "Student",
        StudentIDNumber = index
    };

    [Fact]
    public async Task Register_ThenLogin_GivesAccessToOwnProfile()
    {
        var response = await CreateAnonymousClient().PostAsJsonAsync("/api/auth/register", CreateRegistration());
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var client = await LoginAsync("novi@test.local");
        var profile = await client.GetFromJsonAsync<StudentGetDto>("/api/student/me");

        profile!.StudentIDNumber.Should().Be("RA1");
    }

    [Fact]
    public async Task Register_WithExistingEmailInDifferentCase_ReturnsBadRequest()
    {
        var client = CreateAnonymousClient();
        await client.PostAsJsonAsync("/api/auth/register", CreateRegistration());

        var response = await client.PostAsJsonAsync(
            "/api/auth/register", CreateRegistration(email: "NOVI@test.local", index: "RA2"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await QueryAsync(db => db.Students.CountAsync())).Should().Be(1);
    }

    [Fact]
    public async Task Login_WithWrongPassword_ReturnsUnauthorizedWithoutToken()
    {
        var student = await Data.CreateStudentAsync();

        var response = await CreateAnonymousClient().PostAsJsonAsync(
            "/api/auth/login", new LoginRequestDto { Email = student.Email, Password = "pogresna" });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadFromJsonAsync<AuthResponseDto>())!.Token.Should().BeNull();
    }

    [Fact]
    public async Task ProtectedEndpoint_WithoutToken_ReturnsUnauthorized()
    {
        var response = await CreateAnonymousClient().GetAsync("/api/student/me");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoint_AsStudent_ReturnsForbidden()
    {
        var student = await Data.CreateStudentAsync();
        var client = await LoginAsync(student.Email);

        var response = await client.PostAsJsonAsync(
            "/api/assignment/rank-older", new AssignmentRequestDto { CompetitionId = 1 });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
