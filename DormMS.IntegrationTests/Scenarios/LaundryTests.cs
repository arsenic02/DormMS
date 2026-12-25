using System.Net;
using System.Net.Http.Json;
using DormMS.IntegrationTests.Infrastructure;
using DormMS.Server.DTOs;
using DormMS.Server.Models;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace DormMS.IntegrationTests.Scenarios;

public class LaundryTests(DormMsApiFactory factory) : IntegrationTestBase(factory)
{
    // Servis čita DateTime.Now, pa sutrašnji termin nikad nije u prošlosti.
    private static readonly DateTime TomorrowAt10 =
        DateTime.SpecifyKind(DateTime.Now.Date.AddDays(1).AddHours(10), DateTimeKind.Unspecified);

    private async Task<(LaundryMachine Machine, DormitoryRoom Room)> GivenMachineAndRoomAsync()
    {
        var dorm = await Data.CreateDormAsync();
        var room = await Data.CreateRoomAsync(dorm.Id, "001", capacity: 3, occupancy: 2);
        var machine = await Data.SaveAsync(new LaundryMachine { Name = "Mašina 1", DormId = dorm.Id });
        return (machine, room);
    }

    private async Task<HttpResponseMessage> ReserveAsync(Student student, LaundryMachine machine, DateTime start)
    {
        var client = await LoginAsync(student.Email);
        return await client.PostAsJsonAsync("/api/laundry/reservations",
            new LaundryReservationCreateDto { LaundryMachineId = machine.Id, StartTime = start });
    }

    private Task<int> CountReservationsAsync() => QueryAsync(db => db.LaundryReservations.CountAsync());

    [Fact]
    public async Task Reserve_FreeSlot_CreatesTwoHourReservation()
    {
        var (machine, room) = await GivenMachineAndRoomAsync();
        var student = await Data.CreateStudentAsync(s => s.DormitoryRoomId = room.Id);

        var response = await ReserveAsync(student, machine, TomorrowAt10);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var reservation = await QueryAsync(db => db.LaundryReservations.SingleAsync());
        reservation.StudentId.Should().Be(student.Id);
        reservation.StartTime.Should().Be(TomorrowAt10);
        reservation.EndTime.Should().Be(TomorrowAt10.AddHours(2));
    }

    [Fact]
    public async Task Reserve_OverlappingSlot_IsRejected()
    {
        var (machine, room) = await GivenMachineAndRoomAsync();
        var first = await Data.CreateStudentAsync(s => s.DormitoryRoomId = room.Id);
        var second = await Data.CreateStudentAsync(s => s.DormitoryRoomId = room.Id);
        (await ReserveAsync(first, machine, TomorrowAt10)).EnsureSuccessStatusCode();

        var response = await ReserveAsync(second, machine, TomorrowAt10.AddHours(1));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("već zauzet");
        (await CountReservationsAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Reserve_SecondSlotOnSameDay_IsRejected()
    {
        var (machine, room) = await GivenMachineAndRoomAsync();
        var student = await Data.CreateStudentAsync(s => s.DormitoryRoomId = room.Id);
        (await ReserveAsync(student, machine, TomorrowAt10)).EnsureSuccessStatusCode();

        var response = await ReserveAsync(student, machine, TomorrowAt10.AddHours(4));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Već imate rezervaciju");
        (await CountReservationsAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Reserve_WithoutRoom_IsRejected()
    {
        var (machine, _) = await GivenMachineAndRoomAsync();
        var student = await Data.CreateStudentAsync();

        var response = await ReserveAsync(student, machine, TomorrowAt10);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("nemate dodeljenu sobu");
        (await CountReservationsAsync()).Should().Be(0);
    }
}
