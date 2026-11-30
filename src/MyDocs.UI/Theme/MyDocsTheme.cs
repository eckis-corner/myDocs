using MudBlazor;
using MyCommon.Ui.Theme;

namespace MyDocs.UI.Theme;

/// <summary>
/// Farbschema und Akzentfarbe wie myLife (EckisTheme aus MyCommon.Ui, 55): riXio-Orange #FAA500 (233, ersetzt Petrol aus 79).
/// Auf Orange steht dunkle Schrift; als Schriftfarbe auf Weiß dient das dunklere Bernstein (app.css).
/// </summary>
public static class MyDocsTheme
{
    public static AppAccent Accent { get; } = AppAccent.MyLife;

    public static MudTheme Create() => EckisTheme.Create(Accent);
}
