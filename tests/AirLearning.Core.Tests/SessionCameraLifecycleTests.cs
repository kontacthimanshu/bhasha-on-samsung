using AirLearning.Core.Session;

namespace AirLearning.Core.Tests;

/// <summary>T040 — camera lifecycle in the learning session.</summary>
public class SessionCameraLifecycleTests
{
    private sealed class RecordingCapture : IAsyncDisposable
    {
        public bool Disposed;
        public ValueTask DisposeAsync() { Disposed = true; return default; }
    }

    [Fact]
    public void NoCapture_BeforeAuthorization()
    {
        var session = new LearningSession();
        Assert.False(session.CameraAuthorized);
        Assert.Throws<InvalidOperationException>(() => session.MarkCaptureStarted(new RecordingCapture()));
        Assert.False(session.CaptureActive);
        Assert.False(session.CameraIndicator.IsOn);
    }

    [Fact]
    public void HidingPreview_KeepsCaptureActive_AndIndicatorOn()
    {
        var session = new LearningSession();
        session.Authorize();
        session.MarkCaptureStarted(new RecordingCapture());
        session.HidePreview();
        Assert.False(session.PreviewVisible);
        Assert.True(session.CaptureActive);
        Assert.True(session.CameraIndicator.IsOn);
        Assert.Contains("Camera on", session.CameraIndicator.Label);
    }

    [Fact]
    public async Task StopCapture_ClearsCaptureActive_AndReleasesCapture()
    {
        var session = new LearningSession();
        var changes = 0;
        session.StateChanged += (_, _) => changes++;
        session.Authorize();
        var capture = new RecordingCapture();
        session.MarkCaptureStarted(capture);
        await session.StopCaptureAsync();
        Assert.False(session.CaptureActive);
        Assert.True(capture.Disposed);
        Assert.False(session.CameraIndicator.IsOn);
        Assert.Contains("Camera off", session.CameraIndicator.Label);
        Assert.True(changes >= 3);
    }

    [Fact]
    public async Task RevokingAuthorization_StopsCapture()
    {
        var session = new LearningSession();
        session.Authorize();
        var capture = new RecordingCapture();
        session.MarkCaptureStarted(capture);
        await session.RevokeAuthorizationAsync();
        Assert.False(session.CameraAuthorized);
        Assert.False(session.CaptureActive);
        Assert.True(capture.Disposed);
    }
}

/// <summary>T189: the session-length limit counts active time only and pauses without stopping the camera.</summary>
public class SessionDurationTests
{
    private sealed class Capture : IAsyncDisposable { public bool Disposed; public ValueTask DisposeAsync() { Disposed = true; return default; } }

    [Fact]
    public void Limit_PausesOnce_CameraKeepsRunning_PausedTimeDoesNotCount()
    {
        var s = new AirLearning.Core.Session.LearningSession { DurationLimit = TimeSpan.FromMinutes(20) };
        s.Authorize();
        var cap = new Capture();
        s.MarkCaptureStarted(cap);
        var t0 = s.StartedAt!.Value;
        var reached = 0;
        s.DurationReached += (_, _) => reached++;

        s.CheckDuration(t0.AddMinutes(10));
        Assert.Equal(0, reached);
        s.Pause(t0.AddMinutes(10));
        s.Resume(t0.AddMinutes(40)); // a 30-minute break does not count
        s.CheckDuration(t0.AddMinutes(45));
        Assert.Equal(0, reached);
        s.CheckDuration(t0.AddMinutes(51));
        Assert.Equal(1, reached);
        Assert.Equal(AirLearning.Core.Session.SessionState.Paused, s.State);
        Assert.True(s.CaptureActive);   // pause is not camera shutdown
        Assert.False(cap.Disposed);
        s.CheckDuration(t0.AddMinutes(60));
        Assert.Equal(1, reached);

        s.ExtendDuration(TimeSpan.FromMinutes(10));
        s.Resume(t0.AddMinutes(60));
        s.CheckDuration(t0.AddMinutes(68)); // 21 + 8 = 29 active minutes < 30
        Assert.Equal(1, reached);
        s.CheckDuration(t0.AddMinutes(71));
        Assert.Equal(2, reached);
    }
}
