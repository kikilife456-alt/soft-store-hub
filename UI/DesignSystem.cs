using System;
using System.Drawing;

namespace FiveMLauncher.UI
{
    public static class DesignSystem
    {
        // Spacing (8px Grid)
        public const int SpaceXS = 4;
        public const int SpaceS = 8;
        public const int SpaceM = 16;
        public const int SpaceL = 24;
        public const int SpaceXL = 32;

        // Visual Corner Radius
        public const int CornerRadius = 10;

        // Colors
        public static readonly Color Background = Color.FromArgb(7, 8, 20);      // Deep space black (#070814)
        public static readonly Color Surface = Color.FromArgb(15, 16, 38);        // Card background (#0f1026)
        public static readonly Color SurfaceHover = Color.FromArgb(22, 24, 56);   // Hover surface (#161838)
        public static readonly Color Primary = Color.FromArgb(139, 92, 246);      // Premium Purple (#8b5cf6)
        public static readonly Color PrimaryHover = Color.FromArgb(124, 58, 237); // Darker purple (#7c3aed)
        public static readonly Color Secondary = Color.FromArgb(100, 116, 139);   // Slate gray (#64748b)
        public static readonly Color Success = Color.FromArgb(16, 185, 129);      // Emerald green (#10b981)
        public static readonly Color Error = Color.FromArgb(239, 68, 68);         // Ruby red (#ef4444)
        public static readonly Color Border = Color.FromArgb(30, 41, 59);         // Slate border (#1e293b)
        public static readonly Color BorderHover = Color.FromArgb(139, 92, 246);  // Purple glow border (#8b5cf6)
        public static readonly Color Text = Color.FromArgb(248, 250, 252);        // Off-white text (#f8fafc)
        public static readonly Color TextMuted = Color.FromArgb(148, 163, 184);   // Muted slate (#94a3b8)

        // Cached Fonts
        private static Font _fontTitle;
        private static Font _fontSubtitle;
        private static Font _fontBody;
        private static Font _fontBodyBold;
        private static Font _fontCaption;
        private static Font _fontCode;
        private static Font _fontIconM;
        private static Font _fontIconS;

        public static Font FontTitle { get { return _fontTitle ?? (_fontTitle = new Font("Segoe UI", 13.5f, FontStyle.Bold)); } }
        public static Font FontSubtitle { get { return _fontSubtitle ?? (_fontSubtitle = new Font("Segoe UI", 11f, FontStyle.Bold)); } }
        public static Font FontBody { get { return _fontBody ?? (_fontBody = new Font("Segoe UI", 9.5f, FontStyle.Regular)); } }
        public static Font FontBodyBold { get { return _fontBodyBold ?? (_fontBodyBold = new Font("Segoe UI", 9.5f, FontStyle.Bold)); } }
        public static Font FontCaption { get { return _fontCaption ?? (_fontCaption = new Font("Segoe UI", 8.5f, FontStyle.Regular)); } }
        public static Font FontCode { get { return _fontCode ?? (_fontCode = new Font("Consolas", 10.5f, FontStyle.Bold)); } }
        public static Font FontIconM { get { return _fontIconM ?? (_fontIconM = new Font("Segoe MDL2 Assets", 12f, FontStyle.Regular)); } }
        public static Font FontIconS { get { return _fontIconS ?? (_fontIconS = new Font("Segoe MDL2 Assets", 9.5f, FontStyle.Regular)); } }

        // Segoe MDL2 Assets Icons Codepoints
        public const string IconServers = "\uE839";
        public const string IconBoost = "\uE945";
        public const string IconDiscord = "\uE8F2";
        public const string IconSettings = "\uE713";
        public const string IconCache = "\uE74D";
        public const string IconAbout = "\uE946";
        public const string IconPlay = "\uE768";
        public const string IconCopy = "\uE8C8";
        public const string IconWebsite = "\uE774";
        public const string IconSearch = "\uE896";
        public const string IconAdd = "\uE710";

        public static void DisposeFonts()
        {
            if (_fontTitle != null) { _fontTitle.Dispose(); _fontTitle = null; }
            if (_fontSubtitle != null) { _fontSubtitle.Dispose(); _fontSubtitle = null; }
            if (_fontBody != null) { _fontBody.Dispose(); _fontBody = null; }
            if (_fontBodyBold != null) { _fontBodyBold.Dispose(); _fontBodyBold = null; }
            if (_fontCaption != null) { _fontCaption.Dispose(); _fontCaption = null; }
            if (_fontCode != null) { _fontCode.Dispose(); _fontCode = null; }
            if (_fontIconM != null) { _fontIconM.Dispose(); _fontIconM = null; }
            if (_fontIconS != null) { _fontIconS.Dispose(); _fontIconS = null; }
        }
    }
}
