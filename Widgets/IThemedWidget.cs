using WinUI.Theming;

namespace WinUI.Widgets;

internal interface IThemedWidget
{
    void ApplyTheme(GlassTheme theme);
    void ApplyLanguage() { }
}
