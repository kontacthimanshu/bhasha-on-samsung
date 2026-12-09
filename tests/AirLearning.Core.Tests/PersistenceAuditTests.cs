using AirLearning.Core.Diagnostics;
using AirLearning.Core.Privacy;
using AirLearning.Core.Session;
using AirLearning.Core.Settings;

namespace AirLearning.Core.Tests;

/// <summary>T163: after a scripted session, the app data directory holds only settings and opted-in aggregate diagnostics.</summary>
public class PersistenceAuditTests
{
    private sealed class FakeCapture : IAsyncDisposable
    {
        public bool Disposed;
        public ValueTask DisposeAsync() { Disposed = true; return default; }
    }

    [Fact]
    public async Task ScriptedSession_LeavesOnlySettingsAndAggregateDiagnostics()
    {
        var dir = Directory.CreateTempSubdirectory("pxr-audit").FullName;
        try
        {
            var settings = new FileSettingsStore(dir);
            var diagnostics = new InMemoryDiagnostics();
            var resources = new SessionResourceManager();
            var session = new LearningSession();

            settings.Save(new ParentConfiguration { Language = "hi", DiagnosticsOptIn = true });
            session.Authorize();
            var capture = new FakeCapture();
            session.MarkCaptureStarted(capture);

            // Transient data held during the session (in memory only).
            var frames = new List<byte[]> { new byte[640 * 480 * 3] };
            var strokes = new List<double[]> { new double[] { 0.1, 0.2, 0.3 } };
            resources.Register(DataLifetime.TransientFrame, "frame-pool", () => frames.Clear());
            resources.Register(DataLifetime.TransientAttempt, "attempt-strokes", () => strokes.Clear());
            resources.Register(DataLifetime.Session, "session-cache", () => { });
            diagnostics.Record(new DiagnosticEvent(DiagnosticEventKind.RecognitionOutcome, "Accepted"));
            diagnostics.ObserveLatency("capture-to-trail", 42);

            resources.OnAttemptEnded();
            Assert.Empty(strokes);
            await session.StopCaptureAsync();
            resources.OnCaptureStopped();
            Assert.Empty(frames);
            Assert.True(capture.Disposed);
            await session.TerminateAsync();
            resources.OnSessionEnded();
            Assert.Equal(0, resources.Total);

            DiagnosticsExport.Write(dir, diagnostics.Snapshot(), settings.Load().DiagnosticsOptIn);

            var files = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Select(Path.GetFileName).OrderBy(f => f).ToList();
            Assert.Equal(new[] { DiagnosticsExport.FileName, FileSettingsStore.FileName }, files);
            foreach (var f in Directory.EnumerateFiles(dir))
            {
                var bytes = File.ReadAllBytes(f);
                Assert.True(bytes.Length < 64 * 1024, $"{f} is suspiciously large");
                Assert.False(bytes.Take(3).SequenceEqual(new byte[] { 0xFF, 0xD8, 0xFF }), "JPEG data");
                Assert.False(bytes.Take(4).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47 }), "PNG data");
                var text = File.ReadAllText(f);
                Assert.DoesNotContain("\"x\"", text, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("PXR", text, StringComparison.Ordinal);
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void WithoutOptIn_NoDiagnosticsFileIsWritten()
    {
        var dir = Directory.CreateTempSubdirectory("pxr-audit2").FullName;
        try
        {
            Assert.Null(DiagnosticsExport.Write(dir, new InMemoryDiagnostics().Snapshot(), optedIn: false));
            Assert.Empty(Directory.EnumerateFiles(dir));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void PersistentData_CannotBeRegisteredAsSessionResource() =>
        Assert.Throws<ArgumentException>(() => new SessionResourceManager().Register(DataLifetime.PersistentSettings, "x", () => { }));

    [Fact]
    public void ReleaseFailures_DoNotStopOtherReleases()
    {
        var m = new SessionResourceManager();
        var released = 0;
        m.Register(DataLifetime.Session, "a", () => released++);
        m.Register(DataLifetime.Session, "bad", () => throw new InvalidOperationException());
        m.Register(DataLifetime.Session, "c", () => released++);
        var failures = 0;
        m.ReleaseFailed += (_, _) => failures++;
        m.OnSessionEnded();
        Assert.Equal(2, released);
        Assert.Equal(1, failures);
    }
}
