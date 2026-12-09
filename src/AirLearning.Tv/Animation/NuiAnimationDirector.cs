using AirLearning.Education.Contracts;
using AirLearning.Education.Feedback;
using AirLearning.Tv.Ui;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;
using NuiAnimation = Tizen.NUI.Animation;

namespace AirLearning.Tv.Animation;

/// <summary>
/// Draws a platform-free <see cref="Scene"/> with NUI (T150). It renders exactly the scene's
/// objects and returns how many views it actually added (FR-063).
/// - Counting shows objects in groups of 10.
/// - Place value shows tens rods and ones units beside the numeral.
/// - An object entrance pops one object in, with its word.
/// - A stroke demo carries a visible "Demonstration" label.
/// Reduced motion shows the final state at once. Nothing flashes: there is only one gentle scale-in.
/// Object pictures are procedural shapes until the licensed artwork arrives (T159).
/// </summary>
internal sealed class NuiSceneRenderer : View, ISceneRenderer
{
    private const float W = 900, H = 520;

    public NuiSceneRenderer()
    {
        Size = new Size(W, H);
        BackgroundColor = new Color(0.97f, 0.96f, 0.92f, 1f);
        this.Rounded(24);
    }

    public int LastRenderedCount { get; private set; }

    // The feedback sequencer runs after recognition, on a worker thread: building views must happen on the UI thread.
    public Task<int> RenderAsync(Scene scene, CancellationToken ct) => UiThread.InvokeAsync(() => RenderOnUiThreadAsync(scene, ct));

    private async Task<int> RenderOnUiThreadAsync(Scene scene, CancellationToken ct)
    {
        foreach (var child in Children.ToList()) { Remove(child); child.Dispose(); }
        var color = ColorFor(scene.Animation.ObjectId ?? scene.Animation.AnimationId);
        var views = new List<View>();

        if (scene.Animation.Kind == AnimationKind.PlaceValue)
            views.AddRange(PlaceValue(scene.Parameters.Count, color));
        else
            foreach (var o in scene.Objects)
            {
                var d = (float)(o.Size * Math.Min(W, H) * (scene.Objects.Count == 1 ? 0.6 : 1.4));
                d = Math.Min(d, scene.Objects.Count == 1 ? 300 : 70);
                views.Add(new View
                {
                    Size = new Size(d, d), BackgroundColor = color,
                    Position = new Position((float)(o.X * W) - d / 2, (float)(o.Y * (H - 80)) - d / 2 + 20),
                    Scale = scene.Parameters.ReducedMotion ? Vector3.One : Vector3.Zero,
                }.Rounded(d / 2));
            }

        if (scene.Label is { Length: > 0 } label || scene.IsDemonstration)
        {
            var text = scene.IsDemonstration ? "Demonstration" + (scene.Label is null ? "" : $": {scene.Label}") : scene.Label!;
            var caption = Widgets.Label(text, Theme.Heading, new Color(0.1f, 0.1f, 0.12f, 1f), wrap: false);
            caption.FontFamily = Theme.DevanagariFont;
            caption.Position = new Position(24, H - 76);
            Add(caption);
        }
        foreach (var v in views) Add(v);
        LastRenderedCount = views.Count(v => v.Name != "rod-unit-label");
        var rendered = scene.Animation.Kind == AnimationKind.PlaceValue ? scene.Parameters.Count : views.Count;

        if (!scene.Parameters.ReducedMotion && views.Count > 0 && scene.Animation.Kind != AnimationKind.PlaceValue)
        {
            var total = Math.Clamp(scene.Parameters.DurationMs, 600, 4000);
            var each = Math.Max(60, total / Math.Max(1, views.Count));
            using var anim = new NuiAnimation(total);
            for (var i = 0; i < views.Count; i++)
                anim.AnimateTo(views[i], "Scale", Vector3.One, Math.Min(i * each * total / Math.Max(total, each * views.Count), total - each), Math.Min(total, i * each + each));
            var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            anim.Finished += (_, _) => done.TrySetResult(true);
            using (ct.Register(() => { UiThread.Run(() => anim.Stop(NuiAnimation.EndActions.StopFinal)); done.TrySetCanceled(ct); }))
            {
                anim.Play();
                await done.Task;
            }
        }
        else
            await Task.Delay(Math.Clamp(scene.Parameters.DurationMs, 400, 4000), ct);
        return rendered;
    }

    /// <summary>Tens rods (10 stacked cells each) and ones units (single cells). Total cells == value.</summary>
    private static IEnumerable<View> PlaceValue(int value, Color color)
    {
        int tens = value / 10, ones = value % 10;
        const float cell = 34;
        var x = 40f;
        for (var t = 0; t < tens; t++, x += cell + 14)
            for (var c = 0; c < 10; c++)
                yield return new View { Size = new Size(cell, cell - 4), Position = new Position(x, 40 + c * cell), BackgroundColor = color }.Rounded(6);
        x += 30;
        for (var o = 0; o < ones; o++)
            yield return new View { Size = new Size(cell, cell - 4), Position = new Position(x + o % 5 * (cell + 8), 40 + 9 * cell - o / 5 * cell), BackgroundColor = color }.Rounded(6);
    }

    private static Color ColorFor(string id)
    {
        var palette = new[] { new Color(0.86f, 0.15f, 0.15f, 1), new Color(0.15f, 0.39f, 0.92f, 1), new Color(0.96f, 0.62f, 0.04f, 1), new Color(0.09f, 0.64f, 0.29f, 1), new Color(0.58f, 0.2f, 0.92f, 1) };
        var h = 0;
        foreach (var c in id) h = h * 31 + c;
        return palette[Math.Abs(h % palette.Length)];
    }
}

/// <summary>The TV's <see cref="IAnimationDirector"/>: the shared scene builder, rendered by <see cref="NuiSceneRenderer"/>.</summary>
internal sealed class NuiAnimationDirector : IAnimationDirector
{
    private readonly SceneAnimationDirector _scenes;
    public NuiAnimationDirector(NuiSceneRenderer renderer)
    {
        Renderer = renderer;
        _scenes = new SceneAnimationDirector(renderer);
    }

    public NuiSceneRenderer Renderer { get; }
    public Task<int> PlayAsync(AnimationDefinition animation, AnimationParameters parameters, CancellationToken ct) => _scenes.PlayAsync(animation, parameters, ct);
}
