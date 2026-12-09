using System.Buffers;
using System.Text.Json;
using Pxr.Codec;
using Pxr.Core;

namespace Pxr.Tests.Conformance;

/// <summary>Skips a test while the authoritative PXR vectors are absent (DEP-001).</summary>
public sealed class PxrVectorsFactAttribute : FactAttribute
{
    public PxrVectorsFactAttribute()
    {
        if (PxrVectors.Files().Count == 0) Skip = "DEP-001: PXR spec/vectors not supplied";
    }
}

internal static class PxrVectors
{
    public static string Directory
    {
        get
        {
            var dir = AppContext.BaseDirectory;
            while (dir is not null && !System.IO.Directory.Exists(Path.Combine(dir, "tests", "fixtures")))
                dir = Path.GetDirectoryName(dir);
            return dir is null ? "" : Path.Combine(dir, "tests", "fixtures", "pxr-vectors");
        }
    }

    public static IReadOnlyList<string> Files() =>
        System.IO.Directory.Exists(Directory) ? System.IO.Directory.GetFiles(Directory, "*.pxr") : Array.Empty<string>();
}

/// <summary>
/// T022 — Shared conformance suite every IPxrCodec implementation must pass
/// (round-trip pixel equality, deterministic encoding, decoding of every reference vector).
/// Concrete implementations subclass this and provide <see cref="CreateCodec"/>.
/// </summary>
public abstract class PxrCodecConformanceTests
{
    protected abstract IPxrCodec CreateCodec();

    [PxrVectorsFact]
    public void EveryReferenceVector_DecodesToTheExpectedPixels()
    {
        var codec = CreateCodec();
        foreach (var file in PxrVectors.Files())
        {
            var expected = JsonDocument.Parse(File.ReadAllText(Path.ChangeExtension(file, ".pixels.json"))).RootElement;
            using var m = codec.Decode(File.ReadAllBytes(file));
            Assert.Equal(expected.GetProperty("width").GetInt32(), m.Width);
            Assert.Equal(expected.GetProperty("height").GetInt32(), m.Height);
            var pixels = Convert.FromBase64String(expected.GetProperty("pixelsBase64").GetString()!);
            var rowBytes = m.Width * m.BytesPerPixel;
            for (var y = 0; y < m.Height; y++)
                Assert.True(m.GetRow(y).SequenceEqual(pixels.AsSpan(y * rowBytes, rowBytes)), $"{Path.GetFileName(file)} row {y}");
        }
    }

    [PxrVectorsFact]
    public void RoundTrip_IsPixelEqual_AndEncodingIsDeterministic()
    {
        var codec = CreateCodec();
        foreach (var format in new[] { PixelFormat.Rgb24, PixelFormat.Rgba32, PixelFormat.Gray8 })
        {
            using var source = PxrMatrix.Allocate(37, 23, format);
            var rng = new Random(1234);
            for (var y = 0; y < source.Height; y++) rng.NextBytes(source.GetWritableRow(y));
            source.Freeze();

            var first = new ArrayBufferWriter<byte>();
            var second = new ArrayBufferWriter<byte>();
            codec.Encode(source, first, new PxrEncodeOptions());
            codec.Encode(source, second, new PxrEncodeOptions());
            Assert.True(first.WrittenSpan.SequenceEqual(second.WrittenSpan), "Encoding must be deterministic.");

            using var decoded = codec.Decode(first.WrittenSpan);
            for (var y = 0; y < source.Height; y++)
                Assert.True(source.GetRow(y).SequenceEqual(decoded.GetRow(y)), $"{format} row {y}");
        }
    }
}

/// <summary>Fails if vectors are supplied but no codec implementation exists yet (keeps Gate B honest).</summary>
public class PxrCodecAvailabilityTests
{
    [PxrVectorsFact]
    public void ACodecImplementationExists_WhenVectorsAreSupplied()
    {
        var impls = typeof(IPxrCodec).Assembly.GetTypes()
            .Where(t => typeof(IPxrCodec).IsAssignableFrom(t) && t is { IsInterface: false, IsAbstract: false });
        Assert.NotEmpty(impls);
    }
}
