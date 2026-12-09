namespace AirLearning.Core.Session;

/// <summary>The parent's camera authorization decision (FR-086). Capture never starts without it.</summary>
public interface ICameraAuthorization
{
    bool IsAuthorized { get; }
}

/// <summary>A fixed authorization decision, e.g. the companion acting on an authenticated TV's request.</summary>
public sealed class StaticCameraAuthorization : ICameraAuthorization
{
    public StaticCameraAuthorization(bool authorized) => IsAuthorized = authorized;
    public bool IsAuthorized { get; }
}
