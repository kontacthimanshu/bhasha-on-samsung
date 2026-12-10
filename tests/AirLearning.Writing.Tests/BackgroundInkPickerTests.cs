using AirLearning.Writing.Rendering;

namespace AirLearning.Writing.Tests;

public class BackgroundInkPickerTests
{
    private static byte[] Scene(int w, int h, params (byte R, byte G, byte B, double Share)[] colours)
    {
        var px = new byte[w * h * 4];
        var i = 0;
        foreach (var (r, g, b, share) in colours)
            for (var n = 0; n < (int)(share * w * h) && i < w * h; n++, i++) { px[i * 4] = r; px[i * 4 + 1] = g; px[i * 4 + 2] = b; px[i * 4 + 3] = 255; }
        return px;
    }

    [Fact]
    public void LearnsForTheConfiguredFrames_ThenFixesTheInk()
    {
        var picker = new BackgroundInkPicker(framesToLearn: 3, sampleStep: 1);
        var scene = Scene(64, 64, (200, 200, 200, 1.0));
        picker.ObserveFrame(scene, 64, 64, 4);
        picker.ObserveFrame(scene, 64, 64, 4);
        Assert.Null(picker.Ink);
        picker.ObserveFrame(scene, 64, 64, 4);
        var ink = picker.Ink;
        Assert.NotNull(ink);
        picker.ObserveFrame(Scene(64, 64, (255, 0, 0, 1.0)), 64, 64, 4); // later frames never change it
        Assert.Equal(ink, picker.Ink);
    }

    [Fact]
    public void RedBackground_GetsANonRedInk()
    {
        var picker = new BackgroundInkPicker(framesToLearn: 1, sampleStep: 1);
        picker.ObserveFrame(Scene(64, 64, (230, 50, 40, 0.7), (240, 200, 170, 0.3)), 64, 64, 4); // red wall + skin
        Assert.NotEqual(0xFF3B30FFu, picker.Ink);
        Assert.NotEqual(0xFF8C00FFu, picker.Ink); // orange is too close too
    }

    [Fact]
    public void NeutralRoom_KeepsTheFamiliarRedOrAnotherVividInk()
    {
        var picker = new BackgroundInkPicker(framesToLearn: 1, sampleStep: 1);
        picker.ObserveFrame(Scene(64, 64, (128, 128, 128, 0.6), (30, 30, 30, 0.4)), 64, 64, 4);
        Assert.Contains(picker.Ink!.Value, BackgroundInkPicker.Candidates);
    }

    [Fact]
    public void Relearn_StartsOver()
    {
        var picker = new BackgroundInkPicker(framesToLearn: 1, sampleStep: 1);
        picker.ObserveFrame(Scene(8, 8, (0, 0, 0, 1.0)), 8, 8, 4);
        Assert.NotNull(picker.Ink);
        picker.Relearn();
        Assert.Null(picker.Ink);
        Assert.True(picker.IsLearning);
    }
}
