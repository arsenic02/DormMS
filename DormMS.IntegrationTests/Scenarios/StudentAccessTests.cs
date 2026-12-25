using System.Net;
using System.Net.Http.Json;
using DormMS.IntegrationTests.Infrastructure;
using DormMS.Server.DTOs;
using FluentAssertions;

namespace DormMS.IntegrationTests.Scenarios;

/// <summary>Podaci o studentima (uključujući JMBG) smeju biti dostupni samo adminu i referentu.</summary>
public class StudentAccessTests(DormMsApiFactory factory) : IntegrationTestBase(factory)
{
    public static TheoryData<string, string> ManagementEndpoints => new()
    {
        { "GET", "/api/student" },
        { "GET", "/api/student/1" },
        { "POST", "/api/student" },
        { "PUT", "/api/student/1" },
        { "POST", "/api/student/import-csv" },
        { "GET", "/api/student/by-freshman-status" }
    };

    private static HttpRequestMessage CreateRequest(string method, string url)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (url.EndsWith("import-csv"))
            request.Content = new MultipartFormDataContent { { new StringContent("Name"), "csvFile", "studenti.csv" } };
        else if (method != "GET")
            request.Content = JsonContent.Create(new StudentCreateUpdateDto());
        return request;
    }

    [Theory]
    [MemberData(nameof(ManagementEndpoints))]
    public async Task ManagementEndpoint_WithoutToken_ReturnsUnauthorized(string method, string url)
    {
        var response = await CreateAnonymousClient().SendAsync(CreateRequest(method, url));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [MemberData(nameof(ManagementEndpoints))]
    public async Task ManagementEndpoint_AsStudent_ReturnsForbidden(string method, string url)
    {
        var student = await Data.CreateStudentAsync();
        var client = await LoginAsync(student.Email);

        var response = await client.SendAsync(CreateRequest(method, url));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetStudents_AsAdmin_ReturnsStudents()
    {
        var student = await Data.CreateStudentAsync();
        var client = await LoginAsAdminAsync();

        var students = await client.GetFromJsonAsync<List<StudentGetDto>>("/api/student");

        students.Should().ContainSingle().Which.Id.Should().Be(student.Id);
    }
}
