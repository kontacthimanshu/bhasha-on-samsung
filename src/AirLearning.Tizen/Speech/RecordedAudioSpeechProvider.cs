using AirLearning.Education.Contracts;
using Tizen.Multimedia;

namespace AirLearning.Tizen.Speech;

/// <summary>
/// Plays validated recorded audio packaged with the content (T148, primary provider, R7). It uses
/// Tizen.Multimedia <see cref="Player"/>, applies the parent's volume and rate, and completes only
/// on the player's PlaybackCompleted event (no fake completion, §4.5). Cancelling stops playback at once.
/// Needs no privilege: the files are in the app's own res/ folder.
/// </summary>
public sealed class RecordedAudioSpeechProvider : ISpeechProvider
{
    public string ProviderId => "recorded";

    public bool CanSpeak(SpeechDefinition speech) => speech.AudioPath is { } p && File.Exists(p);

    public async Task SpeakAsync(SpeechDefinition speech, SpeechOptions options, CancellationToken ct)
    {
        if (!CanSpeak(speech)) throw new InvalidOperationException($"No recorded audio for {speech.SpeechId}.");
        using var player = new Player();
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Completed(object? s, EventArgs e) => done.TrySetResult(true);
        void Error(object? s, PlayerErrorOccurredEventArgs e) => done.TrySetException(new InvalidOperationException($"Audio playback failed: {e.Error}"));
        player.PlaybackCompleted += Completed;
        player.ErrorOccurred += Error;
        try
        {
            player.SetSource(new MediaUriSource(speech.AudioPath!));
            await player.PrepareAsync();
            player.Volume = (float)Math.Clamp(options.Volume, 0, 1);
            if (Math.Abs(options.Rate - 1.0) > 0.01) player.SetPlaybackRate((float)Math.Clamp(options.Rate, 0.5, 2.0));
            player.Start();
            using (ct.Register(() => done.TrySetCanceled(ct)))
                await done.Task;
        }
        finally
        {
            player.PlaybackCompleted -= Completed;
            player.ErrorOccurred -= Error;
            if (player.State is PlayerState.Playing or PlayerState.Paused) player.Stop();
            if (player.State != PlayerState.Idle) player.Unprepare();
        }
    }
}
