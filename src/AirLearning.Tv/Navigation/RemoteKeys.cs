namespace AirLearning.Tv.Navigation;

/// <summary>Samsung TV remote key names (ui-interaction.md). Availability per remote is verified at Gate C.</summary>
internal static class RemoteKeys
{
    public const string Ok = "Return";
    public const string Back = "XF86Back";
    public const string Escape = "Escape"; // emulator / keyboard
    public const string Left = "Left";
    public const string Right = "Right";
    public const string Up = "Up";
    public const string Down = "Down";
    public const string Info = "XF86Info";
    public const string PlayPause = "XF86AudioPlayPause";
    public const string Play = "XF86AudioPlay";
    public const string Pause = "XF86AudioPause";
    public const string Red = "XF86Red";
    public const string Green = "XF86Green";
    public const string Yellow = "XF86Yellow";
    public const string Blue = "XF86Blue";
    public const string Menu = "XF86Menu";

    public static bool IsMenu(string k) => k is Menu or "Menu" or "F2";
    public static bool IsBack(string k) => k is Back or Escape or "BackSpace";
    public static bool IsDone(string k) => k is PlayPause or Play or Pause;
}
