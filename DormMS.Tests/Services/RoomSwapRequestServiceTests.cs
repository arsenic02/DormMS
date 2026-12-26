using DormMS.Server.Models;
using DormMS.Server.Repositories.Interfaces;
using DormMS.Server.Services;
using DormMS.Server.Services.Interfaces;
using FluentAssertions;
using Moq;

namespace DormMS.Tests.Services;

public class RoomSwapRequestServiceTests
{
    private const int SenderUserId = 100;
    private const string ReceiverIndexNumber = "RA123/2024";

    private readonly Mock<IRoomSwapRequestRepository> _roomSwapRepositoryMock = new();
    private readonly Mock<IStudentRepository> _studentRepositoryMock = new();
    private readonly Mock<IDormManagerRepository> _dormManagerRepositoryMock = new();
    private readonly Mock<INotificationService> _notificationServiceMock = new();
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();

    private readonly RoomSwapRequestService _service;

    public RoomSwapRequestServiceTests()
    {
        _service = new RoomSwapRequestService(
            _roomSwapRepositoryMock.Object,
            _studentRepositoryMock.Object,
            _dormManagerRepositoryMock.Object,
            _notificationServiceMock.Object,
            _unitOfWorkMock.Object);

        // Mock samo izvršava prosleđeni kod; pravu transakciju proveravaju integracioni testovi.
        _unitOfWorkMock
            .Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<Task>>()))
            .Returns((Func<Task> action) => action());
    }

    // ---------- Pomoćne metode ----------

    private static Student CreateStudent(
        int id,
        Gender gender = Gender.Male,
        int? roomId = null,
        string name = "Petar",
        string surname = "Petrović") => new()
    {
        Id = id,
        Name = name,
        Surname = surname,
        Gender = gender,
        DormitoryRoomId = roomId
    };

    private static CreateRoomSwapRequestDto CreateDto(
        string receiverIndexNumber = ReceiverIndexNumber) => new()
    {
        ReceiverStudentIdNumber = receiverIndexNumber
    };

    private void GivenSender(Student sender) =>
        _studentRepositoryMock
            .Setup(r => r.GetByUserIdAsync(SenderUserId))
            .ReturnsAsync(sender);

    private void GivenReceiver(Student receiver) =>
        _studentRepositoryMock
            .Setup(r => r.GetByStudentIdNumberAsync(It.IsAny<string>()))
            .ReturnsAsync(receiver);

    /// <summary>Sender (id=1, soba 10) i primalac (id=2, soba 20), isti pol — validan slučaj.</summary>
    private (Student Sender, Student Receiver) GivenValidPair()
    {
        var sender = CreateStudent(id: 1, roomId: 10);
        var receiver = CreateStudent(id: 2, roomId: 20, name: "Marko", surname: "Marković");
        GivenSender(sender);
        GivenReceiver(receiver);
        return (sender, receiver);
    }

    private void VerifyNothingWasSaved()
    {
        _roomSwapRepositoryMock.Verify(
            r => r.AddAsync(It.IsAny<RoomSwapRequest>()), Times.Never);
        _notificationServiceMock.Verify(
            n => n.NotifyStudentAsync(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
    }

    // ---------- Happy path ----------

    [Fact]
    public async Task CreateAsync_WithValidData_ReturnsPendingRequestAndNotifiesReceiver()
    {
        // Arrange
        var (sender, receiver) = GivenValidPair();

        // Act
        var result = await _service.CreateAsync(SenderUserId, CreateDto());

        // Assert
        result.Status.Should().Be(RoomSwapStatus.Pending);
        result.SenderId.Should().Be(sender.Id);
        result.ReceiverId.Should().Be(receiver.Id);
        result.SenderName.Should().Be($"{sender.Name} {sender.Surname}");

        _roomSwapRepositoryMock.Verify(
            r => r.AddAsync(It.Is<RoomSwapRequest>(req =>
                req.SenderId == sender.Id &&
                req.ReceiverId == receiver.Id &&
                req.Status == RoomSwapStatus.Pending)), Times.Once);

        _notificationServiceMock.Verify(
            n => n.NotifyStudentAsync(receiver.Id, It.IsAny<string>()), Times.Once);
    }

    // ---------- Nepostojeći profili ----------

    [Fact]
    public async Task CreateAsync_WhenSenderProfileMissing_ThrowsKeyNotFound()
    {
        // Arrange
        _studentRepositoryMock
            .Setup(r => r.GetByUserIdAsync(SenderUserId))
            .ReturnsAsync((Student?)null);

        // Act
        var act = () => _service.CreateAsync(SenderUserId, CreateDto());

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("Vaš studentski profil nije pronađen.");
        VerifyNothingWasSaved();
    }

    [Fact]
    public async Task CreateAsync_WhenReceiverIndexNumberDoesNotExist_ThrowsKeyNotFound()
    {
        // Arrange
        GivenSender(CreateStudent(id: 1, roomId: 10));
        GivenReceiver(null!); // mock vraća null

        // Act
        var act = () => _service.CreateAsync(SenderUserId, CreateDto());

        // Assert
        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage("Student sa unetim brojem indeksa nije pronađen.");
        VerifyNothingWasSaved();
    }

    // ---------- Poslovna pravila ----------

    [Fact]
    public async Task CreateAsync_WhenSenderAndReceiverAreSameStudent_ThrowsInvalidOperation()
    {
        // Arrange - isti student (isti Id) i kao sender i kao primalac
        var sender = CreateStudent(id: 1, roomId: 10);
        GivenSender(sender);
        GivenReceiver(sender);

        // Act
        var act = () => _service.CreateAsync(SenderUserId, CreateDto());

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Ne možete poslati zahtev samom sebi.");
        VerifyNothingWasSaved();
    }

    [Fact]
    public async Task CreateAsync_WhenSenderHasNoRoom_ThrowsInvalidOperation()
    {
        // Arrange
        GivenSender(CreateStudent(id: 1, roomId: null));
        GivenReceiver(CreateStudent(id: 2, roomId: 20));

        // Act
        var act = () => _service.CreateAsync(SenderUserId, CreateDto());

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Ne možete zameniti sobu jer trenutno nemate dodeljenu sobu.");
        VerifyNothingWasSaved();
    }

    [Fact]
    public async Task CreateAsync_WhenReceiverHasNoRoom_ThrowsInvalidOperation()
    {
        // Arrange
        GivenSender(CreateStudent(id: 1, roomId: 10));
        GivenReceiver(CreateStudent(id: 2, roomId: null));

        // Act
        var act = () => _service.CreateAsync(SenderUserId, CreateDto());

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Student kome šaljete zahtev nema dodeljenu sobu.");
        VerifyNothingWasSaved();
    }

    [Fact]
    public async Task CreateAsync_WhenAlreadyInSameRoom_ThrowsInvalidOperation()
    {
        // Arrange - oba studenta su u sobi 10
        GivenSender(CreateStudent(id: 1, roomId: 10));
        GivenReceiver(CreateStudent(id: 2, roomId: 10));

        // Act
        var act = () => _service.CreateAsync(SenderUserId, CreateDto());

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Vi i primalac ste već u istoj sobi.");
        VerifyNothingWasSaved();
    }

    [Fact]
    public async Task CreateAsync_WhenGendersDiffer_ThrowsInvalidOperation()
    {
        // Arrange - različite sobe, ali različit pol
        GivenSender(CreateStudent(id: 1, roomId: 10, gender: Gender.Male));
        GivenReceiver(CreateStudent(id: 2, roomId: 20, gender: Gender.Female));

        // Act
        var act = () => _service.CreateAsync(SenderUserId, CreateDto());

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Zamena sobe je moguća samo između studenata istog pola.");
        VerifyNothingWasSaved();
    }

    // ---------- Duplikati / aktivni zahtevi ----------

    [Fact]
    public async Task CreateAsync_WhenPendingRequestAlreadyExistsBetweenThem_ThrowsInvalidOperation()
    {
        // Arrange
        GivenValidPair();
        _roomSwapRepositoryMock
            .Setup(r => r.HasPendingRequestBetweenAsync(1, 2))
            .ReturnsAsync(true);

        // Act
        var act = () => _service.CreateAsync(SenderUserId, CreateDto());

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Već postoji aktivan zahtev između vas i ovog studenta.");
        VerifyNothingWasSaved();
    }

    [Fact]
    public async Task CreateAsync_WhenSenderAlreadyHasActiveRequest_ThrowsInvalidOperation()
    {
        // Arrange - samo sender ima aktivan zahtev (receiver nema)
        GivenValidPair();
        _roomSwapRepositoryMock
            .Setup(r => r.HasAnyPendingRequestInvolvingAsync(1))
            .ReturnsAsync(true);

        // Act
        var act = () => _service.CreateAsync(SenderUserId, CreateDto());

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Već imate aktivan zahtev za zamenu sobe.");
        VerifyNothingWasSaved();
    }

    [Fact]
    public async Task CreateAsync_WhenReceiverAlreadyHasActiveRequest_ThrowsInvalidOperation()
    {
        // Arrange - samo receiver ima aktivan zahtev (sender nema)
        GivenValidPair();
        _roomSwapRepositoryMock
            .Setup(r => r.HasAnyPendingRequestInvolvingAsync(2))
            .ReturnsAsync(true);

        // Act
        var act = () => _service.CreateAsync(SenderUserId, CreateDto());

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Primalac već ima aktivan zahtev za zamenu sobe.");
        VerifyNothingWasSaved();
    }

    // ---------- Odgovor primaoca (RespondAsync) ----------

    private const int ReceiverUserId = 200;
    private const int RequestId = 5;
    private const int SenderDormId = 7;

    /// <summary>Postojeći zahtev studenta 1 (soba 10) ka studentu 2 (soba 20).</summary>
    private RoomSwapRequest GivenExistingRequest(RoomSwapStatus status)
    {
        var request = new RoomSwapRequest
        {
            Id = RequestId,
            SenderId = 1,
            Sender = CreateStudent(id: 1, roomId: 10),
            SenderRoomId = 10,
            SenderRoom = new DormitoryRoom { Id = 10, RoomNumber = "010", DormId = SenderDormId },
            ReceiverId = 2,
            Receiver = CreateStudent(id: 2, roomId: 20, name: "Marko", surname: "Marković"),
            ReceiverRoomId = 20,
            ReceiverRoom = new DormitoryRoom { Id = 20, RoomNumber = "020", DormId = SenderDormId },
            Status = status
        };

        _roomSwapRepositoryMock.Setup(r => r.GetByIdTrackedAsync(RequestId)).ReturnsAsync(request);
        _studentRepositoryMock.Setup(r => r.GetByUserIdAsync(ReceiverUserId)).ReturnsAsync(request.Receiver);
        return request;
    }

    private void VerifyRequestWasNotUpdated()
    {
        _roomSwapRepositoryMock.Verify(r => r.UpdateAsync(It.IsAny<RoomSwapRequest>()), Times.Never);
        _notificationServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RespondAsync_WhenAccepted_WaitsForManagerAndNotifiesSenderAndDorm()
    {
        // Arrange
        var request = GivenExistingRequest(RoomSwapStatus.Pending);

        // Act
        var result = await _service.RespondAsync(
            ReceiverUserId, RequestId, new RespondRoomSwapRequestDto { Accept = true });

        // Assert
        result.Status.Should().Be(RoomSwapStatus.PendingManagerApproval);
        result.RespondedAt.Should().NotBeNull();
        _roomSwapRepositoryMock.Verify(r => r.UpdateAsync(request), Times.Once);
        _notificationServiceMock.Verify(n => n.NotifyStudentAsync(1, It.IsAny<string>()), Times.Once);
        _notificationServiceMock.Verify(n => n.NotifyDormAsync(SenderDormId, It.IsAny<string>()), Times.Once);

        // Sobe se menjaju tek kada referent odobri zahtev
        request.Sender.DormitoryRoomId.Should().Be(10);
        request.Receiver.DormitoryRoomId.Should().Be(20);
    }

    [Fact]
    public async Task RespondAsync_WhenDeclined_RejectsRequestAndNotifiesOnlySender()
    {
        // Arrange
        var request = GivenExistingRequest(RoomSwapStatus.Pending);

        // Act
        var result = await _service.RespondAsync(
            ReceiverUserId, RequestId, new RespondRoomSwapRequestDto { Accept = false });

        // Assert
        result.Status.Should().Be(RoomSwapStatus.Rejected);
        result.RespondedAt.Should().NotBeNull();
        _roomSwapRepositoryMock.Verify(r => r.UpdateAsync(request), Times.Once);
        _notificationServiceMock.Verify(n => n.NotifyStudentAsync(1, It.IsAny<string>()), Times.Once);
        _notificationServiceMock.Verify(
            n => n.NotifyDormAsync(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task RespondAsync_WhenUserIsNotReceiver_ThrowsUnauthorizedAccess()
    {
        // Arrange - na zahtev pokušava da odgovori treći student
        GivenExistingRequest(RoomSwapStatus.Pending);
        const int otherUserId = 300;
        _studentRepositoryMock
            .Setup(r => r.GetByUserIdAsync(otherUserId))
            .ReturnsAsync(CreateStudent(id: 3, roomId: 30));

        // Act
        var act = () => _service.RespondAsync(
            otherUserId, RequestId, new RespondRoomSwapRequestDto { Accept = true });

        // Assert
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
        VerifyRequestWasNotUpdated();
    }

    [Theory]
    [InlineData(RoomSwapStatus.Accepted)]
    [InlineData(RoomSwapStatus.Rejected)]
    [InlineData(RoomSwapStatus.PendingManagerApproval)]
    [InlineData(RoomSwapStatus.RejectedByManager)]
    public async Task RespondAsync_WhenAlreadyAnswered_ThrowsInvalidOperation(RoomSwapStatus status)
    {
        // Arrange
        GivenExistingRequest(status);

        // Act
        var act = () => _service.RespondAsync(
            ReceiverUserId, RequestId, new RespondRoomSwapRequestDto { Accept = true });

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Na ovaj zahtev je već odgovoreno.");
        VerifyRequestWasNotUpdated();
    }

    // ---------- Odobrenje referenta (ApproveAsync) ----------

    private void GivenTrackedStudents(RoomSwapRequest request)
    {
        _studentRepositoryMock.Setup(r => r.GetByIdTrackedAsync(1)).ReturnsAsync(request.Sender);
        _studentRepositoryMock.Setup(r => r.GetByIdTrackedAsync(2)).ReturnsAsync(request.Receiver);
    }

    [Fact]
    public async Task ApproveAsync_WhenWaitingForManager_SwapsRoomsAndNotifiesBothStudents()
    {
        // Arrange
        var request = GivenExistingRequest(RoomSwapStatus.PendingManagerApproval);
        GivenTrackedStudents(request);

        // Act
        var result = await _service.ApproveAsync(managerUserId: 400, RequestId);

        // Assert
        result.Status.Should().Be(RoomSwapStatus.Accepted);
        request.Sender.DormitoryRoomId.Should().Be(20);
        request.Receiver.DormitoryRoomId.Should().Be(10);
        _unitOfWorkMock.Verify(u => u.ExecuteInTransactionAsync(It.IsAny<Func<Task>>()), Times.Once);
        _notificationServiceMock.Verify(n => n.NotifyStudentAsync(1, It.IsAny<string>()), Times.Once);
        _notificationServiceMock.Verify(n => n.NotifyStudentAsync(2, It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task ApproveAsync_WhenSenderChangedRoomMeanwhile_ThrowsAndNotifiesNobody()
    {
        // Arrange
        var request = GivenExistingRequest(RoomSwapStatus.PendingManagerApproval);
        GivenTrackedStudents(request);
        request.Sender.DormitoryRoomId = 99;

        // Act
        var act = () => _service.ApproveAsync(managerUserId: 400, RequestId);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
        request.Receiver.DormitoryRoomId.Should().Be(20);
        VerifyRequestWasNotUpdated();
        _notificationServiceMock.Verify(
            n => n.NotifyStudentAsync(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
    }

    // ---------- Odbijanje referenta (RejectAsync) ----------

    [Fact]
    public async Task RejectAsync_WhenWaitingForManager_RejectsAndNotifiesBothStudents()
    {
        // Arrange
        var request = GivenExistingRequest(RoomSwapStatus.PendingManagerApproval);

        // Act
        var result = await _service.RejectAsync(managerUserId: 400, RequestId);

        // Assert
        result.Status.Should().Be(RoomSwapStatus.RejectedByManager);
        _roomSwapRepositoryMock.Verify(r => r.UpdateAsync(request), Times.Once);
        _notificationServiceMock.Verify(n => n.NotifyStudentAsync(1, It.IsAny<string>()), Times.Once);
        _notificationServiceMock.Verify(n => n.NotifyStudentAsync(2, It.IsAny<string>()), Times.Once);
    }

    [Theory]
    [InlineData(RoomSwapStatus.Pending)]
    [InlineData(RoomSwapStatus.Accepted)]
    [InlineData(RoomSwapStatus.RejectedByManager)]
    public async Task RejectAsync_WhenNotWaitingForManager_ThrowsInvalidOperation(RoomSwapStatus status)
    {
        // Arrange
        GivenExistingRequest(status);

        // Act
        var act = () => _service.RejectAsync(managerUserId: 400, RequestId);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Ovaj zahtev ne čeka odobrenje referenta.");
        VerifyRequestWasNotUpdated();
    }
}
