using AirLearning.Recognition.Contracts;
using AirLearning.Writing.Rasterization;
using AirLearning.Writing.Reconstruction;
using AirLearning.Writing.StateMachine;

namespace AirLearning.Recognition.Session;

/// <summary>
/// Runs recognition for a completed attempt off the UI thread (T101). It reconstructs the strokes,
/// builds the PXR canvas, and calls the recognizer or the number assembler. Results whose attempt
/// generation is no longer current are dropped, for example after undo, clear or cancel during
/// recognition. The transient canvas and strokes are released when the call returns (FR-087).
/// </summary>
public sealed class RecognitionCoordinator
{
    private readonly IRecognizer _recognizer;
    private readonly INumberAssembler? _numbers;
    private readonly CharacterRasterizer _rasterizer;
    private readonly StrokeReconstructor _reconstructor;
    private readonly Func<int> _currentGeneration;

    public RecognitionCoordinator(IRecognizer recognizer, CharacterRasterizer rasterizer, StrokeReconstructor reconstructor,
        Func<int> currentGeneration, INumberAssembler? numbers = null)
    {
        _recognizer = recognizer;
        _rasterizer = rasterizer;
        _reconstructor = reconstructor;
        _currentGeneration = currentGeneration;
        _numbers = numbers;
    }

    public int StaleDropped { get; private set; }

    /// <summary>Recognizes on a worker thread. Returns null if the attempt became stale meanwhile.</summary>
    public async Task<RecognitionResult?> RecognizeAsync(AttemptSnapshot attempt, ScriptDefinition script, RecognitionProfile profile,
        IReadOnlyList<ScriptDefinition>? digitScripts = null, CancellationToken ct = default)
    {
        var result = await Task.Run(() => Recognize(attempt, script, profile, digitScripts), ct).ConfigureAwait(false);
        if (_currentGeneration() != attempt.Generation)
        {
            StaleDropped++;
            return null;
        }
        return result;
    }

    public RecognitionResult Recognize(AttemptSnapshot attempt, ScriptDefinition script, RecognitionProfile profile, IReadOnlyList<ScriptDefinition>? digitScripts = null)
    {
        var strokes = _reconstructor.Reconstruct(attempt.RawStrokes);
        if (attempt.Kind == AttemptKind.Number && _numbers is not null)
            return _numbers.Assemble(strokes, digitScripts ?? new[] { script }, profile, attempt.Generation);
        using var canvas = _rasterizer.Rasterize(strokes);
        return _recognizer.Recognize(new RecognitionInput(canvas, strokes, script, attempt.Generation), profile);
    }
}
