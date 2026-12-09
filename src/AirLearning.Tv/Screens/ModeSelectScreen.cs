using AirLearning.Core.Session;
using AirLearning.Tv.Navigation;
using AirLearning.Tv.Ui;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;

namespace AirLearning.Tv.Screens;

/// <summary>Six large mode tiles and a language choice (T185). The choice is saved and applied to the next attempt.</summary>
internal sealed class ModeSelectScreen : Screen
{
    private static readonly (LearningModeId Id, string Title, string Hint)[] Modes =
    {
        (LearningModeId.FreeWriting, "Free writing", "Write anything"),
        (LearningModeId.Guided, "Guided", "Copy what you see"),
        (LearningModeId.Alphabet, "Alphabet", "Letters in order"),
        (LearningModeId.Number, "Numbers", "0 to 100"),
        (LearningModeId.Tracing, "Tracing", "Follow the outline"),
        (LearningModeId.ParentAssisted, "With a grown-up", "Parent picks"),
    };

    private readonly AppServices _services;
    private readonly FocusButton _first;
    private readonly FocusButton _language;
    private readonly Action<LearningModeId, string> _chosen;
    private string _languageId;

    public ModeSelectScreen(AppServices services, Action<LearningModeId, string> chosen)
    {
        _services = services;
        _chosen = chosen;
        _languageId = services.Config.Language;
        BackgroundColor = Theme.Background;
        var title = Widgets.Label("How shall we learn?", Theme.Title, Theme.Accent, wrap: false);
        title.Position = new Position(120, 70);
        Add(title);

        var tiles = new List<FocusButton>();
        for (var i = 0; i < Modes.Length; i++)
        {
            var (id, name, hint) = Modes[i];
            var tile = new FocusButton($"{name}\n{hint}", 520) { Size = new Size(520, 260), Position = new Position(120 + i % 3 * 580, 220 + i / 3 * 320) };
            if (id == services.Config.Mode) tile.Text = $"✓ {name}\n{hint}";
            tile.Activated += (_, _) => Choose(id);
            tiles.Add(tile);
            Add(tile);
        }
        _language = new FocusButton(LanguageLabel(), 820) { Position = new Position(120, 900) };
        _language.Activated += (_, _) => { _languageId = _languageId == "en" ? "hi" : "en"; _language.Text = LanguageLabel(); };
        Add(_language);
        // Remote focus: a 3×2 grid above the language row.
        for (var i = 0; i < tiles.Count; i++)
        {
            if (i % 3 < 2) tiles[i].RightFocusableView = tiles[i + 1];
            if (i % 3 > 0) tiles[i].LeftFocusableView = tiles[i - 1];
            if (i < 3) tiles[i].DownFocusableView = tiles[i + 3]; else tiles[i].DownFocusableView = _language;
            if (i >= 3) tiles[i].UpFocusableView = tiles[i - 3];
        }
        _language.UpFocusableView = tiles[3];
        _first = tiles[Math.Max(0, Array.FindIndex(Modes, m => m.Id == services.Config.Mode))];
    }

    private string LanguageLabel() => _languageId == "hi" ? "Language: हिन्दी  (OK to change)" : "Language: English  (OK to change)";

    protected override View? InitialFocus => _first;

    private void Choose(LearningModeId id)
    {
        _services.UpdateConfig(c => c with { Mode = id, Language = _languageId });
        _services.Session.SetMode(id);
        _services.Session.SetLanguage(_languageId);
        _ = Navigator.PopAsync();
        _chosen(id, _languageId);
    }
}
