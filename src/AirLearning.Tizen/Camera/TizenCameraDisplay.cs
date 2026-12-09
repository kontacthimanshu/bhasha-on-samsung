using TM = Tizen.Multimedia;

namespace AirLearning.Tizen.Camera;

/// <summary>
/// Direct-path preview binding (T059): the camera renders as an underlay of the NUI window, and NUI
/// views above it stay transparent where the video should show. The video rectangle the camera
/// uses (letterbox) matches <c>DisplayTransform</c> in Letterbox mode, so the trail stays aligned.
/// </summary>
public static class TizenCameraDisplay
{
    public static TM.Display ForWindow(global::Tizen.NUI.Window window)
    {
        window.BackgroundColor = global::Tizen.NUI.Color.Transparent;
        return new TM.Display(window);
    }
}
