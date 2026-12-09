using AirLearning.Education.Contracts;

namespace AirLearning.Education.Feedback;

/// <summary>How a value is shown as objects: groups of <see cref="GroupSize"/>, then tens and ones (FR-062/063).</summary>
public sealed record CountingPlan(int Value, int GroupSize, IReadOnlyList<int> Groups, int Tens, int Ones)
{
    public bool IsZero => Value == 0;
    public int ObjectCount => Groups.Sum();
}

/// <summary>Plans counting and place value (T147). Never clamps: the plan is for exactly the value given.</summary>
public static class CountingPlanner
{
    public static CountingPlan Plan(int value, int groupSize = 10)
    {
        if (value < 0) throw new ArgumentOutOfRangeException(nameof(value), "Counting is for whole numbers ≥ 0.");
        if (groupSize <= 0) throw new ArgumentOutOfRangeException(nameof(groupSize));
        var groups = new List<int>();
        for (var left = value; left > 0; left -= groupSize) groups.Add(Math.Min(groupSize, left));
        return new CountingPlan(value, groupSize, groups, value / 10, value % 10);
    }
}

/// <summary>One object to draw, in a 0..1 scene, belonging to a group.</summary>
public sealed record ScenePlacement(double X, double Y, double Size, int Group);

/// <summary>A platform-free description of what an animation shows. The renderer draws exactly <see cref="Objects"/>.</summary>
public sealed record Scene(AnimationDefinition Animation, AnimationParameters Parameters, IReadOnlyList<ScenePlacement> Objects, string? Label, bool IsDemonstration);

/// <summary>Draws a scene on a platform (NUI on the TV; a recorder in tests) and returns how many objects it actually rendered.</summary>
public interface ISceneRenderer
{
    Task<int> RenderAsync(Scene scene, CancellationToken ct);
}

/// <summary>Lays counting objects out in rows of their groups (T147). Up to 100 objects stay legible.</summary>
public static class CountingSceneBuilder
{
    public static IReadOnlyList<ScenePlacement> Layout(CountingPlan plan)
    {
        var result = new List<ScenePlacement>(plan.ObjectCount);
        if (plan.IsZero) return result;
        // Groups are laid out as blocks in a grid: up to 5 blocks per row, each block 2 rows × 5 columns.
        var blocksPerRow = Math.Min(5, plan.Groups.Count);
        var blockRows = (int)Math.Ceiling(plan.Groups.Count / (double)blocksPerRow);
        var cols = Math.Min(5, plan.GroupSize);
        var rows = (int)Math.Ceiling(plan.GroupSize / (double)cols);
        var blockW = 1.0 / blocksPerRow;
        var blockH = 1.0 / blockRows;
        var size = Math.Min(blockW / (cols + 1), blockH / (rows + 1));
        for (var g = 0; g < plan.Groups.Count; g++)
        {
            var bx = g % blocksPerRow * blockW;
            var by = g / blocksPerRow * blockH;
            for (var i = 0; i < plan.Groups[g]; i++)
                result.Add(new ScenePlacement(bx + (i % cols + 0.5) * blockW / cols, by + (i / cols + 0.5) * blockH / Math.Max(rows, 1) * 0.9, size, g));
        }
        return result;
    }
}

/// <summary>
/// The platform-free animation director (T147). It turns an animation request into a <see cref="Scene"/>
/// and renders it through an <see cref="ISceneRenderer"/>. Counting scenes have exactly Count objects.
/// It returns the renderer's own count, so a rendering bug cannot report the planned count instead (FR-063).
/// </summary>
public sealed class SceneAnimationDirector : IAnimationDirector
{
    private readonly ISceneRenderer _renderer;
    public SceneAnimationDirector(ISceneRenderer renderer) => _renderer = renderer;

    public Scene BuildScene(AnimationDefinition animation, AnimationParameters p)
    {
        IReadOnlyList<ScenePlacement> objects = animation.Kind switch
        {
            AnimationKind.Counting or AnimationKind.PlaceValue => CountingSceneBuilder.Layout(CountingPlanner.Plan(p.Count, p.GroupSize)),
            AnimationKind.ObjectEntrance => new[] { new ScenePlacement(0.5, 0.5, 0.5, 0) },
            _ => Array.Empty<ScenePlacement>(),
        };
        return new Scene(animation, p, objects, p.Label, animation.Kind == AnimationKind.StrokeDemo);
    }

    public Task<int> PlayAsync(AnimationDefinition animation, AnimationParameters parameters, CancellationToken ct) =>
        _renderer.RenderAsync(BuildScene(animation, parameters), ct);
}
