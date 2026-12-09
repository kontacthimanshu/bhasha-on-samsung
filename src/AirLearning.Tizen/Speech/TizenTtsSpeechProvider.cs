using AirLearning.Education.Contracts;
using Tizen.Uix.Tts;

namespace AirLearning.Tizen.Speech;

/// <summary>
/// Secondary speech provider using the TV's TTS engine (T149, R7). It speaks only utterances that
/// the content marks <c>ttsAllowed</c>, and only when the engine has a voice for the locale's
/// language. Samsung TVs often lack a Hindi voice, so for those utterances CanSpeak is false and
/// the sequencer reports the speech as unavailable. Nothing is faked. The supported voices are
/// listed for the capability matrix (Gate H). Completion comes from UtteranceCompleted.
/// </summary>
public sealed class TizenTtsSpeechProvider : ISpeechProvider, IDisposable
{
    private readonly TtsClient _client = new();
    private readonly TaskCompletionSource<bool> _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Func<SpeechDefinition, bool> _ttsAllowed;
    private TaskCompletionSource<bool>? _utterance;
    private int _utteranceId = -1;

    /// <param name="ttsAllowed">Whether the content allows TTS for this utterance (from the package).</param>
    public TizenTtsSpeechProvider(Func<SpeechDefinition, bool> ttsAllowed)
    {
        _ttsAllowed = ttsAllowed;
        _client.StateChanged += (_, e) => { if (e.Current == State.Ready) _ready.TrySetResult(true); };
        _client.UtteranceCompleted += (_, e) => { if (e.UtteranceId == _utteranceId) _utterance?.TrySetResult(true); };
        _client.ErrorOccurred += (_, e) => _utterance?.TrySetException(new InvalidOperationException($"TTS error: {e.ErrorValue}"));
        _client.Prepare();
    }

    public string ProviderId => "tizen-tts";

    /// <summary>"lang/voiceType" of every voice the TV's engine reports (logged for the capability matrix).</summary>
    public IReadOnlyList<string> SupportedVoices =>
        _client.GetSupportedVoices().Select(v => $"{v.Language}/{v.VoiceType}").ToList();

    public bool CanSpeak(SpeechDefinition speech)
    {
        if (!_ttsAllowed(speech) || _client.CurrentState is State.Unavailable) return false;
        var lang = speech.Locale.Split('-')[0];
        try { return _client.GetSupportedVoices().Any(v => v.Language.StartsWith(lang, StringComparison.OrdinalIgnoreCase)); }
        catch (InvalidOperationException) { return false; }
    }

    public async Task SpeakAsync(SpeechDefinition speech, SpeechOptions options, CancellationToken ct)
    {
        if (await Task.WhenAny(_ready.Task, Task.Delay(TimeSpan.FromSeconds(5), ct)) != _ready.Task)
        {
            ct.ThrowIfCancellationRequested();
            throw new TimeoutException("TTS engine did not become ready.");
        }
        var voice = _client.GetSupportedVoices().First(v => v.Language.StartsWith(speech.Locale.Split('-')[0], StringComparison.OrdinalIgnoreCase));
        var range = _client.GetSpeedRange();
        var speed = (int)Math.Round(Math.Clamp(range.Normal * options.Rate, range.Min, range.Max));
        _utterance = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _utteranceId = _client.AddText(speech.Text, voice.Language, (int)voice.VoiceType, speed);
        _client.Play();
        try
        {
            using (ct.Register(() => _utterance.TrySetCanceled(ct)))
                await _utterance.Task;
        }
        finally
        {
            if (_client.CurrentState is State.Playing or State.Paused) _client.Stop();
        }
    }

    public void Dispose()
    {
        try { _client.Unprepare(); } catch (InvalidOperationException) { }
        _client.Dispose();
    }
}
