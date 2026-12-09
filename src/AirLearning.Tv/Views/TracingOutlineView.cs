using AirLearning.Tv.Ui;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;

namespace AirLearning.Tv.Views;

/// <summary>
/// The tracing outline (T187): the canonical glyph drawn hollow, in a dotted-grey style, BENEATH the
/// child's trail and labelled "Trace". It is display-only: nothing here is ever fed to the writing
/// state machine or recognition (FR-081, Principle V).
/// </summary>
internal sealed class TracingOutlineView : View
{
    private readonly TextLabel _glyph;
    private readonly TextLabel _caption;

    public TracingOutlineView()
    {
        _glyph = new TextLabel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextColor = new Color(1, 1, 1, 0.06f), // nearly hollow fill
            FontFamily = Theme.DevanagariFont,
            EnableMarkup = false,
        };
        var outline = new PropertyMap();
        outline.Add("color", new PropertyValue(new Color(0.55f, 0.6f, 0.68f, 0.9f)));
        outline.Add("width", new PropertyValue(6));
        _glyph.Outline = outline;
        Add(_glyph);
        _caption = Widgets.Label("Trace", Theme.Small, Theme.Muted, wrap: false);
        Add(_caption);
        Hide();
    }

    /// <summary>Shows <paramref name="text"/> filling <paramref name="area"/> (display pixels).</summary>
    public void ShowOutline(string text, Core.Primitives.RectF area)
    {
        Position = new Position((float)area.X, (float)area.Y);
        Size = new Size((float)area.Width, (float)area.Height);
        _glyph.Size = new Size((float)area.Width, (float)area.Height);
        _glyph.PixelSize = (float)Math.Min(area.Width, area.Height) * 0.8f;
        _glyph.Text = text;
        _caption.Position = new Position(16, 8);
        Show();
    }
}
