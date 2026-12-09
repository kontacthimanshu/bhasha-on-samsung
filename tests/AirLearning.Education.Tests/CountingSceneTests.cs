using AirLearning.Education.Contracts;
using AirLearning.Education.Feedback;
using AirLearning.Education.Tests.Fakes;

namespace AirLearning.Education.Tests;

public class CountingSceneTests
{
    [Fact]
    public async Task EveryValue_RendersExactlyThatManyObjects_GroupedAsPlanned()
    {
        var renderer = new RecordingSceneRenderer();
        var director = new SceneAnimationDirector(renderer);
        for (var v = 0; v <= 100; v++)
        {
            var layout = CountingSceneBuilder.Layout(CountingPlanner.Plan(v));
            Assert.Equal(v, layout.Count);
            Assert.Equal(CountingPlanner.Plan(v).Groups, layout.GroupBy(o => o.Group).OrderBy(g => g.Key).Select(g => g.Count()));
            Assert.All(layout, o => { Assert.InRange(o.X, 0, 1); Assert.InRange(o.Y, 0, 1); });
            var rendered = await director.PlayAsync(new AnimationDefinition("anim.count.apple", AnimationKind.Counting, ObjectId: "obj.apple"), new AnimationParameters(Count: v), CancellationToken.None);
            Assert.Equal(v, rendered);
            Assert.Equal(v, renderer.Scenes[^1].Objects.Count);
        }
    }

    [Fact]
    public void StrokeDemo_IsLabelledAsADemonstration()
    {
        var scene = new SceneAnimationDirector(new RecordingSceneRenderer())
            .BuildScene(new AnimationDefinition("demo.A", AnimationKind.StrokeDemo), new AnimationParameters());
        Assert.True(scene.IsDemonstration);
    }
}
