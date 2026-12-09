using Tizen.NUI;

namespace AirLearning.Tv.Navigation;

/// <summary>Stack of screens with remote Back handling (T054). Back on the root screen exits the app.</summary>
internal sealed class ScreenNavigator
{
    private readonly Window _window;
    private readonly Stack<Screen> _stack = new();
    private readonly Action _exit;

    /// <summary>Creates the diagnostics screen (set by the app). Opened with Info or F1 from any screen.</summary>
    public Func<Screen>? DiagnosticsFactory { get; set; }

    /// <summary>Creates the parent settings screen. Opened with Menu from any screen (FR-079).</summary>
    public Func<Screen>? SettingsFactory { get; set; }

    public ScreenNavigator(Window window, Action exit)
    {
        _window = window;
        _exit = exit;
        _window.KeyEvent += OnKey;
    }

    public Screen? Current => _stack.Count > 0 ? _stack.Peek() : null;
    public int Depth => _stack.Count;

    public void Push(Screen screen)
    {
        if (Current is { } top) { top.OnHidden(); top.Hide(); }
        screen.Navigator = this;
        _stack.Push(screen);
        _window.Add(screen);
        screen.Show();
        screen.OnShown();
    }

    /// <summary>Replaces the whole stack with <paramref name="screen"/>.</summary>
    public async Task ResetToAsync(Screen screen)
    {
        while (_stack.Count > 0) await RemoveTopAsync();
        Push(screen);
    }

    public async Task ReplaceAsync(Screen screen)
    {
        if (_stack.Count > 0) await RemoveTopAsync();
        Push(screen);
    }

    public async Task PopAsync()
    {
        if (_stack.Count <= 1) { _exit(); return; }
        await RemoveTopAsync();
        var top = _stack.Peek();
        top.Show();
        top.OnShown();
    }

    private async Task RemoveTopAsync()
    {
        var s = _stack.Pop();
        s.OnHidden();
        await s.OnClosingAsync();
        _window.Remove(s);
        s.Dispose();
    }

    private void OnKey(object? sender, Window.KeyEventArgs e)
    {
        var name = Theming.AccessibleTheme.Remap(e.Key.KeyPressedName);
        var down = e.Key.State == Key.StateType.Down;
        if (!down && (name == RemoteKeys.Info || name == "F1") && DiagnosticsFactory is { } f && Current is not Screens.DiagnosticsScreen)
        {
            Push(f());
            return;
        }
        if (!down && RemoteKeys.IsMenu(name) && SettingsFactory is { } settings && Current is not Screens.ParentSettingsScreen)
        {
            Push(settings());
            return;
        }
        if (Current?.OnRemoteKey(name, down) == true) return;
        if (!down && RemoteKeys.IsBack(name)) _ = PopAsync();
    }
}
