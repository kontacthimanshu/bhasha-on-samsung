using Tizen.NUI;
using Tizen.NUI.BaseComponents;

namespace AirLearning.Tv.Navigation;

/// <summary>A full-screen page managed by <see cref="ScreenNavigator"/>.</summary>
internal abstract class Screen : View
{
    protected Screen()
    {
        Size = new Size(1920, 1080);
        Position = new Position(0, 0);
    }

    public ScreenNavigator Navigator { get; internal set; } = null!;

    /// <summary>The view that receives remote focus when the screen is shown.</summary>
    protected virtual View? InitialFocus => null;

    public virtual void OnShown()
    {
        if (InitialFocus is { } v) FocusManager.Instance.SetCurrentFocusView(v);
    }

    public virtual void OnHidden() { }

    /// <summary>Handles a remote key (TV key names, e.g. "XF86Back"). Return true when consumed.</summary>
    public virtual bool OnRemoteKey(string keyName, bool down) => false;

    /// <summary>Called before the screen is removed for good.</summary>
    public virtual Task OnClosingAsync() => Task.CompletedTask;
}
