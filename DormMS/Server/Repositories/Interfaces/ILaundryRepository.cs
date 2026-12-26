using DormMS.Server.Models;

namespace DormMS.Server.Repositories.Interfaces;

public interface ILaundryRepository
{
    // Masine
    Task<List<LaundryMachine>> GetAllMachinesAsync();
    Task<List<LaundryMachine>> GetMachinesByDormAsync(int dormId);
    Task<LaundryMachine?> GetMachineWithDormAsync(int id);
    Task<LaundryMachine?> GetMachineTrackedAsync(int id);
    Task AddMachineAsync(LaundryMachine machine);
    Task UpdateMachineAsync(LaundryMachine machine);
    Task DeleteMachineAsync(LaundryMachine machine);

    // Rezervacije
    Task<List<LaundryReservation>> GetActiveReservationsForMachineAsync(int machineId, DateTime from, DateTime to);
    Task<List<LaundryReservation>> GetReservationsByStudentAsync(int studentId);
    Task<List<LaundryReservation>> GetReservationsByMachineAsync(int machineId);
    Task<LaundryReservation?> GetStudentReservationTrackedAsync(int reservationId, int studentId);
    Task<bool> HasOverlappingReservationAsync(int machineId, DateTime startTime, DateTime endTime);
    Task<int> CountActiveReservationsForStudentAsync(int studentId, DateTime from, DateTime to);
    Task AddReservationAsync(LaundryReservation reservation);
    Task UpdateReservationAsync(LaundryReservation reservation);
}
