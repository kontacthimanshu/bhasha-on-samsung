namespace AirLearning.Writing.Rendering;

/// <summary>
/// Learns the colours of the scene and picks one fixed ink colour for the trail. The camera and the room do not
/// move, so the colours seen in the first frames (background plus the learner) stay the colours of the scene.
/// The ink is the vivid colour farthest from every colour that covers a noticeable part of the picture, and it is
/// then fixed for the rest of the session: the letter is drawn by replacing scene pixels with a colour the scene
/// never shows, so it stays readable everywhere on the video.
/// Only a coarse colour histogram is kept (no image, no position): nothing here can describe the learner.
/// Thread-safe: frames are observed on a decode or tracking thread, <see cref="Ink"/> is read on the UI thread.
/// </summary>
public sealed class BackgroundInkPicker
{
    /// <summary>Candidate inks, RGBA. Order breaks ties: the familiar red first.</summary>
    public static readonly uint[] Candidates =
    {
        0xFF3B30FF, // red
        0xFF00D4FF, // magenta
        0x00E5FFFF, // cyan
        0x39FF14FF, // lime
        0xFFEA00FF, // yellow
        0x2962FFFF, // blue
        0xFF8C00FF, // orange
        0xAA00FFFF, // purple
    };

    private const int Bits = 3;                 // 8 levels per channel, 512 bins
    private const int Levels = 1 << Bits;
    private readonly long[] _bins = new long[Levels * Levels * Levels];
    private readonly object _gate = new();
    private long _samples;
    private int _frames;
    private uint? _ink;

    public BackgroundInkPicker(int framesToLearn = 15, int sampleStep = 8, double significantShare = 0.004)
    {
        FramesToLearn = Math.Max(1, framesToLearn);
        SampleStep = Math.Max(1, sampleStep);
        SignificantShare = significantShare;
    }

    public int FramesToLearn { get; }
    public int SampleStep { get; }
    /// <summary>A colour bin counts as "in the scene" from this share of the sampled pixels.</summary>
    public double SignificantShare { get; }

    /// <summary>The chosen ink (RGBA), or null while the scene is still being learned.</summary>
    public uint? Ink { get { lock (_gate) return _ink; } }

    public bool IsLearning { get { lock (_gate) return _ink is null; } }

    /// <summary>Observes one frame of tightly or loosely packed pixels (RGB or RGBA, R first).</summary>
    public void ObserveFrame(ReadOnlySpan<byte> pixels, int width, int height, int bytesPerPixel, int stride = 0)
    {
        if (!IsLearning || width <= 0 || height <= 0 || bytesPerPixel < 3) return;
        if (stride <= 0) stride = width * bytesPerPixel;
        if (pixels.Length < (height - 1) * stride + width * bytesPerPixel) return;
        for (var y = 0; y < height; y += SampleStep)
            ObserveRow(pixels.Slice(y * stride, width * bytesPerPixel), width, bytesPerPixel);
        EndFrame();
    }

    /// <summary>Adds one row of pixels; call <see cref="EndFrame"/> after the frame's rows.</summary>
    public void ObserveRow(ReadOnlySpan<byte> row, int width, int bytesPerPixel)
    {
        lock (_gate)
        {
            if (_ink is not null) return;
            for (var x = 0; x < width; x += SampleStep)
            {
                var i = x * bytesPerPixel;
                if (i + 2 >= row.Length) break;
                _bins[Bin(row[i], row[i + 1], row[i + 2])]++;
                _samples++;
            }
        }
    }

    public void EndFrame()
    {
        lock (_gate)
        {
            if (_ink is not null) return;
            if (++_frames >= FramesToLearn && _samples > 0) _ink = Choose();
        }
    }

    /// <summary>Forgets the scene (for example after the camera was moved) and learns it again.</summary>
    public void Relearn()
    {
        lock (_gate)
        {
            Array.Clear(_bins, 0, _bins.Length);
            _samples = 0;
            _frames = 0;
            _ink = null;
        }
    }

    private static int Bin(byte r, byte g, byte b) => ((r >> (8 - Bits)) * Levels + (g >> (8 - Bits))) * Levels + (b >> (8 - Bits));

    private static (double R, double G, double B) BinColor(int bin)
    {
        var b = bin % Levels; bin /= Levels;
        var g = bin % Levels; bin /= Levels;
        var r = bin;
        const double w = 256.0 / Levels;
        return ((r + 0.5) * w, (g + 0.5) * w, (b + 0.5) * w);
    }

    // Weighted RGB distance ("redmean"), close enough to perceived difference for choosing among vivid inks.
    private static double ColorDistance((double R, double G, double B) a, (double R, double G, double B) b)
    {
        var rm = (a.R + b.R) / 2;
        var dr = a.R - b.R; var dg = a.G - b.G; var db = a.B - b.B;
        return Math.Sqrt((2 + rm / 256) * dr * dr + 4 * dg * dg + (2 + (255 - rm) / 256) * db * db);
    }

    private uint Choose()
    {
        var threshold = Math.Max(1, (long)(_samples * SignificantShare));
        var scene = new List<((double, double, double) Color, double Share)>();
        for (var i = 0; i < _bins.Length; i++)
            if (_bins[i] >= threshold) scene.Add((BinColor(i), _bins[i] / (double)_samples));
        if (scene.Count == 0) return Candidates[0];

        uint best = Candidates[0];
        var bestScore = double.NegativeInfinity;
        foreach (var c in Candidates)
        {
            var ink = ((double)((c >> 24) & 0xFF), (double)((c >> 16) & 0xFF), (double)((c >> 8) & 0xFF));
            // The nearest scene colour decides (the ink must stand out everywhere); a small share-weighted term
            // breaks near-ties in favour of the ink that also differs from the colours covering most of the picture.
            var nearest = double.PositiveInfinity;
            var weighted = 0.0;
            foreach (var (color, share) in scene)
            {
                var d = ColorDistance(ink, color);
                if (d < nearest) nearest = d;
                weighted += share * d;
            }
            var score = nearest + 0.1 * weighted;
            if (score > bestScore + 1e-9) { bestScore = score; best = c; }
        }
        return best;
    }
}
