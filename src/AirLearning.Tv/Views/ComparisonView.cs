using AirLearning.Core.Primitives;
using AirLearning.Tv.Ui;
using AirLearning.Writing.Model;
using AirLearning.Writing.Rendering;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;

namespace AirLearning.Tv.Views;

/// <summary>
/// The child's own drawing next to the canonical glyph (T102, Principle V). The drawing is rendered
/// from the child's filtered strokes in crayon blue on a paper card labelled "Your writing". The
/// glyph comes from the font, in dark ink on a separate card labelled "Printed". The two are never
/// merged and never swapped.
/// </summary>
internal sealed class ComparisonView : View
{
    private const int Card = 420;
    private readonly RgbaSurfaceView _drawing = new(blend: true);
    private readonly TextLabel _glyph;
    private readonly TextLabel _glyphCaption;

    public ComparisonView()
    {
        Size = new Size(2 * Card + 80, Card + 90);
        var left = CardView(0, "Your writing");
        _drawing.Size = new Size(Card, Card);
        left.Add(_drawing);
        Add(left);

        var right = CardView(Card + 80, "Printed");
        _glyph = new TextLabel
        {
            Size = new Size(Card, Card),
            PixelSize = 300,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextColor = new Color(0.10f, 0.10f, 0.12f, 1f),
            EnableMarkup = false,
            FontFamily = Theme.DevanagariFont, // has Latin too; the platform falls back per character
        };
        right.Add(_glyph);
        Add(right);
        _glyphCaption = (TextLabel)right.GetChildAt(0);
    }

    private static View CardView(float x, string caption)
    {
        var v = new View { Position = new Position(x, 0), Size = new Size(Card, Card + 90), BackgroundColor = new Color(0.97f, 0.96f, 0.92f, 1f) }.Rounded(24);
        var label = Widgets.Label(caption, Theme.Small, new Color(0.25f, 0.25f, 0.3f, 1f), wrap: false);
        label.Position = new Position(24, Card + 20);
        v.Add(label);
        return v;
    }

    /// <summary>Shows the child's strokes (canvas space 0..1) and the recognized glyph text (any number of code points).</summary>
    public void Show(IReadOnlyList<WritingStroke> strokes, string glyphText, string glyphCaption = "Printed")
    {
        var r = new TrailRasterizer(Card, Card, 1.0, thickness: 14f, rgba: 0x1D4ED8FF);
        var all = strokes.SelectMany(s => s.FilteredPoints).Select(p => p.Position).ToList();
        if (all.Count > 0)
        {
            double minX = all.Min(p => p.X), maxX = all.Max(p => p.X), minY = all.Min(p => p.Y), maxY = all.Max(p => p.Y);
            var extent = Math.Max(Math.Max(maxX - minX, maxY - minY), 1e-6);
            var scale = (Card - 80) / extent;
            var ox = (Card - (maxX - minX) * scale) / 2 - minX * scale;
            var oy = (Card - (maxY - minY) * scale) / 2 - minY * scale;
            var i = 0;
            foreach (var s in strokes)
            {
                r.BeginStroke(i);
                var first = true;
                foreach (var seg in s.Segments())
                {
                    if (!first) r.BreakSegment(i);
                    first = false;
                    foreach (var p in seg) r.AddPoint(i, new Point2(p.X * scale + ox, p.Y * scale + oy));
                }
                i++;
            }
        }
        _drawing.Update(r.Pixels, r.Width, r.Height);
        _glyph.Text = glyphText;
        _glyphCaption.Text = glyphCaption;
    }
}
