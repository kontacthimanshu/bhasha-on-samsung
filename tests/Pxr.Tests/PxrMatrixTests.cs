using System.Buffers;
using Pxr.Core;

namespace Pxr.Tests;

/// <summary>T014 — PxrMatrix construction, immutability, provenance, pooling and bounds.</summary>
public class PxrMatrixTests
{
    [Theory]
    [InlineData(0, 10)]
    [InlineData(10, 0)]
    [InlineData(-1, 10)]
    public void Allocate_RejectsNonPositiveDimensions(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PxrMatrix.Allocate(width, height, PixelFormat.Rgb24));
    }

    [Fact]
    public void Allocate_RejectsStrideSmallerThanRow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PxrMatrix.Allocate(10, 4, PixelFormat.Rgb24, stride: 29));
    }

    [Fact]
    public void Allocate_UsesWidthTimesBppAsDefaultStride()
    {
        using var m = PxrMatrix.Allocate(10, 4, PixelFormat.Rgba32);
        Assert.Equal(40, m.Stride);
        Assert.Equal(PixelOrder.RowMajorTopLeft, m.Order);
        Assert.Equal(4, m.BytesPerPixel);
    }

    [Fact]
    public void RowAccess_IsBoundsChecked()
    {
        using var m = PxrMatrix.Allocate(3, 2, PixelFormat.Gray8);
        Assert.Equal(3, m.GetRow(1).Length);
        Assert.Throws<ArgumentOutOfRangeException>(() => m.GetRow(2).Length);
        Assert.Throws<ArgumentOutOfRangeException>(() => m.GetRow(-1).Length);
    }

    [Fact]
    public void FrozenSource_CannotBeWritten()
    {
        using var m = PxrMatrix.Allocate(2, 2, PixelFormat.Gray8);
        m.GetWritableRow(0)[0] = 7;
        m.Freeze();
        Assert.True(m.IsReadOnly);
        Assert.Throws<InvalidOperationException>(() => m.GetWritableRow(0).Length);
        Assert.Equal(7, m.GetRow(0)[0]);
    }

    [Fact]
    public void Derive_CarriesProvenance_AndNeverAliasesSource()
    {
        using var src = PxrMatrix.Allocate(4, 4, PixelFormat.Rgb24);
        src.GetWritableRow(0)[0] = 42;
        src.Freeze();

        using var derived = src.Derive(new TransformDescriptor("grayscale", "bt601"), 4, 4, PixelFormat.Gray8);
        Assert.NotNull(derived.Provenance);
        Assert.Equal(src.Id, derived.Provenance!.SourceId);
        Assert.Equal("grayscale", derived.Provenance.Transform.Kind);
        Assert.NotEqual(src.Id, derived.Id);

        derived.GetWritableRow(0)[0] = 99;
        Assert.Equal(42, src.GetRow(0)[0]);
        Assert.False(derived.IsReadOnly);
    }

    [Fact]
    public void Dispose_ReturnsPooledBuffer_AndBlocksFurtherAccess()
    {
        var pool = new CountingPool();
        var m = PxrMatrix.Allocate(8, 8, PixelFormat.Rgb24, pool: pool);
        Assert.Equal(1, pool.Rented);
        m.Dispose();
        Assert.Equal(1, pool.Returned);
        Assert.Throws<ObjectDisposedException>(() => m.GetRow(0).Length);
        m.Dispose(); // idempotent
        Assert.Equal(1, pool.Returned);
    }

    [Fact]
    public void CopyFrom_PreservesExactPixelValues()
    {
        var pixels = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 };
        using var m = PxrMatrix.CopyFrom(pixels, 2, 2, PixelFormat.Rgb24, sourceStride: 6);
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6 }, m.GetRow(0).ToArray());
        Assert.Equal(new byte[] { 7, 8, 9, 10, 11, 12 }, m.GetRow(1).ToArray());
        Assert.True(m.IsReadOnly);
    }

    private sealed class CountingPool : ArrayPool<byte>
    {
        public int Rented;
        public int Returned;
        public override byte[] Rent(int minimumLength) { Rented++; return new byte[minimumLength]; }
        public override void Return(byte[] array, bool clearArray = false) => Returned++;
    }
}
