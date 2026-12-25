using System.Net;
using System.Net.Http.Json;
using DormMS.IntegrationTests.Infrastructure;
using DormMS.Server.DTOs;
using DormMS.Server.Models;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace DormMS.IntegrationTests.Scenarios;

/// <summary>Zamena sobe i iseljenje: tokovi u kojima učestvuju i studenti i referent.</summary>
public class RoomChangeTests(DormMsApiFactory factory) : IntegrationTestBase(factory)
{
    private async Task<(DormitoryRoom Room1, DormitoryRoom Room2, Student Sender, Student Receiver, DormManager Manager)>
        GivenTwoStudentsInDifferentRoomsAsync()
    {
        var dorm = await Data.CreateDormAsync();
        var room1 = await Data.CreateRoomAsync(dorm.Id, "001", occupancy: 1);
        var room2 = await Data.CreateRoomAsync(dorm.Id, "002", occupancy: 1);
        var sender = await Data.CreateStudentAsync(s => s.DormitoryRoomId = room1.Id);
        var receiver = await Data.CreateStudentAsync(s => s.DormitoryRoomId = room2.Id);
        var manager = await Data.CreateManagerAsync(dorm.Id);
        return (room1, room2, sender, receiver, manager);
    }

    /// <summary>Šalje zahtev za zamenu i prihvata ga; vraća Id zahteva koji čeka referenta.</summary>
    private async Task<int> SendAndAcceptSwapAsync(Student sender, Student receiver)
    {
        var senderClient = await LoginAsync(sender.Email);
        var created = await senderClient.PostAsJsonAsync("/api/room-swap-requests",
            new CreateRoomSwapRequestDto { ReceiverStudentIdNumber = receiver.StudentIDNumber });
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var requestId = (await created.Content.ReadFromJsonAsync<RoomSwapRequestDto>())!.Id;

        var receiverClient = await LoginAsync(receiver.Email);
        var accepted = await receiverClient.PostAsJsonAsync(
            $"/api/room-swap-requests/{requestId}/respond", new RespondRoomSwapRequestDto { Accept = true });
        accepted.StatusCode.Should().Be(HttpStatusCode.OK);
        return requestId;
    }

    private async Task<int?> GetRoomIdAsync(Student student) =>
        await QueryAsync(db => db.Students.Where(s => s.Id == student.Id).Select(s => s.DormitoryRoomId).SingleAsync());

    [Fact]
    public async Task Swap_WhenAcceptedAndApproved_ExchangesRooms()
    {
        var (room1, room2, sender, receiver, manager) = await GivenTwoStudentsInDifferentRoomsAsync();
        var requestId = await SendAndAcceptSwapAsync(sender, receiver);
        (await GetRoomIdAsync(sender)).Should().Be(room1.Id, "referent još nije odobrio zamenu");
        var managerClient = await LoginAsync(manager.Email);

        var response = await managerClient.PutAsync($"/api/room-swap-requests/manager/{requestId}/approve", null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetRoomIdAsync(sender)).Should().Be(room2.Id);
        (await GetRoomIdAsync(receiver)).Should().Be(room1.Id);
        (await QueryAsync(db => db.RoomSwapRequests.SingleAsync())).Status.Should().Be(RoomSwapStatus.Accepted);
    }

    [Fact]
    public async Task Swap_WhenReceiverMovedInMeantime_IsRejectedAndChangesNothing()
    {
        var (room1, room2, sender, receiver, manager) = await GivenTwoStudentsInDifferentRoomsAsync();
        var requestId = await SendAndAcceptSwapAsync(sender, receiver);
        var room3 = await Data.CreateRoomAsync(room2.DormId, "003", occupancy: 1);
        await QueryAsync(db => db.Students.Where(s => s.Id == receiver.Id)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.DormitoryRoomId, room3.Id)));
        var managerClient = await LoginAsync(manager.Email);

        var response = await managerClient.PutAsync($"/api/room-swap-requests/manager/{requestId}/approve", null);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await GetRoomIdAsync(sender)).Should().Be(room1.Id);
        (await GetRoomIdAsync(receiver)).Should().Be(room3.Id);
        (await QueryAsync(db => db.RoomSwapRequests.SingleAsync()))
            .Status.Should().Be(RoomSwapStatus.PendingManagerApproval);
    }

    [Fact]
    public async Task MoveOut_WhenApproved_FreesRoomAndMarksRankingAsExpelled()
    {
        var dorm = await Data.CreateDormAsync();
        var room = await Data.CreateRoomAsync(dorm.Id, "001", capacity: 1, occupancy: 1);
        var student = await Data.CreateStudentAsync(s => s.DormitoryRoomId = room.Id);
        var manager = await Data.CreateManagerAsync(dorm.Id);
        var competition = await Data.CreateCompetitionAsync();
        await Data.SaveAsync(new RankingResult
        {
            CompetitionId = competition.Id, StudentId = student.Id, Status = AssignmentStatus.Assigned
        });
        var studentClient = await LoginAsync(student.Email);
        var created = await studentClient.PostAsync("/api/move-out-requests", null);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var requestId = (await created.Content.ReadFromJsonAsync<MoveOutRequestDto>())!.Id;
        var managerClient = await LoginAsync(manager.Email);

        var response = await managerClient.PutAsync($"/api/move-out-requests/manager/{requestId}/approve", null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetRoomIdAsync(student)).Should().BeNull();
        var savedRoom = await QueryAsync(db => db.DormitoryRooms.SingleAsync());
        savedRoom.CurrentOccupancy.Should().Be(0);
        savedRoom.Status.Should().Be(RoomStatus.Available);
        (await QueryAsync(db => db.RankingResults.SingleAsync())).Status.Should().Be(AssignmentStatus.Expelled);
        (await QueryAsync(db => db.MoveOutRequests.SingleAsync())).Status.Should().Be(MoveOutStatus.Approved);
    }
}
