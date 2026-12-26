using DormMS.Server.DTOs;
using DormMS.Server.Models;

namespace DormMS.Server.Repositories.Interfaces;

public interface IRankingResultRepository
{
    Task<List<RankingResult>> GetByCompetitionTrackedAsync(
        int competitionId, bool? isFreshman = null, AssignmentStatus? status = null);
    Task<RankingResult?> GetByIdTrackedAsync(int id);
    Task<RankingResult?> GetByStudentIdTrackedAsync(int studentId);

    // Ne snima izmene: pozivalac ih snima zajedno sa promenom statusa konkursa.
    Task ReplaceForCompetitionAsync(int competitionId, IEnumerable<RankingResult> newResults);
    Task UpdateAsync(RankingResult rankingResult);
}
