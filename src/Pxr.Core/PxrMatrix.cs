using System.Buffers;

namespace Pxr.Core;

/// <summary>Describes how a derived matrix was produced from its source (Principle I).</summary>
public sealed record TransformDescriptor(string Kind, string Parameters = "");

/// <summary>Links a derived matrix to the matrix it was computed from.</summary>
public sealed record Provenance(Guid SourceId, TransformDescriptor Transform, Provenance? Parent = null);

/// <summary>
/// Runtime PXR pixel matrix (T019): an explicit width, height, format, ordering and stride over a
/// pooled binary buffer. Source matrices are frozen (read-only); every transformation produces a
/// new derived matrix that records its provenance and never aliases the source buffer.
/// </summary>
public sealed class PxrMatrix : IDisposable
{
    private readonly ArrayPool<byte> _pool;
    private byte[]? _buffer;

    private PxrMatrix(int width, int height, PixelFormat format, int stride, ArrayPool<byte> pool, Provenance? provenance)
    {
        Width = width;
        Height = height;
        Format = format;
        Stride = stride;
        _pool = pool;
        Provenance = provenance;
        _buffer = pool.Rent(checked(stride * height));
        Array.Clear(_buffer, 0, stride * height);
    }

    public Guid Id { get; } = Guid.NewGuid();
    public int Width { get; }
    public int Height { get; }
    public PixelFormat Format { get; }
    public PixelOrder Order => PixelOrder.RowMajorTopLeft;
    public int Stride { get; }
    public int BytesPerPixel => Format.BytesPerPixel();
    public bool IsReadOnly { get; private set; }

    /// <summary>The PXR specification version this matrix was encoded/decoded with, if any (set by Pxr.Codec).</summary>
    public string? PxrSpecVersion { get; set; }

    /// <summary>Null for source matrices; set for every derived matrix.</summary>
    public Provenance? Provenance { get; }

    public bool IsDisposed => _buffer is null;

    public static PxrMatrix Allocate(int width, int height, PixelFormat format, int? stride = null,
        ArrayPool<byte>? pool = null, Provenance? provenance = null)
    {
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width), width, "Width must be positive.");
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height), height, "Height must be positive.");
        var rowBytes = checked(width * format.BytesPerPixel());
        var s = stride ?? rowBytes;
        if (s < rowBytes) throw new ArgumentOutOfRangeException(nameof(stride), s, $"Stride must be at least width × bpp ({rowBytes}).");
        return new PxrMatrix(width, height, format, s, pool ?? ArrayPool<byte>.Shared, provenance);
    }

    /// <summary>
    /// Copies decoded pixels exactly (no conversion) into a new frozen source matrix.
    /// <paramref name="sourceStride"/> is the stride of <paramref name="pixels"/>.
    /// </summary>
    public static PxrMatrix CopyFrom(ReadOnlySpan<byte> pixels, int width, int height, PixelFormat format,
        int? sourceStride = null, ArrayPool<byte>? pool = null)
    {
        var m = Allocate(width, height, format, pool: pool);
        var rowBytes = width * format.BytesPerPixel();
        var srcStride = sourceStride ?? rowBytes;
        if (srcStride < rowBytes) throw new ArgumentOutOfRangeException(nameof(sourceStride));
        if (pixels.Length < (long)srcStride * (height - 1) + rowBytes)
            throw new ArgumentException("Pixel buffer is smaller than width × height.", nameof(pixels));
        for (var y = 0; y < height; y++)
            pixels.Slice(y * srcStride, rowBytes).CopyTo(m.GetWritableRow(y));
        m.Freeze();
        return m;
    }

    /// <summary>Makes the matrix read-only. Source matrices are frozen once filled.</summary>
    public void Freeze()
    {
        ThrowIfDisposed();
        IsReadOnly = true;
    }

    public ReadOnlySpan<byte> GetRow(int y)
    {
        var buffer = ThrowIfDisposed();
        if ((uint)y >= (uint)Height) throw new ArgumentOutOfRangeException(nameof(y), y, "Row out of range.");
        return new ReadOnlySpan<byte>(buffer, y * Stride, Width * BytesPerPixel);
    }

    public Span<byte> GetWritableRow(int y)
    {
        var buffer = ThrowIfDisposed();
        if (IsReadOnly) throw new InvalidOperationException("This PXR matrix is read-only (source matrices are immutable).");
        if ((uint)y >= (uint)Height) throw new ArgumentOutOfRangeException(nameof(y), y, "Row out of range.");
        return new Span<byte>(buffer, y * Stride, Width * BytesPerPixel);
    }

    /// <summary>Reads one channel value of one pixel.</summary>
    public byte GetValue(int x, int y, int channel = 0)
    {
        if ((uint)x >= (uint)Width) throw new ArgumentOutOfRangeException(nameof(x));
        if ((uint)channel >= (uint)BytesPerPixel) throw new ArgumentOutOfRangeException(nameof(channel));
        return GetRow(y)[x * BytesPerPixel + channel];
    }

    /// <summary>Creates a new, writable matrix derived from this one (new buffer, provenance recorded).</summary>
    public PxrMatrix Derive(TransformDescriptor transform, int width, int height, PixelFormat format)
    {
        ThrowIfDisposed();
        return Allocate(width, height, format, pool: _pool, provenance: new Provenance(Id, transform, Provenance));
    }

    public void Dispose()
    {
        var buffer = _buffer;
        if (buffer is null) return;
        _buffer = null;
        _pool.Return(buffer);
    }

    private byte[] ThrowIfDisposed() => _buffer ?? throw new ObjectDisposedException(nameof(PxrMatrix));
}
