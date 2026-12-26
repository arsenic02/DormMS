using DormMS.Server.Models;
using DormMS.Server.Repositories.Interfaces;

namespace DormMS.Server.Repositories.Implementations;

// Deli isti (scoped) AppDbContext sa repozitorijumima, pa njihovi SaveChanges pozivi ulaze u istu transakciju.
public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;

    public UnitOfWork(AppDbContext context)
    {
        _context = context;
    }

    public async Task ExecuteInTransactionAsync(Func<Task> action)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            await action();
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }
}
