using Microsoft.EntityFrameworkCore;
using DormMS.Server.DTOs;
using DormMS.Server.Repositories.Interfaces;
using DormMS.Server.Models;

namespace DormMS.Server.Repositories.Implementations;

public class RankingResultRepository : IRankingResultRepository
{
    private readonly AppDbContext _context;

    public RankingResultRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<RankingResult>> GetByCompetitionTrackedAsync(
        int competitionId, bool? isFreshman = null, AssignmentStatus? status = null)
    {
        var query = _context.RankingResults
            .Include(r => r.Student)
            .Where(r => r.CompetitionId == competitionId);

        if (isFreshman.HasValue)
            query = query.Where(r => r.IsFreshman == isFreshman.Value);

        if (status.HasValue)
            query = query.Where(r => r.Status == status.Value);

        return await query.ToListAsync();
    }

    public async Task<RankingResult?> GetByIdTrackedAsync(int id)
    {
        return await _context.RankingResults
            .Include(r => r.Student)
            .FirstOrDefaultAsync(r => r.Id == id);
    }

    public async Task<RankingResult?> GetByStudentIdTrackedAsync(int studentId)
    {
        return await _context.RankingResults
            .FirstOrDefaultAsync(r => r.StudentId == studentId);
    }

    public async Task ReplaceForCompetitionAsync(int competitionId, IEnumerable<RankingResult> newResults)
    {
        var oldResults = await _context.RankingResults
            .Where(r => r.CompetitionId == competitionId)
            .ToListAsync();

        _context.RankingResults.RemoveRange(oldResults);
        _context.RankingResults.AddRange(newResults);
    }

    public async Task UpdateAsync(RankingResult rankingResult)
    {
        await _context.SaveChangesAsync();
    }
}
