using System.Collections.Concurrent;
using AirLearning.Education.Contracts;
using AirLearning.Education.Feedback;

namespace AirLearning.Education.Tests.Fakes;

/// <summary>TEST-ONLY speech provider. Playback "ends" when the test releases it, or after a delay.</summary>
public sealed class FakeSpeechProvider : ISpeechProvider
{
    private int _active;
    public string ProviderId => "fake";
    public TimeSpan Duration { get; set; } = TimeSpan.FromMilliseconds(20);
    public ConcurrentQueue<string> Started { get; } = new();
    public ConcurrentQueue<string> Finished { get; } = new();
    public int MaxConcurrent { get; private set; }
    public Func<SpeechDefinition, bool> Can { get; set; } = _ => true;
    public bool CanSpeak(SpeechDefinition speech) => Can(speech);

    public async Task SpeakAsync(SpeechDefinition speech, SpeechOptions options, CancellationToken ct)
    {
        var now = Interlocked.Increment(ref _active);
        MaxConcurrent = Math.Max(MaxConcurrent, now);
        Started.Enqueue(speech.SpeechId);
        try
        {
            await Task.Delay(Duration, ct);
            Finished.Enqueue(speech.SpeechId);
        }
        finally { Interlocked.Decrement(ref _active); }
    }
}

/// <summary>TEST-ONLY renderer that records each scene and "renders" exactly its objects.</summary>
public sealed class RecordingSceneRenderer : ISceneRenderer
{
    public List<Scene> Scenes { get; } = new();
    public Task<int> RenderAsync(Scene scene, CancellationToken ct)
    {
        Scenes.Add(scene);
        return Task.FromResult(scene.Objects.Count);
    }
}
