using System;
using System.Drawing;

namespace FiveMLauncher.UI
{
    public class ThemeChangedEventArgs : EventArgs
    {
        public string ThemeName { get; private set; }
        public ThemeChangedEventArgs(string name)
        {
            ThemeName = name;
        }
    }

    public class ThemeManager
    {
        private static ThemeManager _instance;
        public static ThemeManager Instance
        {
            get { return _instance ?? (_instance = new ThemeManager()); }
        }

        public event EventHandler<ThemeChangedEventArgs> ThemeChanged;

        private string _activeThemeName = "Soft Store";

        public string ActiveThemeName
        {
            get { return _activeThemeName; }
            set
            {
                if (_activeThemeName != value)
                {
                    _activeThemeName = value;
                    OnThemeChanged(new ThemeChangedEventArgs(value));
                }
            }
        }

        protected virtual void OnThemeChanged(ThemeChangedEventArgs e)
        {
            var handler = ThemeChanged;
            if (handler != null)
            {
                handler(this, e);
            }
        }

        // Palette wrappers referencing the current active DesignSystem tokens.
        public Color GetBackgroundColor() { return DesignSystem.Background; }
        public Color GetSurfaceColor() { return DesignSystem.Surface; }
        public Color GetSurfaceHoverColor() { return DesignSystem.SurfaceHover; }
        public Color GetPrimaryColor() { return DesignSystem.Primary; }
        public Color GetPrimaryHoverColor() { return DesignSystem.PrimaryHover; }
        public Color GetSecondaryColor() { return DesignSystem.Secondary; }
        public Color GetSuccessColor() { return DesignSystem.Success; }
        public Color GetErrorColor() { return DesignSystem.Error; }
        public Color GetBorderColor() { return DesignSystem.Border; }
        public Color GetBorderHoverColor() { return DesignSystem.BorderHover; }
        public Color GetTextColor() { return DesignSystem.Text; }
        public Color GetTextMutedColor() { return DesignSystem.TextMuted; }
    }
}
