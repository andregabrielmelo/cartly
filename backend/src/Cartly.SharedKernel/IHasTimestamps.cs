namespace Cartly.SharedKernel;

/// <summary>
/// An entity whose creation and last change times are kept by the persistence layer: it sets
/// <see cref="CreatedAtUtc"/> when the entity is added and moves <see cref="UpdatedAtUtc"/>
/// forward on every save that changes it, or (for an aggregate root) any entity inside it.
/// An entity opts in by implementing it and declaring both properties with a private setter,
/// which EF writes through: <c>public DateTimeOffset CreatedAtUtc { get; private set; }</c>.
/// The domain never sets them itself.
/// </summary>
public interface IHasTimestamps
{
    DateTimeOffset CreatedAtUtc { get; }

    DateTimeOffset UpdatedAtUtc { get; }
}

public abstract class HasTimestamps : IHasTimestamps
{
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
}
