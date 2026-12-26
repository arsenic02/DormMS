namespace DormMS.Server.Services;

using DormMS.Server.DTOs;
using DormMS.Server.Models;
using DormMS.Server.Repositories.Interfaces;
using DormMS.Server.Services.Interfaces;

public class NotificationService : INotificationService
{
    private readonly INotificationRepository _notificationRepository;

    public NotificationService(INotificationRepository notificationRepository)
    {
        _notificationRepository = notificationRepository;
    }

    public async Task NotifyStudentAsync(int studentId, string message)
    {
        var notification = new Notification
        {
            StudentId = studentId,
            Message = message,
            // CreatedAt = DateTime.UtcNow
            CreatedAt = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified)
        };

        await _notificationRepository.AddAsync(notification);
    }

    public async Task NotifyDormAsync(int dormId, string message)
    {
        var notification = new Notification
        {
            DormId = dormId,
            Message = message,
            // CreatedAt = DateTime.UtcNow
            CreatedAt = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified)
        };

        await _notificationRepository.AddAsync(notification);
    }

    public Task<List<NotificationDto>> GetForStudentAsync(int studentId, bool unreadOnly = false)
        => _notificationRepository.GetForStudentAsync(studentId, unreadOnly);

    public Task<PagedResultDto<NotificationDto>> GetForStudentPagedAsync(int studentId, int pageNumber, int pageSize, bool unreadOnly = false)
        => _notificationRepository.GetForStudentPagedAsync(studentId, pageNumber, pageSize, unreadOnly);

    public Task<PagedResultDto<NotificationDto>> GetForDormPagedAsync(int dormId, int pageNumber, int pageSize, bool unreadOnly = false)
        => _notificationRepository.GetForDormPagedAsync(dormId, pageNumber, pageSize, unreadOnly);

    public async Task MarkAsReadAsync(int notificationId)
    {
        var notification = await _notificationRepository.GetByIdTrackedAsync(notificationId)
            ?? throw new KeyNotFoundException("Notifikacija nije pronađena.");

        notification.IsRead = true;
        await _notificationRepository.UpdateAsync(notification);
    }
}