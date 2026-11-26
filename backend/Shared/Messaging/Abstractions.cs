namespace Ticketing.Shared.Messaging;

/// <summary>
/// Queues an event in the service's own database. The event is persisted by the same
/// SaveChanges/transaction as the business change and published afterwards.
/// </summary>
public interface IOutbox
{
    void Add(IntegrationEvent integrationEvent);
}

/// <summary>
/// Handles one consumed event. It runs inside a database transaction that also records
/// the message id, so a redelivered message is processed only once.
/// </summary>
public interface IIntegrationEventHandler<in TEvent> where TEvent : IntegrationEvent
{
    Task HandleAsync(TEvent integrationEvent, CancellationToken cancellationToken);
}

/// <summary>Side effects that must only happen once the surrounding transaction has committed.</summary>
public interface IPostCommitActions
{
    void Add(Func<CancellationToken, Task> action);
}

public sealed class PostCommitActions : IPostCommitActions
{
    private readonly List<Func<CancellationToken, Task>> _actions = [];

    public void Add(Func<CancellationToken, Task> action) => _actions.Add(action);

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        foreach (var action in _actions)
            await action(cancellationToken);

        _actions.Clear();
    }
}
