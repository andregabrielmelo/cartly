namespace Cartly.SharedKernel;

public interface IDomainEvent : INotification
{
    DateTime DateOccurred { get; }
}
