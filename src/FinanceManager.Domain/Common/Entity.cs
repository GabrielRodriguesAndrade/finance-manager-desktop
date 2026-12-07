using System;

namespace FinanceManager.Domain.Common;

public abstract class Entity
{
    protected Entity()
        : this(Guid.NewGuid())
    {
    }

    protected Entity(Guid id)
    {
        EnsureNotEmpty(id, nameof(id));
        Id = id;
    }

    public Guid Id { get; private set; }

    protected static void EnsureNotEmpty(Guid value, string parameterName)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(value, Guid.Empty, parameterName);
    }
}
