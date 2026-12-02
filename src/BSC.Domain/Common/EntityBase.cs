using BSC.Shared;

namespace BSC.Domain.Common;

public abstract class Entity<TId> where TId : notnull
{
    public TId Id { get; protected set; } = default!;
    public string? CreatedBy { get; protected set; }
    public DateTime CreationDateUtc { get; protected set; } = DateTime.UtcNow;
    public string? RevisedBy { get; protected set; }
    public DateTime? RevisionDateUtc { get; protected set; }
    public RecordStatus Status { get; protected set; } = RecordStatus.Active;
    public byte[] RowVersion { get; protected set; } = [];

    protected void TouchRevision(string actorId)
    {
        RevisedBy = actorId;
        RevisionDateUtc = DateTime.UtcNow;
    }
}

public abstract class AggregateRoot<TId> : Entity<TId> where TId : notnull
{
    private readonly List<IDomainEvent> _domainEvents = [];
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    protected void RaiseDomainEvent(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);
    public void ClearDomainEvents() => _domainEvents.Clear();
}
