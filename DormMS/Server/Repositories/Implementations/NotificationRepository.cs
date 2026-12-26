namespace DormMS.Server.Repositories.Implementations;

using DormMS.Server.DTOs;
using DormMS.Server.Models;
using DormMS.Server.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

public class NotificationRepository : INotificationRepository
{
    private readonly AppDbContext _context;

    public NotificationRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<NotificationDto>> GetForStudentAsync(int studentId, bool unreadOnly)
    {
        var query = _context.Notifications.Where(n => n.StudentId == studentId);

        return await ProjectToDto(Filter(query, unreadOnly)).ToListAsync();
    }

    public Task<PagedResultDto<NotificationDto>> GetForStudentPagedAsync(
        int studentId, int pageNumber, int pageSize, bool unreadOnly)
    {
        var query = _context.Notifications.Where(n => n.StudentId == studentId);

        return ToPagedResultAsync(Filter(query, unreadOnly), pageNumber, pageSize);
    }

    public Task<PagedResultDto<NotificationDto>> GetForDormPagedAsync(
        int dormId, int pageNumber, int pageSize, bool unreadOnly)
    {
        var query = _context.Notifications.Where(n => n.DormId == dormId);

        return ToPagedResultAsync(Filter(query, unreadOnly), pageNumber, pageSize);
    }

    public async Task<Notification?> GetByIdTrackedAsync(int id)
    {
        return await _context.Notifications.FindAsync(id);
    }

    public async Task AddAsync(Notification notification)
    {
        await _context.Notifications.AddAsync(notification);
        await _context.SaveChangesAsync();
    }

    public async Task UpdateAsync(Notification notification)
    {
        await _context.SaveChangesAsync();
    }

    private static IQueryable<Notification> Filter(IQueryable<Notification> query, bool unreadOnly)
        => unreadOnly ? query.Where(n => !n.IsRead) : query;

    private static IQueryable<NotificationDto> ProjectToDto(IQueryable<Notification> query)
        => query
            .AsNoTracking()
            .OrderByDescending(n => n.CreatedAt)
            .Select(n => new NotificationDto
            {
                Id = n.Id,
                Message = n.Message,
                IsRead = n.IsRead,
                CreatedAt = n.CreatedAt
            });

    private static async Task<PagedResultDto<NotificationDto>> ToPagedResultAsync(
        IQueryable<Notification> query, int pageNumber, int pageSize)
    {
        var totalCount = await query.CountAsync();

        var items = await ProjectToDto(query)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResultDto<NotificationDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = pageNumber,
            PageSize = pageSize
        };
    }
}
