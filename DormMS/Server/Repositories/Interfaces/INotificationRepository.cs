namespace DormMS.Server.Repositories.Interfaces;

using DormMS.Server.DTOs;
using DormMS.Server.Models;

public interface INotificationRepository
{
    Task<List<NotificationDto>> GetForStudentAsync(int studentId, bool unreadOnly);
    Task<PagedResultDto<NotificationDto>> GetForStudentPagedAsync(int studentId, int pageNumber, int pageSize, bool unreadOnly);
    Task<PagedResultDto<NotificationDto>> GetForDormPagedAsync(int dormId, int pageNumber, int pageSize, bool unreadOnly);
    Task<Notification?> GetByIdTrackedAsync(int id);
    Task AddAsync(Notification notification);
    Task UpdateAsync(Notification notification);
}
