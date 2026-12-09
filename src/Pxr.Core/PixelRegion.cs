namespace Pxr.Core;

/// <summary>Integer pixel rectangle inside a matrix (top-left origin).</summary>
public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
}

/// <summary>
/// Non-copying view of a rectangle of a PXR matrix (T020): a hand region, stroke mask or
/// character canvas region (Principle I). An optional Binary1 mask of the same size selects pixels.
/// </summary>
public sealed class PixelRegion
{
    public PixelRegion(PxrMatrix parent, PixelRect bounds, PxrMatrix? mask = null)
    {
        Parent = parent ?? throw new ArgumentNullException(nameof(parent));
        if (bounds.Width <= 0 || bounds.Height <= 0 || bounds.X < 0 || bounds.Y < 0
            || bounds.Right > parent.Width || bounds.Bottom > parent.Height)
            throw new ArgumentOutOfRangeException(nameof(bounds), bounds, "Region must lie inside the parent matrix.");
        if (mask is not null)
        {
            if (mask.Format != PixelFormat.Binary1) throw new ArgumentException("Region mask must be Binary1.", nameof(mask));
            if (mask.Width != bounds.Width || mask.Height != bounds.Height)
                throw new ArgumentException("Region mask size must equal the region bounds.", nameof(mask));
        }
        Bounds = bounds;
        Mask = mask;
    }

    public PxrMatrix Parent { get; }
    public PixelRect Bounds { get; }
    public PxrMatrix? Mask { get; }
    public int Width => Bounds.Width;
    public int Height => Bounds.Height;

    /// <summary>Row <paramref name="y"/> of the region, sliced from the parent without copying.</summary>
    public ReadOnlySpan<byte> GetRow(int y)
    {
        if ((uint)y >= (uint)Bounds.Height) throw new ArgumentOutOfRangeException(nameof(y));
        var bpp = Parent.BytesPerPixel;
        return Parent.GetRow(Bounds.Y + y).Slice(Bounds.X * bpp, Bounds.Width * bpp);
    }

    /// <summary>Copies the region into a new derived matrix. Masked-out pixels become 0.</summary>
    public PxrMatrix Materialize()
    {
        var b = Bounds;
        var result = Parent.Derive(new TransformDescriptor("region", $"{b.X},{b.Y},{b.Width},{b.Height}"),
            b.Width, b.Height, Parent.Format);
        var bpp = Parent.BytesPerPixel;
        for (var y = 0; y < b.Height; y++)
        {
            var dst = result.GetWritableRow(y);
            GetRow(y).CopyTo(dst);
            if (Mask is null) continue;
            var m = Mask.GetRow(y);
            for (var x = 0; x < b.Width; x++)
                if (m[x] == 0) dst.Slice(x * bpp, bpp).Clear();
        }
        return result;
    }
}
