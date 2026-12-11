using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace FiveMLauncher
{
    public static class AppInfo
    {
        public const string CurrentVersion = "1.2.7";

        // Dev-owned HTTPS manifest URL. Keep this out of launcher_config.json so users
        // cannot point the updater at an arbitrary executable source.
        public const string UpdateManifestUrl = "https://phuwanaix2.github.io/soft-store-hub-updates/update_manifest.json";

        public const int UpdateManifestMaxBytes = 128 * 1024;
        public const int UpdatePackageMaxBytes = 80 * 1024 * 1024;

        public static string DisplayVersion
        {
            get { return "v" + CurrentVersion; }
        }
    }

    public static class AppPaths
    {
        private static string _userDataDirectory;

        public static string UserDataDirectory
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(_userDataDirectory)) return _userDataDirectory;

                try
                {
                    string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                    if (!string.IsNullOrWhiteSpace(appData))
                    {
                        _userDataDirectory = Path.Combine(appData, "Soft Stores Hub");
                        Directory.CreateDirectory(_userDataDirectory);
                        return _userDataDirectory;
                    }
                }
                catch { }

                _userDataDirectory = AppDomain.CurrentDomain.BaseDirectory;
                return _userDataDirectory;
            }
        }

        public static string CacheDirectory
        {
            get
            {
                string dir = Path.Combine(UserDataDirectory, "cache");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }
    }

    public class ThemePalette
    {
        public string Name { get; private set; }
        public Color Accent { get; private set; }
        public Color Background { get; private set; }
        public Color Surface { get; private set; }
        public Color Card { get; private set; }
        public Color Input { get; private set; }
        public Color Button { get; private set; }
        public Color Text { get; private set; }
        public Color Muted { get; private set; }
        public Color Border { get; private set; }
        public bool IsLight { get; private set; }

        public ThemePalette(string name, bool isLight, Color accent, Color background, Color surface, Color card, Color input, Color button, Color text, Color muted, Color border)
        {
            Name = name;
            IsLight = isLight;
            Accent = accent;
            Background = background;
            Surface = surface;
            Card = card;
            Input = input;
            Button = button;
            Text = text;
            Muted = muted;
            Border = border;
        }
    }

    public static class AppTheme
    {
        public static ThemePalette Current = Get("Soft Store");

        public static List<ThemePalette> All()
        {
            return new List<ThemePalette>()
            {
                T("Soft Store", false, 139,92,246, 7,8,20, 15,16,38, 20,21,48, 27,28,59, 37,39,77, 255,255,255, 112,117,173, 30,32,74)
            };
        }

        public static ThemePalette Get(string name)
        {
            return All()[0];
        }

        private static ThemePalette T(string name, bool isLight, int ar, int ag, int ab, int bgr, int bgg, int bgb, int sr, int sg, int sb, int cr, int cg, int cb, int ir, int ig, int ib, int btr, int btg, int btb, int tr, int tg, int tb, int mr, int mg, int mb, int bor, int bog, int bob)
        {
            return new ThemePalette(
                name, isLight,
                Color.FromArgb(ar, ag, ab),
                Color.FromArgb(bgr, bgg, bgb),
                Color.FromArgb(sr, sg, sb),
                Color.FromArgb(cr, cg, cb),
                Color.FromArgb(ir, ig, ib),
                Color.FromArgb(btr, btg, btb),
                Color.FromArgb(tr, tg, tb),
                Color.FromArgb(mr, mg, mb),
                Color.FromArgb(bor, bog, bob)
            );
        }
    }

    public class LauncherConfig
    {
        public string ThemePreset { get; set; }
        public string AccentColor { get; set; }
        public string FontColor { get; set; }
        public string ButtonColor { get; set; }
        public string BackgroundColor { get; set; }
        public string SurfaceColor { get; set; }
        public string CardColor { get; set; }
        public string InputColor { get; set; }
        public string ThemeMode { get; set; }
        public bool ShowPlayerCount { get; set; }
        public bool ShowDetailsPanel { get; set; }
        public bool AutoUpdateEnabled { get; set; }
        public int PlayerRefreshSeconds { get; set; }
        public bool OptimizeGraphics { get; set; }

        public static LauncherConfig Default()
        {
            return new LauncherConfig()
            {
                ThemePreset = "Soft Store",
                AccentColor = "",
                FontColor = "",
                ButtonColor = "",
                BackgroundColor = "",
                SurfaceColor = "",
                CardColor = "",
                InputColor = "",
                ThemeMode = "Dark",
                ShowPlayerCount = true,
                ShowDetailsPanel = false,
                AutoUpdateEnabled = true,
                PlayerRefreshSeconds = 30,
                OptimizeGraphics = false
            };
        }

        public LauncherConfig Clone()
        {
            return new LauncherConfig()
            {
                ThemePreset = this.ThemePreset,
                AccentColor = this.AccentColor,
                FontColor = this.FontColor,
                ButtonColor = this.ButtonColor,
                BackgroundColor = this.BackgroundColor,
                SurfaceColor = this.SurfaceColor,
                CardColor = this.CardColor,
                InputColor = this.InputColor,
                ThemeMode = this.ThemeMode,
                ShowPlayerCount = this.ShowPlayerCount,
                ShowDetailsPanel = this.ShowDetailsPanel,
                AutoUpdateEnabled = this.AutoUpdateEnabled,
                PlayerRefreshSeconds = this.PlayerRefreshSeconds,
                OptimizeGraphics = this.OptimizeGraphics
            };
        }
    }
}
