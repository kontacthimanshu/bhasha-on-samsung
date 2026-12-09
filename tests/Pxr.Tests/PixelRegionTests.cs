using Pxr.Core;

namespace Pxr.Tests;

/// <summary>T015 — PixelRegion views.</summary>
public class PixelRegionTests
{
    private static PxrMatrix Gradient(int w, int h)
    {
        var m = PxrMatrix.Allocate(w, h, PixelFormat.Gray8);
        for (var y = 0; y < h; y++)
        {
            var row = m.GetWritableRow(y);
            for (var x = 0; x < w; x++) row[x] = (byte)(y * w + x);
        }
        m.Freeze();
        return m;
    }

    [Fact]
    public void Bounds_MustLieInsideParent()
    {
        using var m = Gradient(4, 4);
        Assert.Throws<ArgumentOutOfRangeException>(() => new PixelRegion(m, new PixelRect(3, 0, 2, 2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PixelRegion(m, new PixelRect(0, -1, 2, 2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PixelRegion(m, new PixelRect(0, 0, 0, 2)));
    }

    [Fact]
    public void Region_IsAViewWithoutCopy()
    {
        using var m = Gradient(4, 4);
        var region = new PixelRegion(m, new PixelRect(1, 2, 2, 2));
        var row = region.GetRow(0);
        Assert.Equal(new byte[] { 9, 10 }, row.ToArray());
        // Same memory as the parent row.
        Assert.True(System.Runtime.CompilerServices.Unsafe.AreSame(
            ref System.Runtime.InteropServices.MemoryMarshal.GetReference(row),
            ref System.Runtime.InteropServices.MemoryMarshal.GetReference(m.GetRow(2).Slice(1))));
    }

    [Fact]
    public void Mask_MustBeBinaryAndMatchBounds()
    {
        using var m = Gradient(4, 4);
        using var wrongSize = PxrMatrix.Allocate(3, 2, PixelFormat.Binary1);
        using var wrongFormat = PxrMatrix.Allocate(2, 2, PixelFormat.Gray8);
        using var ok = PxrMatrix.Allocate(2, 2, PixelFormat.Binary1);
        Assert.Throws<ArgumentException>(() => new PixelRegion(m, new PixelRect(0, 0, 2, 2), wrongSize));
        Assert.Throws<ArgumentException>(() => new PixelRegion(m, new PixelRect(0, 0, 2, 2), wrongFormat));
        var region = new PixelRegion(m, new PixelRect(0, 0, 2, 2), ok);
        Assert.Same(ok, region.Mask);
    }

    [Fact]
    public void Materialize_CreatesDerivedCopyWithProvenance()
    {
        using var m = Gradient(4, 4);
        var region = new PixelRegion(m, new PixelRect(1, 1, 2, 2));
        using var copy = region.Materialize();
        Assert.Equal(2, copy.Width);
        Assert.Equal(new byte[] { 5, 6 }, copy.GetRow(0).ToArray());
        Assert.Equal(new byte[] { 9, 10 }, copy.GetRow(1).ToArray());
        Assert.Equal(m.Id, copy.Provenance!.SourceId);
        Assert.Equal("region", copy.Provenance.Transform.Kind);
    }
}
