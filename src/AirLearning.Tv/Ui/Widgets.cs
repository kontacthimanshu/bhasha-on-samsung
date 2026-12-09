using Tizen.NUI;
using Tizen.NUI.BaseComponents;

namespace AirLearning.Tv.Ui;

/// <summary>A remote-focusable button: OK/Enter activates it; focus is shown by colour AND enlargement (never colour alone).</summary>
internal sealed class FocusButton : View
{
    private readonly TextLabel _label;

    public FocusButton(string text, float width = 520)
    {
        Focusable = true;
        Size = new Size(width, 104);
        BackgroundColor = Theme.Button;
        this.Rounded(18);
        _label = new TextLabel(text)
        {
            WidthResizePolicy = ResizePolicyType.FillToParent,
            HeightResizePolicy = ResizePolicyType.FillToParent,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            PixelSize = Theme.Body + 4,
            TextColor = Theme.ButtonText,
        };
        Add(_label);
        FocusGained += (_, _) => { BackgroundColor = Theme.Accent; _label.TextColor = Theme.FocusText; Scale = new Vector3(1.08f, 1.08f, 1f); };
        FocusLost += (_, _) => { BackgroundColor = Theme.Button; _label.TextColor = Theme.ButtonText; Scale = new Vector3(1f, 1f, 1f); };
        KeyEvent += (_, e) =>
        {
            if (e.Key.State == Key.StateType.Up && e.Key.KeyPressedName is "Return" or "KP_Enter" or "Select")
            {
                Activated?.Invoke(this, EventArgs.Empty);
                return true;
            }
            return false;
        };
    }

    public string Text { get => _label.Text; set => _label.Text = value; }
    public event EventHandler? Activated;
}

internal static class Widgets
{
    public static TextLabel Label(string text, float pixelSize, Color? color = null, bool wrap = true) => new(text)
    {
        PixelSize = pixelSize,
        TextColor = color ?? Theme.Text,
        MultiLine = wrap,
        LineWrapMode = LineWrapMode.Word,
        WidthResizePolicy = ResizePolicyType.FillToParent,
        HeightResizePolicy = ResizePolicyType.FitToChildren,
    };

    public static View Column(float spacing = 28) => new()
    {
        Layout = new LinearLayout { LinearOrientation = LinearLayout.Orientation.Vertical, CellPadding = new Size2D(0, (int)spacing) },
        WidthResizePolicy = ResizePolicyType.FillToParent,
        HeightResizePolicy = ResizePolicyType.FitToChildren,
    };

    public static View Row(float spacing = 32) => new()
    {
        Layout = new LinearLayout { LinearOrientation = LinearLayout.Orientation.Horizontal, CellPadding = new Size2D((int)spacing, 0) },
        WidthResizePolicy = ResizePolicyType.FitToChildren,
        HeightResizePolicy = ResizePolicyType.FitToChildren,
    };

    /// <summary>Links buttons left↔right for the remote's arrow keys.</summary>
    public static void ChainHorizontally(params View[] views)
    {
        for (var i = 0; i < views.Length; i++)
        {
            if (i > 0) views[i].LeftFocusableView = views[i - 1];
            if (i < views.Length - 1) views[i].RightFocusableView = views[i + 1];
        }
    }

    public static void ChainVertically(params View[] views)
    {
        for (var i = 0; i < views.Length; i++)
        {
            if (i > 0) views[i].UpFocusableView = views[i - 1];
            if (i < views.Length - 1) views[i].DownFocusableView = views[i + 1];
        }
    }
}
