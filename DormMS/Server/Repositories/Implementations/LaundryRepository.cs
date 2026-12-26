using Microsoft.EntityFrameworkCore;
using DormMS.Server.Repositories.Interfaces;
using DormMS.Server.Models;

namespace DormMS.Server.Repositories.Implementations;

public class LaundryRepository : ILaundryRepository
{
    private readonly AppDbContext _context;

    public LaundryRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<LaundryMachine>> GetAllMachinesAsync()
    {
        return await _context.LaundryMachines
            .Include(m => m.Dorm)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<List<LaundryMachine>> GetMachinesByDormAsync(int dormId)
    {
        return await _context.LaundryMachines
            .Include(m => m.Dorm)
            .AsNoTracking()
            .Where(m => m.DormId == dormId)
            .ToListAsync();
    }

    public async Task<LaundryMachine?> GetMachineWithDormAsync(int id)
    {
        return await _context.LaundryMachines
            .Include(m => m.Dorm)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == id);
    }

    public async Task<LaundryMachine?> GetMachineTrackedAsync(int id)
    {
        return await _context.LaundryMachines.FindAsync(id);
    }

    public async Task AddMachineAsync(LaundryMachine machine)
    {
        await _context.LaundryMachines.AddAsync(machine);
        await _context.SaveChangesAsync();
    }

    public async Task UpdateMachineAsync(LaundryMachine machine)
    {
        await _context.SaveChangesAsync();
    }

    public async Task DeleteMachineAsync(LaundryMachine machine)
    {
        _context.LaundryMachines.Remove(machine);
        await _context.SaveChangesAsync();
    }

    // MapToReservationDto cita i masinu i studenta, zato se ucitavaju oba.
    public async Task<List<LaundryReservation>> GetActiveReservationsForMachineAsync(
        int machineId, DateTime from, DateTime to)
    {
        return await _context.LaundryReservations
            .Include(r => r.LaundryMachine)
            .Include(r => r.Student)
            .AsNoTracking()
            .Where(r => r.LaundryMachineId == machineId &&
                        r.StartTime >= from &&
                        r.StartTime < to &&
                        r.Status != LaundryReservationStatus.Cancelled)
            .ToListAsync();
    }

    public async Task<List<LaundryReservation>> GetReservationsByStudentAsync(int studentId)
    {
        return await _context.LaundryReservations
            .Include(r => r.LaundryMachine)
            .Include(r => r.Student)
            .AsNoTracking()
            .Where(r => r.StudentId == studentId)
            .OrderByDescending(r => r.StartTime)
            .ToListAsync();
    }

    public async Task<List<LaundryReservation>> GetReservationsByMachineAsync(int machineId)
    {
        return await _context.LaundryReservations
            .Include(r => r.LaundryMachine)
            .Include(r => r.Student)
            .AsNoTracking()
            .Where(r => r.LaundryMachineId == machineId)
            .OrderByDescending(r => r.StartTime)
            .ToListAsync();
    }

    public async Task<LaundryReservation?> GetStudentReservationTrackedAsync(int reservationId, int studentId)
    {
        return await _context.LaundryReservations
            .FirstOrDefaultAsync(r => r.Id == reservationId && r.StudentId == studentId);
    }

    public async Task<bool> HasOverlappingReservationAsync(int machineId, DateTime startTime, DateTime endTime)
    {
        return await _context.LaundryReservations
            .AnyAsync(r => r.LaundryMachineId == machineId &&
                           r.Status != LaundryReservationStatus.Cancelled &&
                           r.StartTime < endTime && r.EndTime > startTime);
    }

    public async Task<int> CountActiveReservationsForStudentAsync(int studentId, DateTime from, DateTime to)
    {
        return await _context.LaundryReservations
            .CountAsync(r => r.StudentId == studentId &&
                             r.StartTime >= from &&
                             r.StartTime < to &&
                             r.Status != LaundryReservationStatus.Cancelled);
    }

    // Posle snimanja ucitava masinu i studenta, da bi servis mogao da napravi DTO.
    public async Task AddReservationAsync(LaundryReservation reservation)
    {
        await _context.LaundryReservations.AddAsync(reservation);
        await _context.SaveChangesAsync();

        await _context.Entry(reservation).Reference(r => r.LaundryMachine).LoadAsync();
        await _context.Entry(reservation).Reference(r => r.Student).LoadAsync();
    }

    public async Task UpdateReservationAsync(LaundryReservation reservation)
    {
        await _context.SaveChangesAsync();
    }
}
