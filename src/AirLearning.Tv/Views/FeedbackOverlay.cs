using AirLearning.Education.Contracts;
using AirLearning.Tv.Animation;
using AirLearning.Tv.Ui;
using AirLearning.Writing.Model;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;

namespace AirLearning.Tv.Views;

/// <summary>
/// Feedback panel (T151). It shows the child's own writing next to the printed glyph
/// (<see cref="ComparisonView"/>), the animation stage, and the spoken words as captions, so learning
/// still works with the sound off. Up replays the feedback. Plans built from DRAFT content
/// (development preview) carry a visible "Draft content, not reviewed" badge.
/// </summary>
internal sealed class FeedbackOverlay : View
{
    private readonly ComparisonView _comparison = new() { Position = new Position(60, 40) };
    private readonly TextLabel _caption;
    private readonly TextLabel _badge;
    private readonly TextLabel _hint;

    public FeedbackOverlay(NuiSceneRenderer stage)
    {
        Size = new Size(1920, 760);
        Position = new Position(0, 200);
        BackgroundColor = new Color(0.07f, 0.09f, 0.13f, 0.92f);
        Add(_comparison);
        stage.Position = new Position(980, 40);
        Add(stage);
        _caption = Widgets.Label("", Theme.Heading);
        _caption.FontFamily = Theme.DevanagariFont;
        _caption.Position = new Position(60, 580);
        _caption.Size = new Size(1800, 80);
        Add(_caption);
        _hint = Widgets.Label("Up: hear it again  ·  write again any time", Theme.Small, Theme.Muted, wrap: false);
        _hint.Position = new Position(60, 680);
        Add(_hint);
        _badge = Widgets.Label("Draft content, not reviewed", Theme.Small, Theme.Warning, wrap: false);
        _badge.Position = new Position(1400, 680);
        Add(_badge);
        Hide();
    }

    public void Present(FeedbackPlan plan, IReadOnlyList<WritingStroke> strokes)
    {
        var glyph = plan.Steps.OfType<ShowGlyphStep>().FirstOrDefault();
        if (glyph is not null) { _comparison.Show(strokes, glyph.Unicode, glyph.Caption.Length > 0 ? glyph.Caption : "Printed"); _comparison.Show(); }
        else _comparison.Hide();
        _caption.Text = "";
        if (plan.IsDraftContent) _badge.Show(); else _badge.Hide();
        Show();
        RaiseToTop();
    }

    /// <summary>Shows the words being spoken (or that could not be spoken) as a caption.</summary>
    public void Caption(string text) => _caption.Text = text;
}
