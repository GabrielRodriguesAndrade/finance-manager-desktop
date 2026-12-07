using System;

namespace FinanceManager.Domain.Common;

public abstract class AuditableEntity : Entity
{
    protected AuditableEntity()
        : base()
    {
        CreatedAtUtc = DateTimeOffset.UnixEpoch;
        UpdatedAtUtc = DateTimeOffset.UnixEpoch;
    }

    protected AuditableEntity(DateTimeOffset createdAtUtc)
        : this(Guid.NewGuid(), createdAtUtc)
    {
    }

    protected AuditableEntity(Guid id, DateTimeOffset createdAtUtc)
        : base(id)
    {
        CreatedAtUtc = EnsureUtc(createdAtUtc, nameof(createdAtUtc));
        UpdatedAtUtc = CreatedAtUtc;
    }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    protected void MarkUpdated(DateTimeOffset updatedAtUtc)
    {
        var utcTimestamp = EnsureUtc(updatedAtUtc, nameof(updatedAtUtc));
        ArgumentOutOfRangeException.ThrowIfLessThan(utcTimestamp, CreatedAtUtc, nameof(updatedAtUtc));
        UpdatedAtUtc = utcTimestamp;
    }

    private static DateTimeOffset EnsureUtc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must use UTC.", parameterName);
        }

        return value;
    }
}
