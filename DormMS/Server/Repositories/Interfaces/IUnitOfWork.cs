namespace DormMS.Server.Repositories.Interfaces;

public interface IUnitOfWork
{
    // Sve izmene iz action se potvrdjuju zajedno; ako action baci izuzetak, nijedna se ne upisuje.
    Task ExecuteInTransactionAsync(Func<Task> action);
}
