namespace AirLearning.Core.Privacy;

/// <summary>How long a piece of data may live (data-model.md lifetime classes, T028).</summary>
public enum DataLifetime
{
    /// <summary>Released when the frame is processed.</summary>
    TransientFrame,
    /// <summary>Released when the attempt ends (recognized, cancelled, cleared).</summary>
    TransientAttempt,
    /// <summary>Released when the session ends; never written to storage.</summary>
    Session,
    /// <summary>Parent settings; the only user data that may be persisted.</summary>
    PersistentSettings,
    /// <summary>Shipped, reviewed content and models (no user data).</summary>
    Package,
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class DataLifetimeAttribute : Attribute
{
    public DataLifetimeAttribute(DataLifetime lifetime) => Lifetime = lifetime;
    public DataLifetime Lifetime { get; }
}

/// <summary>Decides whether a type may be written to persistent storage (FR-088, Principle XIX).</summary>
public interface IPrivacyPolicy
{
    bool MayPersist(Type type);
}

/// <summary>
/// Persistence is allowed only for <see cref="DataLifetime.PersistentSettings"/> types and the
/// aggregate-only <see cref="Diagnostics.DiagnosticsSnapshot"/> (and the latter only with opt-in).
/// </summary>
public sealed class DefaultPrivacyPolicy : IPrivacyPolicy
{
    public DefaultPrivacyPolicy(bool diagnosticsOptIn = false) => DiagnosticsOptIn = diagnosticsOptIn;

    public bool DiagnosticsOptIn { get; }

    public bool MayPersist(Type type)
    {
        if (type == typeof(Diagnostics.DiagnosticsSnapshot)) return DiagnosticsOptIn;
        var attr = (DataLifetimeAttribute?)Attribute.GetCustomAttribute(type, typeof(DataLifetimeAttribute));
        return attr?.Lifetime == DataLifetime.PersistentSettings;
    }

    public static DataLifetime? LifetimeOf(Type type) =>
        ((DataLifetimeAttribute?)Attribute.GetCustomAttribute(type, typeof(DataLifetimeAttribute)))?.Lifetime;
}
