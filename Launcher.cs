using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Xml;
using FiveMLauncher.UI;

namespace FiveMLauncher
{
    public class MainForm : Form
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern int SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern bool ReleaseCapture();
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
        private static extern bool WritePrivateProfileString(string section, string key, string value, string fileName);

        private const string ServerDragFormat = "ServerDragItemFormat";

        private static readonly string UserDataDirectory = AppPaths.UserDataDirectory;
        private string configFilePath = Path.Combine(UserDataDirectory, "launcher_config.json");
        private string dataFilePath = Path.Combine(UserDataDirectory, "servers.json");
        private string legacyConfigFilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "launcher_config.json");
        private string legacyDataFilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "servers.json");
        private string legacyCachePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "cache");
        private string legacyDialogCachePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FiveMLauncher");
        private const int MaxServerInfoJsonBytes = 4 * 1024 * 1024;
        private const int MaxLogoBytes = 256 * 1024;

        public LauncherConfig config;
        public List<Server> servers = new List<Server>();
        public string selectedServerId = "";

        // Drag & Drop
        private string activeDragServerId = "";
        private string dropTargetServerId = "";
        private bool dropTargetAfter = false;
        private string reorderDragServerId = "";

        // Grid Layout Components
        private TableLayoutPanel mainGrid;
        private Sidebar sidebar;
        private Panel centerPanel;
        private DetailsPanel detailsPanel;
        private Panel titleBar;

        // Tab Panels
        private Panel pnlServersTab;
        private Panel pnlBoostTab;
        private Panel pnlSettingsTab;
        private Panel pnlCacheTab;
        private string lastAcceptedTabKey = "servers";

        // Servers Tab Inner Controls
        private Panel controlBar;
        private Button btnAddServer;
        private TextBox searchBox;
        private Label searchPlaceholder;
        private FlowLayoutPanel serverListPanel;
        private Panel serverListViewport;
        private ModernScrollBar serverScrollBar;
        private int serverScrollOffset;

        // Boost Tab Controls
        private Button btnRevertGraphics;

        // Global status bar
        private Label lblStatus;
        private Panel updateOverlay;
        private Panel updateOverlayCard;
        private Label lblUpdateOverlayTitle;
        private Label lblUpdateOverlayMessage;
        private ProgressBar updateOverlayProgress;
        private System.Threading.Timer playerRefreshTimer;
        private bool updateCheckInProgress = false;
        private bool updateInstallInProgress = false;
        private Label cacheStatusLabel;
        private ProgressBar cacheProgressBar;
        private Button cacheQuickButton;
        private Button cacheDeepButton;
        private bool cacheCleanupInProgress;
        private int joinInProgress;
        private int fiveMUpdateRecoveryInProgress;
        private int fiveMJoinSequence;

        public MainForm()
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.Size = new Size(1100, 680);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = DesignSystem.Background;

            // Load window and taskbar icon
            string iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app_icon.ico");
            bool iconLoaded = false;
            if (File.Exists(iconPath))
            {
                try
                {
                    this.Icon = new Icon(iconPath);
                    iconLoaded = true;
                }
                catch { }
            }
            if (!iconLoaded)
            {
                try
                {
                    using (Icon embeddedIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
                    {
                        if (embeddedIcon != null)
                        {
                            this.Icon = (Icon)embeddedIcon.Clone();
                        }
                    }
                }
                catch { }
            }

            DoubleBufferHelper.EnableDoubleBuffer(this);

            MigrateLegacyUserDataFiles();
            EnsureReadmeFile();
            LoadConfig();
            LoadServers();
            InitializeComponents();

            RefreshServerList();
            StartPlayerRefreshTimer();
            StartServerMetadataRepair();
        }

        private void InitializeComponents()
        {
            // Custom Title Bar Dragging Region
            titleBar = new Panel();
            titleBar.Size = new Size(1100, 40);
            titleBar.Location = new Point(0, 0);
            titleBar.BackColor = Color.Transparent;
            titleBar.MouseDown += (s, e) => {
                if (e.Button == MouseButtons.Left)
                {
                    ReleaseCapture();
                    SendMessage(this.Handle, 0xA1, 2, 0);
                }
            };

            // Window close and minimize buttons in title bar
            Button btnClose = new Button();
            btnClose.Text = "✕";
            btnClose.Font = new Font("Segoe UI", 9f);
            btnClose.ForeColor = DesignSystem.TextMuted;
            btnClose.BackColor = Color.Transparent;
            btnClose.FlatStyle = FlatStyle.Flat;
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.FlatAppearance.MouseOverBackColor = Color.FromArgb(232, 17, 35);
            btnClose.Size = new Size(40, 40);
            btnClose.Location = new Point(1060, 0);
            btnClose.Cursor = Cursors.Hand;
            btnClose.Click += (s, e) => {
                DesignSystem.DisposeFonts();
                Application.Exit();
            };
            titleBar.Controls.Add(btnClose);

            Button btnMin = new Button();
            btnMin.Text = "—";
            btnMin.Font = new Font("Segoe UI", 9f);
            btnMin.ForeColor = DesignSystem.TextMuted;
            btnMin.BackColor = Color.Transparent;
            btnMin.FlatStyle = FlatStyle.Flat;
            btnMin.FlatAppearance.BorderSize = 0;
            btnMin.Size = new Size(40, 40);
            btnMin.Location = new Point(1020, 0);
            btnMin.Cursor = Cursors.Hand;
            btnMin.Click += (s, e) => this.WindowState = FormWindowState.Minimized;
            titleBar.Controls.Add(btnMin);

            this.Controls.Add(titleBar);

            // TableLayoutPanel Grid Layout (Zero Overlapping, native DPI safe)
            mainGrid = new TableLayoutPanel();
            mainGrid.ColumnCount = 3;
            mainGrid.RowCount = 1;
            mainGrid.Location = new Point(0, 40);
            mainGrid.Size = new Size(1100, 640);
            mainGrid.BackColor = Color.Transparent;
            mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200f));
            mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            mainGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280f));
            mainGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            // Instantiation of decoupled layout panels
            sidebar = new Sidebar();
            sidebar.SetVersionText(AppInfo.DisplayVersion);
            sidebar.TabSelected += (s, key) => SwitchTab(key);
            sidebar.CloseFiveMClicked += (s, e) => ConfirmAndCloseAllFiveM();

            centerPanel = new Panel();
            centerPanel.Dock = DockStyle.Fill;
            DoubleBufferHelper.EnableDoubleBuffer(centerPanel);

            detailsPanel = new DetailsPanel();
            detailsPanel.JoinClicked += (s, server) => LaunchFiveM(server);
            detailsPanel.CloseClicked += (s, ev) => ShowDetailsPanel(false);

            // Add views into grid cells
            mainGrid.Controls.Add(sidebar, 0, 0);
            mainGrid.Controls.Add(centerPanel, 1, 0);
            mainGrid.Controls.Add(detailsPanel, 2, 0);

            // Set details panel initially hidden, letting server list fill width
            detailsPanel.Visible = false;
            mainGrid.ColumnStyles[2].Width = 0f;
            mainGrid.PerformLayout();

            this.Controls.Add(mainGrid);

            // Inner Canvas Tabs setup
            InitializeTabViews();

            // Status indicator
            lblStatus = new Label();
            lblStatus.Text = "แผงควบคุมระบบคลาวด์เปิดทำงานแล้ว";
            lblStatus.Font = DesignSystem.FontCaption;
            lblStatus.ForeColor = DesignSystem.TextMuted;
            lblStatus.Location = new Point(10, 610);
            lblStatus.Size = new Size(580, 20);
            pnlServersTab.Controls.Add(lblStatus);
            LayoutServersTab();

            InitializeUpdateOverlay();

            // Custom rounded main form styling outline
            this.Paint += (s, e) => {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle borderRect = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
                using (GraphicsPath path = GetRoundedRectPath(borderRect, 16))
                using (Pen borderPen = new Pen(DesignSystem.Border, 1))
                {
                    e.Graphics.DrawPath(borderPen, path);
                }
            };
        }

        private void InitializeUpdateOverlay()
        {
            updateOverlay = new Panel();
            updateOverlay.Dock = DockStyle.Fill;
            updateOverlay.BackColor = Color.FromArgb(7, 8, 20);
            updateOverlay.Visible = false;
            updateOverlay.Cursor = Cursors.WaitCursor;
            DoubleBufferHelper.EnableDoubleBuffer(updateOverlay);

            updateOverlayCard = new Panel();
            updateOverlayCard.Size = new Size(460, 190);
            updateOverlayCard.BackColor = Color.Transparent;
            DoubleBufferHelper.EnableDoubleBuffer(updateOverlayCard);
            updateOverlayCard.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0, updateOverlayCard.Width - 1, updateOverlayCard.Height - 1);
                using (GraphicsPath path = GetRoundedRectPath(rect, 12))
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(15, 16, 38)))
                using (Pen border = new Pen(DesignSystem.Primary, 1))
                {
                    e.Graphics.FillPath(bg, path);
                    e.Graphics.DrawPath(border, path);
                }
            };

            lblUpdateOverlayTitle = new Label();
            lblUpdateOverlayTitle.Text = "กำลังอัปเดตโปรแกรม";
            lblUpdateOverlayTitle.Font = DesignSystem.FontTitle;
            lblUpdateOverlayTitle.ForeColor = DesignSystem.Text;
            lblUpdateOverlayTitle.Location = new Point(26, 24);
            lblUpdateOverlayTitle.Size = new Size(408, 30);
            updateOverlayCard.Controls.Add(lblUpdateOverlayTitle);

            lblUpdateOverlayMessage = new Label();
            lblUpdateOverlayMessage.Text = "กำลังเตรียมไฟล์อัปเดต กรุณาอย่าปิดโปรแกรม";
            lblUpdateOverlayMessage.Font = DesignSystem.FontBody;
            lblUpdateOverlayMessage.ForeColor = DesignSystem.TextMuted;
            lblUpdateOverlayMessage.Location = new Point(26, 62);
            lblUpdateOverlayMessage.Size = new Size(408, 48);
            updateOverlayCard.Controls.Add(lblUpdateOverlayMessage);

            updateOverlayProgress = new ProgressBar();
            updateOverlayProgress.Style = ProgressBarStyle.Marquee;
            updateOverlayProgress.MarqueeAnimationSpeed = 28;
            updateOverlayProgress.Location = new Point(26, 124);
            updateOverlayProgress.Size = new Size(408, 18);
            updateOverlayCard.Controls.Add(updateOverlayProgress);

            Label hint = new Label();
            hint.Text = "โปรแกรมจะรีสตาร์ทเองเมื่ออัปเดตเสร็จ";
            hint.Font = DesignSystem.FontCaption;
            hint.ForeColor = DesignSystem.TextMuted;
            hint.Location = new Point(26, 152);
            hint.Size = new Size(408, 22);
            updateOverlayCard.Controls.Add(hint);

            updateOverlay.Controls.Add(updateOverlayCard);
            updateOverlay.Resize += (s, e) => LayoutUpdateOverlay();
            this.Controls.Add(updateOverlay);
            updateOverlay.BringToFront();
            LayoutUpdateOverlay();
        }

        private void LayoutUpdateOverlay()
        {
            if (updateOverlay == null || updateOverlayCard == null) return;
            updateOverlayCard.Location = new Point(
                Math.Max(0, (updateOverlay.ClientSize.Width - updateOverlayCard.Width) / 2),
                Math.Max(0, (updateOverlay.ClientSize.Height - updateOverlayCard.Height) / 2));
        }

        private void ShowUpdateProgress(string message)
        {
            if (this.InvokeRequired)
            {
                if (!this.IsHandleCreated) return;
                this.BeginInvoke((MethodInvoker)delegate { ShowUpdateProgress(message); });
                return;
            }

            if (updateOverlay == null) return;
            if (lblUpdateOverlayMessage != null) lblUpdateOverlayMessage.Text = message;
            updateOverlay.Visible = true;
            updateOverlay.Enabled = true;
            updateOverlay.BringToFront();
            updateOverlayProgress.MarqueeAnimationSpeed = 28;
            this.UseWaitCursor = true;
        }

        private void SetUpdateProgressMessage(string message)
        {
            if (this.InvokeRequired)
            {
                if (!this.IsHandleCreated) return;
                this.BeginInvoke((MethodInvoker)delegate { SetUpdateProgressMessage(message); });
                return;
            }

            if (lblUpdateOverlayMessage != null) lblUpdateOverlayMessage.Text = message;
            if (updateOverlay != null && updateOverlay.Visible) updateOverlay.BringToFront();
        }

        private void HideUpdateProgress()
        {
            if (this.InvokeRequired)
            {
                if (!this.IsHandleCreated) return;
                this.BeginInvoke((MethodInvoker)delegate { HideUpdateProgress(); });
                return;
            }

            if (updateOverlayProgress != null) updateOverlayProgress.MarqueeAnimationSpeed = 0;
            if (updateOverlay != null) updateOverlay.Visible = false;
            this.UseWaitCursor = false;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            UpdateFormRegion();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (config.AutoUpdateEnabled)
            {
                BeginCheckForUpdates(false);
            }
            else
            {
                SetSidebarSyncStatus("อัปเดต: auto ปิดอยู่");
            }
        }

        private void UpdateFormRegion()
        {
            Rectangle rect = new Rectangle(0, 0, this.Width, this.Height);
            using (GraphicsPath path = GetRoundedRectPath(rect, 16))
            {
                this.Region = new Region(path);
            }
        }

        private void InitializeTabViews()
        {
            // 1. SERVERS LIST TAB
            pnlServersTab = new Panel();
            pnlServersTab.Dock = DockStyle.Fill;
            pnlServersTab.BackColor = Color.Transparent;
            pnlServersTab.Resize += (s, e) => LayoutServersTab();
            DoubleBufferHelper.EnableDoubleBuffer(pnlServersTab);
            centerPanel.Controls.Add(pnlServersTab);

            // Search control bar
            controlBar = new Panel();
            controlBar.Location = new Point(10, 20);
            controlBar.Size = new Size(430, 48);
            controlBar.BackColor = DesignSystem.Surface;
            controlBar.Paint += (s, e) => {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, controlBar.Width - 1, controlBar.Height - 1);
                using (GraphicsPath path = GetRoundedRectPath(r, 6))
                using (Pen borderPen = new Pen(DesignSystem.Border, 1))
                {
                    e.Graphics.DrawPath(borderPen, path);
                }
            };

            // Search Textbox
            searchBox = new TextBox();
            searchBox.BorderStyle = BorderStyle.None;
            searchBox.Font = DesignSystem.FontBody;
            searchBox.BackColor = DesignSystem.Surface;
            searchBox.ForeColor = DesignSystem.Text;
            searchBox.Location = new Point(40, 16);
            searchBox.Size = new Size(370, 20);
            searchBox.TextChanged += (s, e) => RefreshServerList();
            controlBar.Controls.Add(searchBox);

            searchPlaceholder = new Label();
            searchPlaceholder.Text = DesignSystem.IconSearch + "   ค้นหาเซิร์ฟเวอร์ด้วยชื่อหรือไอพี...";
            searchPlaceholder.Font = new Font("Segoe MDL2 Assets", 9.5f, FontStyle.Regular);
            searchPlaceholder.ForeColor = DesignSystem.TextMuted;
            searchPlaceholder.Location = new Point(40, 16);
            searchPlaceholder.Size = new Size(300, 20);
            searchPlaceholder.Cursor = Cursors.IBeam;
            searchPlaceholder.Click += (s, e) => searchBox.Focus();
            controlBar.Controls.Add(searchPlaceholder);

            searchBox.GotFocus += (s, e) => searchPlaceholder.Visible = false;
            searchBox.LostFocus += (s, e) => { if (string.IsNullOrEmpty(searchBox.Text)) searchPlaceholder.Visible = true; };
            searchPlaceholder.BringToFront();

            pnlServersTab.Controls.Add(controlBar);

            // Add Server Button next to search bar
            btnAddServer = new Button();
            btnAddServer.Size = new Size(164, 48);
            btnAddServer.Location = new Point(450, 20);
            btnAddServer.Cursor = Cursors.Hand;
            btnAddServer.FlatStyle = FlatStyle.Flat;
            btnAddServer.FlatAppearance.BorderSize = 0;
            btnAddServer.FlatAppearance.MouseOverBackColor = Color.Transparent;
            btnAddServer.FlatAppearance.MouseDownBackColor = Color.Transparent;
            btnAddServer.BackColor = Color.Transparent;
            btnAddServer.Text = "";
            btnAddServer.AccessibleName = "Add Server";

            bool isAddHovered = false;
            bool isAddPressed = false;
            btnAddServer.MouseEnter += (s, e) => { isAddHovered = true; btnAddServer.Invalidate(); };
            btnAddServer.MouseLeave += (s, e) => { isAddHovered = false; isAddPressed = false; btnAddServer.Invalidate(); };
            btnAddServer.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) { isAddPressed = true; btnAddServer.Invalidate(); } };
            btnAddServer.MouseUp += (s, e) => { isAddPressed = false; btnAddServer.Invalidate(); };

            btnAddServer.Click += (s, e) => {
                using (ServerDialog dlg = new ServerDialog(null))
                {
                    if (dlg.ShowDialog() == DialogResult.OK)
                    {
                        Server addedServer = dlg.ServerData;
                        servers.Add(addedServer);
                        SaveServers();
                        RefreshServerList();
                        QueryServerStatsAsync(addedServer);
                        StartServerMetadataRepair();
                    }
                }
            };

            btnAddServer.Paint += (s, e) => {
                try
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                    Rectangle r = new Rectangle(0, 0, btnAddServer.Width - 1, btnAddServer.Height - 1);
                    using (GraphicsPath path = GetRoundedRectPath(r, 6))
                    {
                        Color bg = isAddPressed ? Color.FromArgb(109, 40, 217) : (isAddHovered ? DesignSystem.PrimaryHover : DesignSystem.Primary);
                        using (SolidBrush bgBrush = new SolidBrush(bg))
                        {
                            e.Graphics.FillPath(bgBrush, path);
                        }
                    }

                    if (isAddHovered || isAddPressed)
                    {
                        using (Pen border = new Pen(Color.FromArgb(170, 216, 204, 255), 1))
                        using (GraphicsPath borderPath = GetRoundedRectPath(r, 6))
                        {
                            e.Graphics.DrawPath(border, borderPath);
                        }
                    }

                    string label = btnAddServer.Width >= 146 ? "ADD SERVER" : "ADD";
                    Size labelSize = TextRenderer.MeasureText(
                        e.Graphics,
                        label,
                        DesignSystem.FontBodyBold,
                        new Size(220, btnAddServer.Height),
                        TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

                    int iconSize = 26;
                    int gap = 8;
                    int contentWidth = iconSize + gap + labelSize.Width;
                    int startX = Math.Max(12, (btnAddServer.Width - contentWidth) / 2);
                    int offsetY = isAddPressed ? 1 : 0;
                    Rectangle iconRect = new Rectangle(startX, (btnAddServer.Height - iconSize) / 2 + offsetY, iconSize, iconSize);
                    Rectangle textRect = new Rectangle(iconRect.Right + gap, offsetY, Math.Min(labelSize.Width + 6, btnAddServer.Width - iconRect.Right - gap - 10), btnAddServer.Height);

                    using (GraphicsPath iconPath = GetRoundedRectPath(iconRect, 8))
                    using (SolidBrush iconBrush = new SolidBrush(Color.FromArgb(34, 255, 255, 255)))
                    {
                        e.Graphics.FillPath(iconBrush, iconPath);
                    }

                    TextRenderer.DrawText(
                        e.Graphics,
                        DesignSystem.IconAdd,
                        DesignSystem.FontIconM,
                        iconRect,
                        Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

                    TextRenderer.DrawText(
                        e.Graphics,
                        label,
                        DesignSystem.FontBodyBold,
                        textRect,
                        Color.White,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                }
                catch
                {
                    TextRenderer.DrawText(e.Graphics, "+ ADD SERVER", DesignSystem.FontBodyBold, btnAddServer.ClientRectangle, DesignSystem.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            };

            pnlServersTab.Controls.Add(btnAddServer);

            // Server list viewport with a compact custom scrollbar.
            serverListViewport = new Panel();
            serverListViewport.Location = new Point(10, 80);
            serverListViewport.Size = new Size(590, 520);
            serverListViewport.BackColor = Color.Transparent;
            serverListViewport.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            serverListViewport.MouseWheel += (s, e) => ScrollServerList(-e.Delta / 2);
            DoubleBufferHelper.EnableDoubleBuffer(serverListViewport);
            pnlServersTab.Controls.Add(serverListViewport);

            serverListPanel = new FlowLayoutPanel();
            serverListPanel.Location = new Point(0, 0);
            serverListPanel.Size = new Size(590, 520);
            serverListPanel.AutoScroll = false;
            serverListPanel.AllowDrop = true; // Support drag-drop target reordering
            serverListPanel.FlowDirection = FlowDirection.TopDown;
            serverListPanel.WrapContents = false;
            serverListPanel.BackColor = Color.Transparent;
            serverListPanel.MouseWheel += (s, e) => ScrollServerList(-e.Delta / 2);
            DoubleBufferHelper.EnableDoubleBuffer(serverListPanel);
            serverListViewport.Controls.Add(serverListPanel);

            serverScrollBar = new ModernScrollBar();
            serverScrollBar.ValueChanged += (s, e) => ApplyServerScrollOffset();
            serverScrollBar.MouseWheel += (s, e) => ScrollServerList(-e.Delta / 2);
            pnlServersTab.Controls.Add(serverScrollBar);

            // 2. FIVEM BOOST TAB
            pnlBoostTab = new Panel();
            pnlBoostTab.Dock = DockStyle.Fill;
            pnlBoostTab.BackColor = Color.Transparent;
            pnlBoostTab.Visible = false;
            DoubleBufferHelper.EnableDoubleBuffer(pnlBoostTab);
            centerPanel.Controls.Add(pnlBoostTab);

            Label lblBoostTitle = new Label();
            lblBoostTitle.Text = "Boost FPS";
            lblBoostTitle.Font = DesignSystem.FontTitle;
            lblBoostTitle.ForeColor = DesignSystem.Text;
            lblBoostTitle.Location = new Point(20, 20);
            lblBoostTitle.Size = new Size(400, 30);
            pnlBoostTab.Controls.Add(lblBoostTitle);

            Label lblBoostDesc = new Label();
            lblBoostDesc.Text = "ตัวเลือกที่กระทบไฟล์กราฟิก FiveM ควรเปิดเฉพาะเมื่อเข้าใจผลลัพธ์แล้ว";
            lblBoostDesc.Font = DesignSystem.FontBody;
            lblBoostDesc.ForeColor = DesignSystem.TextMuted;
            lblBoostDesc.Location = new Point(20, 52);
            lblBoostDesc.Size = new Size(620, 24);
            pnlBoostTab.Controls.Add(lblBoostDesc);

            pnlBoostTab.Controls.Add(CreateSettingToggleCard(
                "Optimize Shadows & LOD",
                "ลดทอนเงาและระยะรายละเอียดบางส่วน เพื่อลดภาระเครื่องก่อนเข้าเกม",
                new Point(20, 90),
                config.OptimizeGraphics,
                delegate(bool enabled)
                {
                    config.OptimizeGraphics = enabled;
                    SaveConfig();
                }));

            btnRevertGraphics = new Button();
            btnRevertGraphics.Text = "กู้คืนกราฟิกดั้งเดิม";
            btnRevertGraphics.Font = DesignSystem.FontBodyBold;
            btnRevertGraphics.BackColor = DesignSystem.Surface;
            btnRevertGraphics.ForeColor = DesignSystem.Text;
            btnRevertGraphics.Size = new Size(180, 36);
            btnRevertGraphics.Location = new Point(20, 190);
            btnRevertGraphics.Cursor = Cursors.Hand;
            btnRevertGraphics.FlatStyle = FlatStyle.Flat;
            btnRevertGraphics.FlatAppearance.BorderSize = 0;
            btnRevertGraphics.Click += (s, e) => {
                ApplyFiveMGraphicsOptimization(false);
                CustomMessageBox.Show("กู้คืนไฟล์กราฟิก gta5_settings.xml สำเร็จ!", "คืนค่าสำเร็จ", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            btnRevertGraphics.Paint += (s, e) => {
                try
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    Rectangle r = new Rectangle(0, 0, btnRevertGraphics.Width - 1, btnRevertGraphics.Height - 1);
                    using (GraphicsPath path = GetRoundedRectPath(r, 6))
                    using (SolidBrush bgBrush = new SolidBrush(DesignSystem.Surface))
                    {
                        e.Graphics.FillPath(bgBrush, path);
                    }
                    TextRenderer.DrawText(e.Graphics, btnRevertGraphics.Text, DesignSystem.FontBodyBold, btnRevertGraphics.ClientRectangle, DesignSystem.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                catch
                {
                    TextRenderer.DrawText(e.Graphics, btnRevertGraphics.Text, DesignSystem.FontBodyBold, btnRevertGraphics.ClientRectangle, DesignSystem.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            };
            pnlBoostTab.Controls.Add(btnRevertGraphics);

            // 3. SETTINGS TAB
            pnlSettingsTab = new Panel();
            pnlSettingsTab.Dock = DockStyle.Fill;
            pnlSettingsTab.BackColor = Color.Transparent;
            pnlSettingsTab.Visible = false;
            DoubleBufferHelper.EnableDoubleBuffer(pnlSettingsTab);
            centerPanel.Controls.Add(pnlSettingsTab);

            Label lblSetTitle = new Label();
            lblSetTitle.Text = "ตั้งค่า";
            lblSetTitle.Font = DesignSystem.FontTitle;
            lblSetTitle.ForeColor = DesignSystem.Text;
            lblSetTitle.Location = new Point(20, 20);
            lblSetTitle.Size = new Size(400, 30);
            pnlSettingsTab.Controls.Add(lblSetTitle);

            Label lblSetDesc = new Label();
            lblSetDesc.Text = "เก็บเฉพาะตัวเลือกที่ส่งผลต่อการใช้งานจริง เพื่อลดความสับสน";
            lblSetDesc.Font = DesignSystem.FontBody;
            lblSetDesc.ForeColor = DesignSystem.TextMuted;
            lblSetDesc.Location = new Point(20, 52);
            lblSetDesc.Size = new Size(620, 24);
            pnlSettingsTab.Controls.Add(lblSetDesc);

            pnlSettingsTab.Controls.Add(CreateSettingToggleCard(
                "แสดงจำนวนสมาชิกเซิร์ฟเวอร์",
                "ดึงข้อมูลผู้เล่นจาก FiveM endpoint เป็นรอบๆ ถ้าปิดจะแสดงเฉพาะชื่อและ IP",
                new Point(20, 90),
                config.ShowPlayerCount,
                delegate(bool enabled)
                {
                    config.ShowPlayerCount = enabled;
                    SaveConfig();
                    RefreshServerList();
                    if (enabled)
                    {
                        foreach (var sv in servers)
                        {
                            QueryServerStatsAsync(sv);
                        }
                    }
                }));

            pnlSettingsTab.Controls.Add(CreateSettingToggleCard(
                "แสดงแถบรายละเอียดเซิร์ฟเวอร์",
                "เปิด right bar เมื่อเลือกเซิร์ฟเวอร์ ถ้าปิดจะใช้พื้นที่รายการเต็ม",
                new Point(20, 188),
                config.ShowDetailsPanel,
                delegate(bool enabled)
                {
                    config.ShowDetailsPanel = enabled;
                    SaveConfig();
                    if (!enabled)
                    {
                        ShowDetailsPanel(false);
                    }
                    else
                    {
                        LayoutServersTab();
                    }
                }));

            pnlSettingsTab.Controls.Add(CreateSettingToggleCard(
                "Auto Update",
                "ตรวจสอบเวอร์ชันใหม่อัตโนมัติเมื่อเปิดโปรแกรม ยังถามยืนยันก่อนติดตั้งเสมอ",
                new Point(20, 286),
                config.AutoUpdateEnabled,
                delegate(bool enabled)
                {
                    config.AutoUpdateEnabled = enabled;
                    SaveConfig();
                    SetSidebarSyncStatus(enabled ? "อัปเดต: auto เปิดอยู่" : "อัปเดต: auto ปิดอยู่");
                }));

            pnlSettingsTab.Controls.Add(CreateSettingsActionButton(
                "Check Update",
                new Point(20, 390),
                180,
                delegate(object sender, EventArgs args)
                {
                    BeginCheckForUpdates(true);
                }));

            // 4. FIVE M CACHE TAB
            pnlCacheTab = new Panel();
            pnlCacheTab.Dock = DockStyle.Fill;
            pnlCacheTab.BackColor = Color.Transparent;
            pnlCacheTab.Visible = false;
            DoubleBufferHelper.EnableDoubleBuffer(pnlCacheTab);
            centerPanel.Controls.Add(pnlCacheTab);

            Label lblCacheTitle = new Label();
            lblCacheTitle.Text = "ล้าง Cache FiveM";
            lblCacheTitle.Font = DesignSystem.FontTitle;
            lblCacheTitle.ForeColor = DesignSystem.Text;
            lblCacheTitle.Location = new Point(20, 20);
            lblCacheTitle.Size = new Size(400, 30);
            pnlCacheTab.Controls.Add(lblCacheTitle);

            Label lblCacheDesc = new Label();
            lblCacheDesc.Text = "เลือกตามอาการของเกม ระบบจะไม่ลบไฟล์ GTA V หลักหรือ CitizenFX.ini";
            lblCacheDesc.Font = DesignSystem.FontBody;
            lblCacheDesc.ForeColor = DesignSystem.TextMuted;
            lblCacheDesc.Location = new Point(20, 52);
            lblCacheDesc.Size = new Size(680, 24);
            pnlCacheTab.Controls.Add(lblCacheDesc);

            pnlCacheTab.Controls.Add(CreateCacheActionCard(
                "ล้าง Cache ทั่วไป (แนะนำ)",
                "ลบไฟล์ชั่วคราวและ cache เก่าที่ค้างอยู่ เก็บไฟล์เกมหลัก, resource ชุดใหญ่ และ NUI ไว้ เหมาะกับอาการโหลดผิดปกติ",
                new Point(20, 90),
                false));

            pnlCacheTab.Controls.Add(CreateCacheActionCard(
                "ล้าง Cache แบบหมด",
                "ลบ cache resource ของเซิร์ฟเวอร์และ NUI เพิ่มเติม ครั้งถัดไปต้องดาวน์โหลดข้อมูลใหม่ อาจใช้เวลาและอินเทอร์เน็ตมากขึ้น",
                new Point(20, 218),
                true));

            cacheStatusLabel = new Label();
            cacheStatusLabel.Text = "พร้อมทำงาน";
            cacheStatusLabel.Font = DesignSystem.FontCaption;
            cacheStatusLabel.ForeColor = DesignSystem.TextMuted;
            cacheStatusLabel.Location = new Point(20, 340);
            cacheStatusLabel.Size = new Size(680, 22);
            pnlCacheTab.Controls.Add(cacheStatusLabel);

            cacheProgressBar = new ProgressBar();
            cacheProgressBar.Style = ProgressBarStyle.Marquee;
            cacheProgressBar.MarqueeAnimationSpeed = 30;
            cacheProgressBar.Location = new Point(20, 370);
            cacheProgressBar.Size = new Size(420, 10);
            cacheProgressBar.Visible = false;
            pnlCacheTab.Controls.Add(cacheProgressBar);

        }

        private Panel CreateCacheActionCard(string title, string description, Point location, bool deep)
        {
            Panel card = new Panel();
            card.Location = location;
            card.Size = new Size(680, 110);
            card.BackColor = Color.Transparent;
            card.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
                using (GraphicsPath path = GetRoundedRectPath(rect, 8))
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(12, 13, 30)))
                using (Pen border = new Pen(deep ? Color.FromArgb(126, 78, 168) : DesignSystem.Border, 1))
                {
                    e.Graphics.FillPath(bg, path);
                    e.Graphics.DrawPath(border, path);
                }
            };

            Label titleLabel = new Label();
            titleLabel.Text = title;
            titleLabel.Font = DesignSystem.FontSubtitle;
            titleLabel.ForeColor = DesignSystem.Text;
            titleLabel.Location = new Point(18, 14);
            titleLabel.Size = new Size(380, 24);
            card.Controls.Add(titleLabel);

            Label descriptionLabel = new Label();
            descriptionLabel.Text = description;
            descriptionLabel.Font = DesignSystem.FontCaption;
            descriptionLabel.ForeColor = DesignSystem.TextMuted;
            descriptionLabel.Location = new Point(18, 42);
            descriptionLabel.Size = new Size(470, 54);
            card.Controls.Add(descriptionLabel);

            Button actionButton = CreateSettingsActionButton(
                deep ? "ล้างแบบลึก" : "ล้างทั่วไป",
                new Point(card.Width - 150, 35),
                126,
                delegate(object sender, EventArgs args) { RequestCacheCleanup(deep); });
            card.Controls.Add(actionButton);
            if (deep) cacheDeepButton = actionButton;
            else cacheQuickButton = actionButton;
            return card;
        }

        private Panel CreateSettingToggleCard(string title, string description, Point location, bool initialValue, Action<bool> onChanged)
        {
            Panel card = new Panel();
            card.Location = location;
            card.Size = new Size(620, 86);
            card.BackColor = Color.Transparent;
            card.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            bool currentValue = initialValue;
            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
                using (GraphicsPath path = GetRoundedRectPath(rect, 8))
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(12, 13, 30)))
                using (Pen border = new Pen(DesignSystem.Border, 1))
                {
                    e.Graphics.FillPath(bg, path);
                    e.Graphics.DrawPath(border, path);
                }

                Rectangle toggleRect = GetSettingToggleRect(card);
                Color trackColor = currentValue ? DesignSystem.Primary : Color.FromArgb(48, 54, 78);
                using (GraphicsPath path = GetRoundedRectPath(toggleRect, 14))
                using (SolidBrush bg = new SolidBrush(trackColor))
                using (Pen borderPen = new Pen(currentValue ? DesignSystem.PrimaryHover : Color.FromArgb(76, 84, 112), 1))
                {
                    e.Graphics.FillPath(bg, path);
                    e.Graphics.DrawPath(borderPen, path);
                }

                int knobSize = 22;
                int knobPadding = (toggleRect.Height - knobSize) / 2;
                int knobX = currentValue ? toggleRect.Right - knobSize - knobPadding : toggleRect.X + knobPadding;
                Rectangle knobRect = new Rectangle(knobX, toggleRect.Y + knobPadding, knobSize, knobSize);
                using (GraphicsPath knobPath = GetRoundedRectPath(knobRect, knobSize / 2))
                using (SolidBrush knobBrush = new SolidBrush(currentValue ? Color.White : Color.FromArgb(203, 213, 225)))
                {
                    e.Graphics.FillPath(knobBrush, knobPath);
                }
            };

            Label titleLabel = new Label();
            titleLabel.Text = title;
            titleLabel.Font = DesignSystem.FontBodyBold;
            titleLabel.ForeColor = DesignSystem.Text;
            titleLabel.Location = new Point(18, 16);
            titleLabel.Size = new Size(440, 22);
            card.Controls.Add(titleLabel);

            Label descLabel = new Label();
            descLabel.Text = description;
            descLabel.Font = DesignSystem.FontCaption;
            descLabel.ForeColor = DesignSystem.TextMuted;
            descLabel.Location = new Point(18, 42);
            descLabel.Size = new Size(440, 32);
            card.Controls.Add(descLabel);

            card.MouseMove += (s, e) =>
            {
                card.Cursor = GetSettingToggleRect(card).Contains(e.Location) ? Cursors.Hand : Cursors.Default;
            };
            card.MouseLeave += (s, e) => card.Cursor = Cursors.Default;
            card.MouseClick += (s, e) =>
            {
                if (!GetSettingToggleRect(card).Contains(e.Location)) return;

                currentValue = !currentValue;
                if (onChanged != null) onChanged(currentValue);
                card.Invalidate();
            };

            return card;
        }

        private Button CreateSettingsActionButton(string text, Point location, int width, EventHandler onClick)
        {
            Button btn = new Button();
            btn.Text = "";
            btn.Location = location;
            btn.Size = new Size(width, 40);
            btn.Cursor = Cursors.Hand;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = Color.Transparent;
            btn.FlatAppearance.MouseDownBackColor = Color.Transparent;
            btn.BackColor = Color.Transparent;

            bool isHovered = false;
            bool isPressed = false;
            btn.MouseEnter += (s, e) => { isHovered = true; btn.Invalidate(); };
            btn.MouseLeave += (s, e) => { isHovered = false; isPressed = false; btn.Invalidate(); };
            btn.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) { isPressed = true; btn.Invalidate(); } };
            btn.MouseUp += (s, e) => { isPressed = false; btn.Invalidate(); };
            if (onClick != null) btn.Click += onClick;

            btn.Paint += (s, e) =>
            {
                try
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    Rectangle rect = new Rectangle(0, 0, btn.Width - 1, btn.Height - 1);
                    Color bg = isPressed ? Color.FromArgb(109, 40, 217) : (isHovered ? DesignSystem.PrimaryHover : DesignSystem.Primary);
                    using (GraphicsPath path = GetRoundedRectPath(rect, 6))
                    using (SolidBrush brush = new SolidBrush(bg))
                    {
                        e.Graphics.FillPath(brush, path);
                    }

                    TextRenderer.DrawText(
                        e.Graphics,
                        text,
                        DesignSystem.FontBodyBold,
                        btn.ClientRectangle,
                        DesignSystem.Text,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                }
                catch
                {
                    TextRenderer.DrawText(e.Graphics, text, DesignSystem.FontBodyBold, btn.ClientRectangle, DesignSystem.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            };

            return btn;
        }

        private Rectangle GetSettingToggleRect(Control card)
        {
            return new Rectangle(Math.Max(18, card.Width - 78), 29, 54, 28);
        }

        private void SwitchTab(string key)
        {
            if (key == "discord")
            {
                DialogResult choice = CustomMessageBox.Show(
                    "กำลังจะเปิด Discord ร้านในเว็บเบราว์เซอร์\n\nลิงก์: https://discord.gg/MX9F43kKFY\n\nต้องการเปิดลิงก์นี้หรือไม่?",
                    "เปิด Discord ร้าน",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information);
                if (choice != DialogResult.Yes)
                {
                    if (sidebar != null) sidebar.SetActiveTab(lastAcceptedTabKey);
                    return;
                }

                lastAcceptedTabKey = key;
                System.Diagnostics.Process.Start("https://discord.gg/MX9F43kKFY");
                return;
            }

            lastAcceptedTabKey = key;
            pnlServersTab.Visible = key == "servers";
            pnlBoostTab.Visible = key == "boost";
            pnlSettingsTab.Visible = key == "settings";
            pnlCacheTab.Visible = key == "cache";
        }

        private void RequestCacheCleanup(bool deep)
        {
            if (cacheCleanupInProgress) return;

            string message = deep
                ? "โหมดล้างแบบหมดจะลบ cache resource ของเซิร์ฟเวอร์และ NUI เพิ่มเติม\n\nครั้งถัดไปที่เข้าเซิร์ฟเวอร์จะต้องดาวน์โหลดข้อมูลเหล่านี้ใหม่ อาจใช้เวลาและอินเทอร์เน็ตมากขึ้น\n\nไฟล์เกม GTA V และ CitizenFX.ini จะไม่ถูกลบ\n\nต้องการดำเนินการต่อหรือไม่?"
                : "โหมดทั่วไปจะลบไฟล์ชั่วคราวและ cache เก่าที่ค้างอยู่\n\nจะเก็บไฟล์เกมหลัก, resource ชุดใหญ่, NUI, logs และ CitizenFX.ini ไว้\n\nเหมาะสำหรับอาการโหลดผิดปกติหรือข้อมูลค้าง และโดยทั่วไปไม่ต้องดาวน์โหลด resource ใหม่ทั้งหมด\n\nต้องการดำเนินการต่อหรือไม่?";
            if (CustomMessageBox.Show(message, deep ? "ยืนยันการล้าง Cache แบบลึก" : "ยืนยันการล้าง Cache ทั่วไป", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }

            cacheCleanupInProgress = true;
            if (cacheQuickButton != null) cacheQuickButton.Enabled = false;
            if (cacheDeepButton != null) cacheDeepButton.Enabled = false;
            if (cacheProgressBar != null) cacheProgressBar.Visible = true;
            if (cacheStatusLabel != null) cacheStatusLabel.Text = "กำลังตรวจสอบ FiveM และเตรียมล้าง Cache...";

            System.Threading.ThreadPool.QueueUserWorkItem(state => RunCacheCleanup(deep));
        }

        private void RunCacheCleanup(bool deep)
        {
            int deletedItems = 0;
            int failedItems = 0;
            bool stopped = true;

            try
            {
                List<System.Diagnostics.Process> running = GetRunningFiveMClientProcesses();
                bool hasRunning = running.Count > 0;
                foreach (System.Diagnostics.Process process in running)
                {
                    try { process.Dispose(); } catch { }
                }

                if (hasRunning)
                {
                    UpdateCacheStatus("กำลังปิด FiveM ก่อนล้างไฟล์...");
                    stopped = CloseRunningFiveMClients();
                }

                if (!stopped)
                {
                    FinishCacheCleanup(false, "ยังปิด FiveM ได้ไม่ครบ จึงหยุดการล้าง Cache เพื่อป้องกันไฟล์เสีย");
                    return;
                }

                string dataRoot = GetFiveMDataDirectory();
                if (!IsSafeFiveMDataDirectory(dataRoot))
                {
                    FinishCacheCleanup(false, "ไม่พบโฟลเดอร์ข้อมูล FiveM ที่ปลอดภัยสำหรับการล้าง");
                    return;
                }

                UpdateCacheStatus(deep ? "กำลังล้าง temporary cache และ resource เซิร์ฟเวอร์..." : "กำลังล้าง temporary cache...");

                string cacheRoot = Path.Combine(dataRoot, "cache");
                DeleteDirectoryContents(cacheRoot, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "game", "subprocess" }, ref deletedItems, ref failedItems);
                DeleteDirectoryTree(Path.Combine(dataRoot, "server-cache"), ref deletedItems, ref failedItems);

                if (deep)
                {
                    DeleteDirectoryTree(Path.Combine(dataRoot, "server-cache-priv"), ref deletedItems, ref failedItems);
                    DeleteDirectoryTree(Path.Combine(dataRoot, "nui-storage"), ref deletedItems, ref failedItems);
                }

                string result = failedItems == 0
                    ? "ล้าง Cache เสร็จแล้ว จำนวนรายการที่ลบ: " + deletedItems.ToString()
                    : "ล้าง Cache เสร็จบางส่วน ลบได้ " + deletedItems.ToString() + " รายการ และมีไฟล์ที่ยังใช้งานอยู่ " + failedItems.ToString() + " รายการ";
                FinishCacheCleanup(failedItems == 0, result);
            }
            catch (Exception ex)
            {
                FinishCacheCleanup(false, "ล้าง Cache ไม่สำเร็จ: " + ex.Message);
            }
        }

        private string GetFiveMDataDirectory()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FiveM",
                "FiveM.app",
                "data");
        }

        private bool IsSafeFiveMDataDirectory(string path)
        {
            try
            {
                string expected = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "FiveM",
                    "FiveM.app",
                    "data");
                return string.Equals(Path.GetFullPath(path).TrimEnd('\\'), Path.GetFullPath(expected).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        private void DeleteDirectoryContents(string directory, HashSet<string> preservedDirectories, ref int deletedItems, ref int failedItems)
        {
            if (!Directory.Exists(directory)) return;

            foreach (string file in Directory.GetFiles(directory))
            {
                try { File.Delete(file); deletedItems++; } catch { failedItems++; }
            }

            foreach (string child in Directory.GetDirectories(directory))
            {
                string name = Path.GetFileName(child);
                if (preservedDirectories != null && preservedDirectories.Contains(name)) continue;
                DeleteDirectoryTree(child, ref deletedItems, ref failedItems);
            }
        }

        private void DeleteDirectoryTree(string directory, ref int deletedItems, ref int failedItems)
        {
            if (!Directory.Exists(directory)) return;
            try
            {
                Directory.Delete(directory, true);
                deletedItems++;
            }
            catch { failedItems++; }
        }

        private void UpdateCacheStatus(string text)
        {
            if (!this.IsHandleCreated) return;
            try
            {
                this.BeginInvoke((MethodInvoker)delegate
                {
                    if (cacheStatusLabel != null) cacheStatusLabel.Text = text;
                });
            }
            catch { }
        }

        private void FinishCacheCleanup(bool success, string message)
        {
            if (!this.IsHandleCreated) return;
            try
            {
                this.BeginInvoke((MethodInvoker)delegate
                {
                    cacheCleanupInProgress = false;
                    if (cacheQuickButton != null) cacheQuickButton.Enabled = true;
                    if (cacheDeepButton != null) cacheDeepButton.Enabled = true;
                    if (cacheProgressBar != null) cacheProgressBar.Visible = false;
                    if (cacheStatusLabel != null)
                    {
                        cacheStatusLabel.Text = message;
                        cacheStatusLabel.ForeColor = success ? DesignSystem.Success : DesignSystem.Error;
                    }
                    CustomMessageBox.Show(message, success ? "ล้าง Cache เสร็จแล้ว" : "ล้าง Cache ไม่สำเร็จ", MessageBoxButtons.OK, success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                });
            }
            catch { }
        }

        public void RefreshServerList()
        {
            LayoutServersTab();
            serverListPanel.SuspendLayout();
            serverListPanel.Controls.Clear();

            string filter = searchBox.Text.ToLower().Trim();
            int visibleCount = 0;

            foreach (var server in servers)
            {
                if (!string.IsNullOrEmpty(filter) && !server.Name.ToLower().Contains(filter) && !server.Ip.ToLower().Contains(filter))
                    continue;

                visibleCount++;
                ServerCard card = new ServerCard(server);
                card.Width = GetServerCardWidth();
                card.IsSelected = server.Id == selectedServerId;
                card.IsDragSource = server.Id == activeDragServerId;
                card.ShowPlayerCount = config.ShowPlayerCount;

                // Event bindings
                card.CardClicked += (s, sv) => {
                    if (config.ShowDetailsPanel)
                    {
                        selectedServerId = sv.Id;
                        detailsPanel.ShowServerDetails(sv);
                        ShowDetailsPanel(true);
                        RefreshCardHighlights();
                    }
                    else
                    {
                        ShowDetailsPanel(false);
                    }
                };
                card.JoinClicked += (s, sv) => LaunchFiveM(sv);

                // Drag handles reordering binding
                card.DragStarted += (s, ev) => {
                    reorderDragServerId = server.Id;
                    DataObject data = new DataObject(ServerDragFormat, reorderDragServerId);
                    activeDragServerId = reorderDragServerId;
                    lblStatus.Text = "กำลังจัดลำดับเซิร์ฟเวอร์: ลากวางไปยังพื้นที่เป้าหมาย";
                    RefreshCardHighlights();
                    card.DoDragDrop(data, DragDropEffects.Move);
                    activeDragServerId = "";
                    dropTargetServerId = "";
                    reorderDragServerId = "";
                    RefreshCardHighlights();
                };

                card.DragEnter += (s, ev) => ev.Effect = DragDropEffects.Move;
                card.DragOver += (s, ev) => {
                    Point localPoint = card.PointToClient(new Point(ev.X, ev.Y));
                    bool insertAfter = localPoint.Y > (card.Height / 2);
                    if (dropTargetServerId != server.Id || dropTargetAfter != insertAfter)
                    {
                        dropTargetServerId = server.Id;
                        dropTargetAfter = insertAfter;
                        RefreshCardHighlights();
                    }
                };
                card.DragLeave += (s, ev) => {
                    Point clientMouse = card.PointToClient(Cursor.Position);
                    if (!card.ClientRectangle.Contains(clientMouse))
                    {
                        if (dropTargetServerId == server.Id)
                        {
                            dropTargetServerId = "";
                            RefreshCardHighlights();
                        }
                    }
                };
                card.DragDrop += (s, ev) => {
                    if (ev.Data.GetDataPresent(ServerDragFormat))
                    {
                        string srcId = ev.Data.GetData(ServerDragFormat) as string;
                        Point localPoint = card.PointToClient(new Point(ev.X, ev.Y));
                        bool insertAfter = localPoint.Y > (card.Height / 2);
                        ReorderServer(srcId, server.Id, insertAfter);
                    }
                };

                serverListPanel.Controls.Add(card);
                AttachServerScrollWheel(card);
            }

            if (visibleCount == 0)
            {
                serverListPanel.Controls.Add(CreateEmptyStatePanel());
            }

            serverListPanel.ResumeLayout();
            ApplyServerCardWidths();
        }

        private void AttachServerScrollWheel(Control control)
        {
            if (control == null) return;
            control.MouseWheel += (s, e) => ScrollServerList(-e.Delta / 2);
            foreach (Control child in control.Controls)
            {
                AttachServerScrollWheel(child);
            }
        }

        private void LayoutServersTab()
        {
            if (pnlServersTab == null || controlBar == null || btnAddServer == null ||
                serverListPanel == null || serverListViewport == null || serverScrollBar == null) return;

            int panelWidth = Math.Max(360, pnlServersTab.ClientSize.Width);
            int panelHeight = Math.Max(360, pnlServersTab.ClientSize.Height);
            int outer = 10;
            int top = 20;
            int buttonWidth = 164;
            int gap = 10;
            int searchWidth = Math.Max(260, panelWidth - (outer * 2) - buttonWidth - gap);

            controlBar.Location = new Point(outer, top);
            controlBar.Size = new Size(searchWidth, 48);

            if (searchBox != null)
            {
                searchBox.Location = new Point(40, 16);
                searchBox.Size = new Size(Math.Max(140, controlBar.Width - 58), 20);
            }
            if (searchPlaceholder != null)
            {
                searchPlaceholder.Location = new Point(40, 16);
                searchPlaceholder.Size = new Size(Math.Max(140, controlBar.Width - 58), 20);
            }

            btnAddServer.Location = new Point(controlBar.Right + gap, top);
            btnAddServer.Size = new Size(buttonWidth, 48);

            int listTop = 80;
            int statusReserve = 42;
            int scrollbarWidth = 14;
            int listWidth = Math.Max(280, panelWidth - outer * 2 - scrollbarWidth - 8);
            int listHeight = Math.Max(180, panelHeight - listTop - statusReserve);
            serverListViewport.Location = new Point(outer, listTop);
            serverListViewport.Size = new Size(listWidth, listHeight);
            serverListPanel.Location = new Point(0, -serverScrollOffset);
            serverListPanel.Width = serverListViewport.ClientSize.Width;
            serverScrollBar.Location = new Point(serverListViewport.Right + 6, listTop + 2);
            serverScrollBar.Size = new Size(scrollbarWidth, Math.Max(120, listHeight - 4));
            serverScrollBar.ViewportSize = listHeight;

            if (lblStatus != null)
            {
                lblStatus.Location = new Point(outer, panelHeight - 28);
                lblStatus.Size = new Size(Math.Max(280, panelWidth - outer * 2), 20);
            }

            controlBar.Invalidate();
            btnAddServer.Invalidate();
            ApplyServerCardWidths();
            UpdateServerScrollMetrics();
        }

        private int GetServerCardWidth()
        {
            if (serverListViewport == null) return 570;
            return Math.Max(420, serverListViewport.ClientSize.Width - 4);
        }

        private void ApplyServerCardWidths()
        {
            if (serverListPanel == null) return;
            int width = GetServerCardWidth();
            foreach (Control ctrl in serverListPanel.Controls)
            {
                ServerCard card = ctrl as ServerCard;
                if (card != null && card.Width != width)
                {
                    card.Width = width;
                }
            }
            serverListPanel.PerformLayout();
            UpdateServerScrollMetrics();
        }

        private void ScrollServerList(int delta)
        {
            if (serverScrollBar == null || delta == 0) return;
            serverScrollBar.Value += delta;
        }

        private void UpdateServerScrollMetrics()
        {
            if (serverListPanel == null || serverListViewport == null || serverScrollBar == null) return;

            int contentHeight = 0;
            foreach (Control control in serverListPanel.Controls)
            {
                contentHeight = Math.Max(contentHeight, control.Bottom + control.Margin.Bottom);
            }

            int viewportHeight = Math.Max(1, serverListViewport.ClientSize.Height);
            serverListPanel.Height = Math.Max(viewportHeight, contentHeight);
            serverScrollBar.ViewportSize = viewportHeight;
            serverScrollBar.Maximum = Math.Max(0, contentHeight - viewportHeight);
            if (serverScrollOffset > serverScrollBar.Maximum) serverScrollOffset = serverScrollBar.Maximum;
            serverScrollBar.Value = serverScrollOffset;
            ApplyServerScrollOffset();
        }

        private void ApplyServerScrollOffset()
        {
            if (serverListPanel == null || serverScrollBar == null) return;
            serverScrollOffset = serverScrollBar.Value;
            serverListPanel.Location = new Point(0, -serverScrollOffset);
            serverListPanel.Invalidate();
        }

        private Panel CreateEmptyStatePanel()
        {
            Panel panel = new Panel();
            panel.Size = new Size(serverListPanel.Width - 25, 220);
            panel.BackColor = Color.Transparent;
            panel.Paint += (s, e) => {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                int circleX = (panel.Width - 64) / 2;
                using (SolidBrush brush = new SolidBrush(DesignSystem.Surface))
                {
                    e.Graphics.FillEllipse(brush, circleX, 20, 64, 64);
                }
                TextRenderer.DrawText(
                    e.Graphics,
                    DesignSystem.IconSearch,
                    DesignSystem.FontIconM,
                    new Rectangle(circleX, 20, 64, 64),
                    DesignSystem.Secondary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                using (SolidBrush titleBrush = new SolidBrush(DesignSystem.Text))
                using (SolidBrush subBrush = new SolidBrush(DesignSystem.TextMuted))
                {
                    bool hasServers = servers != null && servers.Count > 0;
                    string title = hasServers ? "ไม่พบเซิร์ฟเวอร์ในรายการค้นหา" : "ยังไม่มีเซิร์ฟเวอร์";
                    string subtitle = hasServers
                        ? "ลองเปลี่ยนคีย์เวิร์ด หรือล้างตัวอักษรค้นหาแล้วลองอีกครั้ง"
                        : "กด ADD SERVER เพื่อเพิ่ม IP หรือ Join Code ของเซิร์ฟเวอร์ที่คุณเล่น";
                    SizeF tSize = e.Graphics.MeasureString(title, DesignSystem.FontSubtitle);
                    e.Graphics.DrawString(title, DesignSystem.FontSubtitle, titleBrush, (panel.Width - tSize.Width) / 2, 104);
                    SizeF sSize = e.Graphics.MeasureString(subtitle, DesignSystem.FontBody);
                    e.Graphics.DrawString(subtitle, DesignSystem.FontBody, subBrush, (panel.Width - sSize.Width) / 2, 136);
                }
            };
            return panel;
        }

        private void RefreshCardHighlights()
        {
            foreach (Control ctrl in serverListPanel.Controls)
            {
                ServerCard card = ctrl as ServerCard;
                if (card != null)
                {
                    card.IsSelected = card.ServerData.Id == selectedServerId;
                    card.IsDragSource = card.ServerData.Id == activeDragServerId;
                    card.Invalidate();
                }
            }
        }

        private void ShowDetailsPanel(bool show)
        {
            if (show && config != null && !config.ShowDetailsPanel)
            {
                show = false;
            }

            if (show)
            {
                detailsPanel.Visible = true;
                mainGrid.ColumnStyles[2].Width = 280f;
            }
            else
            {
                detailsPanel.Visible = false;
                mainGrid.ColumnStyles[2].Width = 0f;
                selectedServerId = "";
                RefreshCardHighlights();
            }
            mainGrid.PerformLayout(); // Force layout recalculation to prevent overlaps
            LayoutServersTab();
            ApplyServerCardWidths();
        }

        private void ReorderServer(string sourceId, string targetId, bool insertAfter)
        {
            if (string.IsNullOrEmpty(sourceId) || string.IsNullOrEmpty(targetId) || sourceId == targetId) return;
            Server src = servers.Find(s => s.Id == sourceId);
            Server dst = servers.Find(s => s.Id == targetId);
            if (src != null && dst != null)
            {
                servers.Remove(src);
                int dstIdx = servers.IndexOf(dst);
                if (insertAfter) dstIdx++;
                servers.Insert(Math.Max(0, Math.Min(servers.Count, dstIdx)), src);
                SaveServers();
                RefreshServerList();
            }
        }

        private void StartPlayerRefreshTimer()
        {
            playerRefreshTimer = new System.Threading.Timer(state => {
                if (!config.ShowPlayerCount) return;
                if (this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate {
                        // Query stats for all loaded servers in the background
                        foreach (var sv in servers)
                        {
                            QueryServerStatsAsync(sv);
                        }
                    });
                }
            }, null, 1000, config.PlayerRefreshSeconds * 1000);
        }

        public void QueryServerStatsAsync(Server server)
        {
            if (server == null || server.IsQuerying) return;
            string targetId = server.Id;
            server.IsQuerying = true;
            RefreshServerStatsPresentation(targetId, server);

            System.Threading.ThreadPool.QueueUserWorkItem(state =>
            {
                int clients = -1;
                int maxClients = -1;
                long pingMs = -1;

                try
                {
                    string clean;
                    bool isJoinCode;
                    string validationError;
                    if (TryNormalizeAddress(server.Ip, out clean, out isJoinCode, out validationError))
                    {
                        bool isWebAddress = IsWebAddress(server.Ip);
                        if (isWebAddress)
                        {
                            try
                            {
                                string dynamicJson = DownloadStringLimited(BuildWebEndpoint(server.Ip, "dynamic.json"), 128 * 1024);
                                clients = GetJsonInt(dynamicJson, "clients", -1);
                                maxClients = GetJsonInt(dynamicJson, "sv_maxclients", -1);
                            }
                            catch { }

                            // Fall back to the Cfx listing only when the web endpoint is unavailable.
                            if (clients < 0 && isJoinCode)
                            {
                                try
                                {
                                    string json = DownloadStringLimited("https://servers-frontend.fivem.net/api/servers/single/" + clean, 256 * 1024);
                                    clients = GetJsonInt(json, "clients", -1);
                                    maxClients = GetJsonInt(json, "sv_maxclients", -1);
                                }
                                catch { }
                            }
                        }
                        else if (isJoinCode)
                        {
                            string json = DownloadStringLimited("https://servers-frontend.fivem.net/api/servers/single/" + clean, 256 * 1024);
                            clients = GetJsonInt(json, "clients", -1);
                            maxClients = GetJsonInt(json, "sv_maxclients", -1);
                        }
                        else if (!isWebAddress)
                        {
                            string host = clean;
                            if (!host.Contains(":")) host += ":30120";
                            try
                            {
                                string dynamicJson = DownloadStringLimited("http://" + host + "/dynamic.json", 128 * 1024);
                                clients = GetJsonInt(dynamicJson, "clients", -1);
                                maxClients = GetJsonInt(dynamicJson, "sv_maxclients", -1);
                            }
                            catch { }
                        }
                    }

                    // 2. Measure ping (TCP handshake)
                    if (!string.IsNullOrEmpty(clean) && !IsWebAddress(server.Ip))
                    {
                        string host = clean;
                        if (!host.Contains(":")) host += ":30120";
                        string[] parts = host.Split(':');
                        string ipPart = parts[0];
                        int portPart = 30120;
                        if (parts.Length > 1) int.TryParse(parts[1], out portPart);

                        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
                        using (var tcp = new System.Net.Sockets.TcpClient())
                        {
                            var ar = tcp.BeginConnect(ipPart, portPart, null, null);
                            if (ar.AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(1.5)))
                            {
                                tcp.EndConnect(ar);
                                stopwatch.Stop();
                                pingMs = stopwatch.ElapsedMilliseconds;
                            }
                        }
                    }
                }
                catch { }

                // Update server stats cache and trigger paint safely on UI thread
                if (this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        server.IsQuerying = false;
                        if (clients >= 0)
                        {
                            server.IsOnline = true;
                            server.Clients = clients;
                            server.MaxClients = maxClients > 0 ? maxClients : -1;
                            server.Ping = (int)pingMs;
                        }
                        else
                        {
                            server.IsOnline = false;
                            server.Clients = -1;
                            server.MaxClients = -1;
                            server.Ping = -1;
                        }

                        RefreshServerStatsPresentation(targetId, server);
                    });
                }
                else
                {
                    server.IsQuerying = false;
                }
            });
        }

        private void RefreshServerStatsPresentation(string targetId, Server server)
        {
            if (string.IsNullOrEmpty(targetId) || !this.IsHandleCreated) return;

            if (this.InvokeRequired)
            {
                try
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        RefreshServerStatsPresentation(targetId, server);
                    });
                }
                catch { }
                return;
            }

            if (serverListPanel != null)
            {
                foreach (Control ctrl in serverListPanel.Controls)
                {
                    ServerCard card = ctrl as ServerCard;
                    if (card != null && card.ServerData.Id == targetId)
                    {
                        card.Invalidate();
                        break;
                    }
                }
            }

            if (selectedServerId == targetId && detailsPanel != null && detailsPanel.Visible)
            {
                detailsPanel.ShowServerDetails(server);
            }
        }

        private void LaunchFiveM(Server server)
        {
            if (server == null) return;

            if (System.Threading.Interlocked.CompareExchange(ref fiveMUpdateRecoveryInProgress, 0, 0) != 0)
            {
                SetLauncherStatus("กำลังจัดการอัปเดท FiveM อัตโนมัติอยู่ กรุณารอสักครู่");
                return;
            }

            if (System.Threading.Interlocked.CompareExchange(ref joinInProgress, 1, 0) != 0)
            {
                SetLauncherStatus("กำลังดำเนินการ Join อยู่ กรุณารอให้คำสั่งเดิมเสร็จก่อน");
                return;
            }

            int joinSequence = System.Threading.Interlocked.Increment(ref fiveMJoinSequence);

            string clean;
            bool isJoinCode;
            string error;
            if (!TryNormalizeAddress(server.Ip, out clean, out isJoinCode, out error))
            {
                System.Threading.Interlocked.Exchange(ref joinInProgress, 0);
                CustomMessageBox.Show(error ?? "IP SERVER ไม่ถูกต้อง", "ไม่สามารถ Join ได้", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // Keep the original web-connect address for FiveM. The resolver is only
            // for metadata; replacing it with a join code can trigger adhesive.dll
            // launch failures on current FiveM builds.
            string connectTarget = IsWebAddress(server.Ip) ? server.Ip : clean;

            bool closeFiveMFirst = false;
            List<System.Diagnostics.Process> runningFiveM = GetRunningFiveMClientProcesses();
            int runningFiveMCount = runningFiveM.Count;
            foreach (System.Diagnostics.Process process in runningFiveM)
            {
                process.Dispose();
            }
            if (runningFiveMCount > 0)
            {
                DialogResult choice = CustomMessageBox.Show(
                    "พบว่า FiveM กำลังเปิดอยู่\n\nถ้าเซิร์ฟนี้ใช้ Build/Pure ต่างจากเกมที่เปิดอยู่ การปิด FiveM ก่อน Join จะช่วยลดโอกาสต้องรีเกมอีกรอบ\n\nใช่ = ปิด FiveM แล้ว Join\nไม่ใช่ = Join เลยโดยไม่ปิด\nยกเลิก = ไม่ทำอะไร",
                    "FiveM กำลังทำงานอยู่",
                    MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Warning);

                if (choice == DialogResult.Cancel)
                {
                    System.Threading.Interlocked.Exchange(ref joinInProgress, 0);
                    return;
                }
                closeFiveMFirst = choice == DialogResult.Yes;
            }
            bool connectExistingFiveM = runningFiveMCount > 0 && !closeFiveMFirst;

            bool queued = System.Threading.ThreadPool.QueueUserWorkItem(state => {
                try
                {
                    if (closeFiveMFirst)
                    {
                        SetLauncherStatus("กำลังปิด FiveM เดิมก่อน Join...");
                        if (!CloseRunningFiveMClients())
                        {
                            ShowFiveMCloseFailedMessage();
                            return;
                        }
                    }

                    if (config.OptimizeGraphics) ApplyFiveMGraphicsOptimization(true);
                    // Reuse known Build/Pure values on repeat joins. Metadata repair
                    // already runs in the background, and a network round-trip here
                    // only makes every Join feel slower.
                    // Web-connect endpoints can change Build/Pure/Pool values without
                    // changing the saved URL. Refresh them before Join so stale pool
                    // values cannot force FiveM into a second internal restart.
                    bool isWebServer = IsWebAddress(server.Ip);
                    bool launchSettingsKnown = !isWebServer && HasCachedServerLaunchSettings(server);
                    if (isWebServer || !launchSettingsKnown)
                    {
                        launchSettingsKnown = RefreshFiveMServerLaunchSettingsFromApi(server, clean, isJoinCode);
                    }
                    ApplyFiveMServerLaunchSettings(server, launchSettingsKnown);
                    string poolSizeBaseline = ReadFiveMPoolSizesIncrease();

                    if (connectExistingFiveM)
                    {
                        // A process detected immediately after the user exits FiveM can
                        // still be in its shutdown phase. Do not send a protocol URI into
                        // that half-closed process; wait briefly and launch a clean client
                        // if it actually disappears. This prevents the duplicate-process
                        // error seen when Join is clicked right after leaving FiveM.
                        SetLauncherStatus("กำลังตรวจสอบว่า FiveM เดิมปิดเสร็จหรือยัง...");
                        if (WaitForFiveMProcessesToExit(2500))
                        {
                            SetLauncherStatus("FiveM เดิมปิดแล้ว กำลังเปิดใหม่เพื่อ Join...");
                            if (!TryLaunchFiveMWithServerMode(server, connectTarget, poolSizeBaseline, true, joinSequence))
                            {
                                OpenFiveMConnectProtocol(connectTarget);
                                StartFiveMServerSettingsLearning(server, poolSizeBaseline);
                                SetLauncherStatus("ส่งคำสั่ง Join ไปยัง FiveM แล้ว");
                            }
                        }
                        else if (WaitForFiveMProtocolReady(DateTime.UtcNow.AddSeconds(-60), 60000))
                        {
                            // One protocol dispatch is enough. Retrying by launching
                            // the URI again can create a second FiveM client while
                            // the first one is still becoming the master process.
                            OpenFiveMConnectProtocol(connectTarget);
                            StartFiveMServerSettingsLearning(server, poolSizeBaseline);
                            SetLauncherStatus("ส่งคำสั่ง Join ไปยัง FiveM แล้ว");
                        }
                        else
                        {
                            ShowFiveMNotReadyMessage();
                        }
                    }
                    else if (!TryLaunchFiveMWithServerMode(server, connectTarget, poolSizeBaseline, true, joinSequence))
                    {
                        OpenFiveMConnectProtocol(connectTarget);
                        StartFiveMServerSettingsLearning(server, poolSizeBaseline);
                        SetLauncherStatus("ส่งคำสั่ง Join ไปยัง FiveM แล้ว");
                    }
                }
                catch (Exception ex)
                {
                    this.BeginInvoke((MethodInvoker)delegate {
                        CustomMessageBox.Show("ไม่สามารถเปิดเกมได้: " + ex.Message, "เกิดข้อผิดพลาด", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    });
                }
                finally
                {
                    System.Threading.Interlocked.Exchange(ref joinInProgress, 0);
                }
            });

            if (!queued)
            {
                System.Threading.Interlocked.Exchange(ref joinInProgress, 0);
                SetLauncherStatus("ไม่สามารถเริ่มงาน Join ได้ กรุณาลองใหม่");
            }
        }

        private void ConfirmAndCloseAllFiveM()
        {
            if (System.Threading.Interlocked.CompareExchange(ref joinInProgress, 0, 0) != 0 ||
                System.Threading.Interlocked.CompareExchange(ref fiveMUpdateRecoveryInProgress, 0, 0) != 0)
            {
                CustomMessageBox.Show(
                    "ขณะนี้กำลังดำเนินการเข้าเซิร์ฟเวอร์หรืออัปเดท FiveM อยู่ กรุณารอให้เสร็จก่อน",
                    "ยังไม่สามารถปิด FiveM ได้",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            List<System.Diagnostics.Process> running = GetRunningFiveMClientProcesses();
            int processCount = running.Count;
            foreach (System.Diagnostics.Process process in running)
            {
                try { process.Dispose(); } catch { }
            }

            if (processCount == 0)
            {
                CustomMessageBox.Show(
                    "ไม่พบ FiveM ที่กำลังทำงานอยู่",
                    "FiveM ไม่ได้เปิดอยู่",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            DialogResult choice = CustomMessageBox.Show(
                "พบ FiveM ที่กำลังทำงานอยู่ " + processCount.ToString() + " process\n\nต้องการปิด FiveM ทั้งหมดจริงหรือไม่?",
                "ยืนยันการปิด FiveM",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (choice != DialogResult.Yes) return;

            if (System.Threading.Interlocked.CompareExchange(ref joinInProgress, 1, 0) != 0)
            {
                SetLauncherStatus("มีคำสั่ง Join อื่นกำลังทำงานอยู่");
                return;
            }

            bool queued = System.Threading.ThreadPool.QueueUserWorkItem(state =>
            {
                bool closed = false;
                try
                {
                    SetLauncherStatus("กำลังปิด FiveM ทั้งหมด...");
                    closed = CloseRunningFiveMClients();
                }
                finally
                {
                    System.Threading.Interlocked.Exchange(ref joinInProgress, 0);
                    try
                    {
                        if (this.IsHandleCreated && !this.IsDisposed)
                        {
                            this.BeginInvoke((MethodInvoker)delegate
                            {
                                if (closed)
                                {
                                    SetLauncherStatus("ปิด FiveM ทั้งหมดแล้ว");
                                    CustomMessageBox.Show("ปิด FiveM ทั้งหมดเรียบร้อยแล้ว", "ปิด FiveM สำเร็จ", MessageBoxButtons.OK, MessageBoxIcon.Information);
                                }
                                else
                                {
                                    SetLauncherStatus("ยังปิด FiveM ได้ไม่ครบ");
                                    ShowFiveMCloseFailedMessage();
                                }
                            });
                        }
                    }
                    catch { }
                }
            });

            if (!queued)
            {
                System.Threading.Interlocked.Exchange(ref joinInProgress, 0);
                SetLauncherStatus("ไม่สามารถเริ่มการปิด FiveM ได้ กรุณาลองใหม่");
            }
        }

        private List<System.Diagnostics.Process> GetRunningFiveMClientProcesses()
        {
            List<System.Diagnostics.Process> result = new List<System.Diagnostics.Process>();
            string fiveMDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FiveM");
            string fiveMDirFull;
            try
            {
                fiveMDirFull = Path.GetFullPath(fiveMDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            }
            catch
            {
                return result;
            }

            foreach (System.Diagnostics.Process process in System.Diagnostics.Process.GetProcesses())
            {
                try
                {
                    string processName = process.ProcessName;
                    bool nameLooksLikeFiveM = IsFiveMProcessName(processName);

                    string processPath = "";
                    bool pathVerified = false;
                    try
                    {
                        processPath = process.MainModule.FileName;
                        pathVerified = !string.IsNullOrEmpty(processPath);
                    }
                    catch { }

                    if (pathVerified)
                    {
                        string processPathFull = Path.GetFullPath(processPath);
                        if (processPathFull.StartsWith(fiveMDirFull, StringComparison.OrdinalIgnoreCase))
                        {
                            // The install directory is the stable identity. FiveM has changed
                            // child process names across updates, so do not rely on the name alone.
                            result.Add(process);
                        }
                        else
                        {
                            process.Dispose();
                        }
                    }
                    else if (nameLooksLikeFiveM)
                    {
                        // MainModule can be inaccessible for an elevated process. The
                        // process name is already restricted to FiveM's own names.
                        result.Add(process);
                    }
                    else
                    {
                        process.Dispose();
                    }
                }
                catch
                {
                    process.Dispose();
                }
            }

            return result;
        }

        private bool IsFiveMProcessName(string processName)
        {
            if (string.IsNullOrWhiteSpace(processName)) return false;
            return string.Equals(processName, "FiveM", StringComparison.OrdinalIgnoreCase) ||
                processName.StartsWith("FiveM_", StringComparison.OrdinalIgnoreCase) ||
                processName.StartsWith("CitizenFX", StringComparison.OrdinalIgnoreCase);
        }

        private bool CloseRunningFiveMClients()
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(20);
            while (DateTime.UtcNow < deadline)
            {
                List<System.Diagnostics.Process> processes = GetRunningFiveMClientProcesses();
                if (processes.Count == 0) return true;

                foreach (System.Diagnostics.Process process in processes)
                {
                    try
                    {
                        if (!process.HasExited && process.MainWindowHandle != IntPtr.Zero)
                        {
                            process.CloseMainWindow();
                        }
                    }
                    catch { }
                    finally { process.Dispose(); }
                }

                System.Threading.Thread.Sleep(1200);

                processes = GetRunningFiveMClientProcesses();
                foreach (System.Diagnostics.Process process in processes)
                {
                    try
                    {
                        if (!process.HasExited)
                        {
                            KillProcessTree(process.Id);
                        }
                    }
                    catch { }
                    finally
                    {
                        process.Dispose();
                    }
                }

                if (WaitForFiveMProcessesToExit(5000)) return true;
            }

            return WaitForFiveMProcessesToExit(1000);
        }

        private bool WaitForFiveMProcessesToExit(int timeoutMs)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(Math.Max(0, timeoutMs));
            int consecutiveEmptySnapshots = 0;
            while (DateTime.UtcNow <= deadline)
            {
                List<System.Diagnostics.Process> processes = GetRunningFiveMClientProcesses();
                int count = processes.Count;
                foreach (System.Diagnostics.Process process in processes)
                {
                    try { process.Dispose(); } catch { }
                }

                if (count == 0)
                {
                    consecutiveEmptySnapshots++;
                    if (consecutiveEmptySnapshots >= 2) return true;
                }
                else
                {
                    consecutiveEmptySnapshots = 0;
                }

                System.Threading.Thread.Sleep(200);
            }

            return false;
        }

        private void KillProcessTree(int processId)
        {
            if (processId <= 0) return;
            System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo();
            psi.FileName = Path.Combine(Environment.SystemDirectory, "taskkill.exe");
            psi.Arguments = "/PID " + processId.ToString() + " /T /F";
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden;

            try
            {
                using (System.Diagnostics.Process killer = System.Diagnostics.Process.Start(psi))
                {
                    if (killer != null) killer.WaitForExit(5000);
                }
            }
            catch { }
        }

        private void ShowFiveMCloseFailedMessage()
        {
            if (!this.IsHandleCreated) return;
            this.BeginInvoke((MethodInvoker)delegate
            {
                CustomMessageBox.Show(
                    "ยังปิด FiveM ได้ไม่ครบ จึงยังไม่เปิด server ใหม่\n\nกรุณาปิด FiveM และ Rockstar Games Launcher ที่ค้างอยู่ แล้วลอง Join อีกครั้ง",
                    "ปิด FiveM ไม่สำเร็จ",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            });
        }

        private bool TryLaunchFiveMWithServerMode(Server server, string connectTarget, string poolSizeBaseline, bool allowAutoUpdateRecovery, int joinSequence)
        {
            if (server == null || string.IsNullOrWhiteSpace(connectTarget)) return false;

            string build = NormalizeBuildArgument(server.Build);
            string pure = NormalizePureArgument(server.PureMode);

            string exePath = FindFiveMExecutable();
            if (string.IsNullOrEmpty(exePath)) return false;

            StringBuilder args = new StringBuilder();
            if (build.Length > 0) args.Append("-b").Append(build).Append(' ');
            if (pure.Length > 0) args.Append("-pure_").Append(pure);

            // Validate the target before starting FiveM, but do not pass -switchcl
            // from outside. FiveM creates its internal switch event after the
            // master process is ready; starting with a plain external -switchcl
            // can produce an invalid client-version ticket.
            if (BuildFiveMConnectUri(connectTarget).Length == 0) return false;

            System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo();
            psi.FileName = exePath;
            psi.Arguments = args.ToString();
            psi.WorkingDirectory = Path.GetDirectoryName(exePath);
            psi.UseShellExecute = false;

            DateTime launchStartedUtc = DateTime.UtcNow.AddSeconds(-3);
            SetLauncherStatus("กำลังเปิด FiveM ด้วย Build/Pure ที่ตั้งไว้...");
            System.Diagnostics.Process.Start(psi);

            SetLauncherStatus("กำลังรอ FiveM master process ให้พร้อม...");
            if (WaitForFiveMProtocolReady(launchStartedUtc, 180000))
            {
                // Dispatch the protocol once, after FiveM owns the master
                // process. Build/Pure remain on the initial process command.
                OpenFiveMConnectProtocol(connectTarget);
                StartFiveMServerSettingsLearning(server, poolSizeBaseline);
                StartFiveMClientVersionMonitor(server, connectTarget, launchStartedUtc, allowAutoUpdateRecovery, joinSequence);
                SetLauncherStatus("ส่งคำสั่ง Join ไปยัง FiveM แล้ว");
            }
            else
            {
                ShowFiveMNotReadyMessage();
            }

            return true;
        }

        private void StartFiveMClientVersionMonitor(Server server, string connectTarget, DateTime startedUtc, bool allowAutoUpdateRecovery, int joinSequence)
        {
            if (!allowAutoUpdateRecovery || server == null || string.IsNullOrWhiteSpace(connectTarget)) return;

            string logsDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FiveM",
                "FiveM.app",
                "logs");

            System.Threading.ThreadPool.QueueUserWorkItem(state =>
            {
                DateTime deadline = DateTime.UtcNow.AddSeconds(90);
                while (DateTime.UtcNow < deadline)
                {
                    string logPath = GetLatestCitizenFxLog(logsDir, startedUtc.AddSeconds(-2));
                    if (!string.IsNullOrEmpty(logPath))
                    {
                        string tail = ReadLogTail(logPath, 262144);
                        if (IsFiveMClientVersionError(tail))
                        {
                            if (System.Threading.Interlocked.CompareExchange(ref fiveMUpdateRecoveryInProgress, 1, 0) == 0)
                            {
                                try
                                {
                                    if (System.Threading.Interlocked.CompareExchange(ref fiveMJoinSequence, 0, 0) == joinSequence)
                                    {
                                        AutoUpdateFiveMAndRetry(server, connectTarget, joinSequence);
                                    }
                                }
                                catch (Exception ex)
                                {
                                    ShowFiveMAutoUpdateFailedMessage("เกิดข้อผิดพลาดระหว่างจัดการอัปเดท FiveM: " + ex.Message);
                                }
                                finally
                                {
                                    System.Threading.Interlocked.Exchange(ref fiveMUpdateRecoveryInProgress, 0);
                                }
                            }
                            return;
                        }

                        if (tail.IndexOf("Network connected, triggering initial game load", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return;
                        }
                    }

                    System.Threading.Thread.Sleep(500);
                }
            });
        }

        private bool IsFiveMClientVersionError(string logText)
        {
            if (string.IsNullOrWhiteSpace(logText)) return false;
            return logText.IndexOf("invalid FiveM client version", StringComparison.OrdinalIgnoreCase) >= 0 ||
                (logText.IndexOf("Authentication failure", StringComparison.OrdinalIgnoreCase) >= 0 &&
                 logText.IndexOf("ticket request", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private void AutoUpdateFiveMAndRetry(Server server, string connectTarget, int joinSequence)
        {
            if (System.Threading.Interlocked.CompareExchange(ref fiveMJoinSequence, 0, 0) != joinSequence) return;

            SetLauncherStatus("กำลังอัปเดท FiveM อัตโนมัติ...");

            if (!CloseRunningFiveMClients())
            {
                ShowFiveMAutoUpdateFailedMessage("ยังปิด FiveM เดิมได้ไม่ครบ");
                return;
            }

            if (!RunFiveMNormalUpdatePass())
            {
                ShowFiveMAutoUpdateFailedMessage("FiveM ไม่สามารถตรวจสอบหรืออัปเดทตัวเองได้");
                return;
            }

            bool launchSettingsKnown = HasCachedServerLaunchSettings(server);
            ApplyFiveMServerLaunchSettings(server, launchSettingsKnown);
            string poolSizeBaseline = ReadFiveMPoolSizesIncrease();

            SetLauncherStatus("อัปเดท FiveM แล้ว กำลังเข้าเซิร์ฟเวอร์...");
            if (!TryLaunchFiveMWithServerMode(server, connectTarget, poolSizeBaseline, false, joinSequence))
            {
                OpenFiveMConnectProtocol(connectTarget);
                StartFiveMServerSettingsLearning(server, poolSizeBaseline);
                SetLauncherStatus("ส่งคำสั่ง Join ไปยัง FiveM แล้ว");
            }
        }

        private bool RunFiveMNormalUpdatePass()
        {
            string exePath = FindFiveMExecutable();
            if (string.IsNullOrWhiteSpace(exePath)) return false;

            DateTime startedUtc = DateTime.UtcNow;
            System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo();
            psi.FileName = exePath;
            psi.Arguments = "";
            psi.WorkingDirectory = Path.GetDirectoryName(exePath);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = false;

            try
            {
                System.Diagnostics.Process.Start(psi);
            }
            catch
            {
                return false;
            }

            if (!WaitForFiveMNormalBootstrapReady(startedUtc, 180000)) return false;

            // The normal process has already passed FiveM's own bootstrap/update
            // phase. Close that temporary session so the server-specific Build/Pure
            // arguments can be applied on the real Join launch.
            return CloseRunningFiveMClients();
        }

        private bool WaitForFiveMNormalBootstrapReady(DateTime startedUtc, int timeoutMs)
        {
            string logsDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FiveM",
                "FiveM.app",
                "logs");
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);

            while (DateTime.UtcNow < deadline)
            {
                string logPath = GetLatestCitizenFxLog(logsDir, startedUtc.AddSeconds(-2));
                if (!string.IsNullOrEmpty(logPath))
                {
                    string tail = ReadLogTail(logPath, 131072);
                    if (tail.IndexOf("This application should be launched directly", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        tail.IndexOf("An error occurred while checking the bootstrapper version", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return false;
                    }

                    // A normal FiveM launch reaches hello only after its bootstrap
                    // updater has completed. A switchcl launch is intentionally
                    // excluded because FiveM skips the update check in that mode.
                    if (tail.IndexOf("hello from", StringComparison.OrdinalIgnoreCase) >= 0 &&
                        tail.IndexOf("-switchcl", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        return true;
                    }
                }

                System.Threading.Thread.Sleep(500);
            }

            return false;
        }

        private void ShowFiveMAutoUpdateFailedMessage(string reason)
        {
            SetLauncherStatus("ไม่สามารถอัปเดท FiveM อัตโนมัติได้");
            try
            {
                if (!this.IsHandleCreated) return;
                this.BeginInvoke((MethodInvoker)delegate
                {
                    CustomMessageBox.Show(
                        reason + "\n\nกรุณาเปิด FiveM หลัก 1 ครั้งเพื่อให้อัปเดทเสร็จ แล้วลอง Join ใหม่อีกครั้ง",
                        "อัปเดท FiveM ไม่สำเร็จ",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                });
            }
            catch { }
        }

        private void OpenFiveMConnectProtocol(string clean)
        {
            string uri = BuildFiveMConnectUri(clean);
            if (uri.Length == 0) throw new InvalidOperationException("ที่อยู่เซิร์ฟเวอร์ไม่ถูกต้อง");

            System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo();
            psi.FileName = uri;
            psi.UseShellExecute = true;
            System.Diagnostics.Process.Start(psi);
        }

        private string BuildFiveMConnectUri(string connectTarget)
        {
            string target = (connectTarget ?? "").Trim();
            if (target.Length == 0) return "";

            if (IsWebAddress(target))
            {
                target = NormalizeWebJoinTarget(target);
            }
            else if (IsJoinCodeText(target))
            {
                target = "cfx.re/join/" + target.ToLowerInvariant();
            }
            else if (!target.Contains(":"))
            {
                target += ":30120";
            }

            return "fivem://connect/" + target;
        }

        private bool IsJoinCodeText(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            string text = value.Trim();
            return Regex.IsMatch(text, @"^[a-z0-9]{3,12}$", RegexOptions.IgnoreCase) &&
                !text.Contains(".") &&
                !text.Contains(":");
        }

        private bool IsWebAddress(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            string target = value.Trim();
            return target.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                target.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                (target.Contains("/") && target.Contains("."));
        }

        private string NormalizeWebJoinTarget(string target)
        {
            string url = (target ?? "").Trim();
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                url = "https://" + url;
            }

            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new InvalidOperationException("Web connect URL ไม่ถูกต้อง");
            }

            return uri.AbsoluteUri;
        }

        private string BuildWebEndpoint(string target, string endpoint)
        {
            Uri baseUri;
            if (!Uri.TryCreate(NormalizeWebJoinTarget(target), UriKind.Absolute, out baseUri))
            {
                throw new InvalidOperationException("Web connect URL ไม่ถูกต้อง");
            }

            string cleanEndpoint = (endpoint ?? "").Trim().TrimStart('/');
            if (cleanEndpoint.Length == 0) throw new InvalidOperationException("Web endpoint ไม่ถูกต้อง");

            UriBuilder builder = new UriBuilder(baseUri);
            builder.Path = baseUri.AbsolutePath.TrimEnd('/') + "/" + cleanEndpoint;
            builder.Query = "";
            builder.Fragment = "";
            return builder.Uri.AbsoluteUri;
        }

        private bool WaitForFiveMProtocolReady(DateTime startedUtc, int timeoutMs)
        {
            string logsDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FiveM",
                "FiveM.app",
                "logs");
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);

            while (DateTime.UtcNow < deadline)
            {
                string logPath = GetLatestCitizenFxLog(logsDir, startedUtc);
                if (!string.IsNullOrEmpty(logPath))
                {
                    string tail = ReadLogTail(logPath, 65536);
                    if (tail.IndexOf("This application should be launched directly", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        tail.IndexOf("Failed to send LinkProtocolIPC message", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return false;
                    }

                    bool hasGameProcessLog = tail.IndexOf("GTAProcess", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        tail.IndexOf("GTAProce", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        tail.IndexOf("FiveM_b", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool gameProcessRunning = IsFiveMGameProcessRunning();

                    if (tail.IndexOf("hello from", StringComparison.OrdinalIgnoreCase) >= 0 &&
                        (hasGameProcessLog || gameProcessRunning))
                    {
                        System.Threading.Thread.Sleep(10000);
                        return true;
                    }

                    if (gameProcessRunning &&
                        (tail.IndexOf("pre-gameload component citizen:game:ipc", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         tail.IndexOf("Done creating backbuffer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         tail.IndexOf("Launcher is fine, continuing to initialize", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         tail.IndexOf("Loaded nickname", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         tail.IndexOf("Done running INIT_CORE init functions", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        System.Threading.Thread.Sleep(5000);
                        return true;
                    }

                    if (tail.IndexOf("Network connected, triggering initial game load", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return true;
                    }
                }

                System.Threading.Thread.Sleep(500);
            }

            return false;
        }

        private bool IsFiveMGameProcessRunning()
        {
            foreach (System.Diagnostics.Process process in System.Diagnostics.Process.GetProcesses())
            {
                try
                {
                    if (process.ProcessName.StartsWith("FiveM_", StringComparison.OrdinalIgnoreCase) &&
                        process.ProcessName.IndexOf("GTAProcess", StringComparison.OrdinalIgnoreCase) >= 0 &&
                        !process.HasExited)
                    {
                        return true;
                    }
                }
                catch { }
                finally
                {
                    process.Dispose();
                }
            }

            return false;
        }

        private string GetLatestCitizenFxLog(string logsDir, DateTime startedUtc)
        {
            try
            {
                if (!Directory.Exists(logsDir)) return "";

                string latestPath = "";
                DateTime latestWrite = DateTime.MinValue;
                foreach (string path in Directory.GetFiles(logsDir, "CitizenFX_log_*.log"))
                {
                    DateTime write = File.GetLastWriteTimeUtc(path);
                    if (write >= startedUtc && write > latestWrite)
                    {
                        latestPath = path;
                        latestWrite = write;
                    }
                }

                return latestPath;
            }
            catch
            {
                return "";
            }
        }

        private string ReadLogTail(string path, int maxBytes)
        {
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (fs.Length <= maxBytes * 2L)
                    {
                        byte[] allBuffer = new byte[(int)fs.Length];
                        int allRead = fs.Read(allBuffer, 0, allBuffer.Length);
                        return Encoding.UTF8.GetString(allBuffer, 0, allRead);
                    }

                    int headLength = maxBytes / 2;
                    byte[] headBuffer = new byte[headLength];
                    int headRead = fs.Read(headBuffer, 0, headBuffer.Length);

                    long tailOffset = Math.Max(0, fs.Length - maxBytes);
                    fs.Seek(tailOffset, SeekOrigin.Begin);
                    byte[] tailBuffer = new byte[maxBytes];
                    int tailRead = fs.Read(tailBuffer, 0, tailBuffer.Length);

                    return Encoding.UTF8.GetString(headBuffer, 0, headRead) + "\n" + Encoding.UTF8.GetString(tailBuffer, 0, tailRead);
                }
            }
            catch
            {
                return "";
            }
        }

        private void SetLauncherStatus(string message)
        {
            try
            {
                if (!this.IsHandleCreated) return;
                this.BeginInvoke((MethodInvoker)delegate
                {
                    if (lblStatus != null) lblStatus.Text = message;
                });
            }
            catch { }
        }

        private void ShowFiveMNotReadyMessage()
        {
            SetLauncherStatus("FiveM ยังไม่พร้อมรับคำสั่ง Join");
            try
            {
                if (!this.IsHandleCreated) return;
                this.BeginInvoke((MethodInvoker)delegate
                {
                    CustomMessageBox.Show(
                        "FiveM เปิดด้วย Build/Pure แล้ว แต่ยังไม่พบ master process ที่พร้อมรับคำสั่ง Join\n\nจาก log ล่าสุด มักเกิดตอน Rockstar/GTA กำลังเริ่มหรืออัปเดตอยู่ ให้รอจน FiveM เปิดถึงหน้าเกมจริง แล้วกด Join อีกครั้ง",
                        "FiveM ยังไม่พร้อม",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                });
            }
            catch { }
        }

        private class AppUpdateManifest
        {
            public string Version = "";
            public string DownloadUrl = "";
            public string Sha256 = "";
            public bool ForceUpdate = false;
            public List<string> Changelog = new List<string>();
        }

        private class UpdateCheckResult
        {
            public bool Configured = true;
            public bool Success = false;
            public bool HasUpdate = false;
            public string Message = "";
            public AppUpdateManifest Manifest = null;
        }

        private void BeginCheckForUpdates(bool userInitiated)
        {
            if (updateInstallInProgress)
            {
                if (userInitiated)
                {
                    CustomMessageBox.Show("กำลังติดตั้งอัปเดตอยู่ กรุณารอให้เสร็จก่อน", "กำลังอัปเดต", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return;
            }

            if (updateCheckInProgress)
            {
                SetSidebarSyncStatus("อัปเดต: กำลังตรวจสอบ...");
                if (userInitiated)
                {
                    CustomMessageBox.Show("กำลังตรวจสอบอัปเดตอยู่แล้ว", "กำลังตรวจสอบ", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return;
            }

            updateCheckInProgress = true;
            SetSidebarSyncStatus("อัปเดต: กำลังตรวจสอบ...");

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateCheckResult result = CheckForUpdates();

                try
                {
                    if (this.IsHandleCreated)
                    {
                        this.BeginInvoke((MethodInvoker)delegate
                        {
                            updateCheckInProgress = false;

                            if (!result.Configured)
                            {
                                SetSidebarSyncStatus("อัปเดต: ยังไม่ได้ตั้งค่า");
                                return;
                            }

                            if (!result.Success)
                            {
                                SetSidebarSyncStatus("อัปเดต: ตรวจสอบไม่ได้");
                                if (userInitiated)
                                {
                                    CustomMessageBox.Show(result.Message, "ตรวจสอบอัปเดตไม่สำเร็จ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                                }
                                return;
                            }

                            if (!result.HasUpdate)
                            {
                                SetSidebarSyncStatus("อัปเดต: ล่าสุดแล้ว");
                                if (userInitiated)
                                {
                                    CustomMessageBox.Show("โปรแกรมเป็นเวอร์ชันล่าสุดแล้ว (" + AppInfo.DisplayVersion + ")", "ไม่มีอัปเดตใหม่", MessageBoxButtons.OK, MessageBoxIcon.Information);
                                }
                                return;
                            }

                            SetSidebarSyncStatus("อัปเดต: มีเวอร์ชันใหม่ v" + result.Manifest.Version);
                            ShowUpdatePrompt(result.Manifest);
                        });
                    }
                    else
                    {
                        updateCheckInProgress = false;
                    }
                }
                catch
                {
                    updateCheckInProgress = false;
                }
            });
        }

        private UpdateCheckResult CheckForUpdates()
        {
            UpdateCheckResult result = new UpdateCheckResult();

            if (string.IsNullOrWhiteSpace(AppInfo.UpdateManifestUrl))
            {
                result.Configured = false;
                result.Message = "ยังไม่ได้ตั้งค่า UpdateManifestUrl ใน AppInfo";
                return result;
            }

            Uri manifestUri;
            if (!TryCreateHttpsUri(AppInfo.UpdateManifestUrl, out manifestUri))
            {
                result.Message = "UpdateManifestUrl ต้องเป็น HTTPS เท่านั้น";
                return result;
            }

            try
            {
                EnsureTls12();
                string json = DownloadStringStrict(AddNoCacheQuery(manifestUri), AppInfo.UpdateManifestMaxBytes, 6000);
                AppUpdateManifest manifest;
                string manifestError;
                if (!TryParseUpdateManifest(json, out manifest, out manifestError))
                {
                    result.Message = manifestError;
                    return result;
                }

                if (CompareVersions(manifest.Version, AppInfo.CurrentVersion) <= 0)
                {
                    result.Success = true;
                    result.HasUpdate = false;
                    result.Message = "เวอร์ชันล่าสุดแล้ว";
                    return result;
                }

                Uri packageUri;
                if (!TryCreateHttpsUri(manifest.DownloadUrl, out packageUri))
                {
                    result.Message = "downloadUrl ใน manifest ต้องเป็น HTTPS เท่านั้น";
                    return result;
                }

                if (!Regex.IsMatch(manifest.Sha256 ?? "", "^[a-fA-F0-9]{64}$"))
                {
                    result.Message = "manifest ต้องมี sha256 แบบ 64 ตัวอักษรเพื่อยืนยันไฟล์อัปเดต";
                    return result;
                }

                result.Success = true;
                result.HasUpdate = true;
                result.Manifest = manifest;
                result.Message = "พบเวอร์ชันใหม่";
                return result;
            }
            catch (Exception ex)
            {
                result.Message = "ตรวจสอบอัปเดตไม่ได้: " + ex.Message;
                return result;
            }
        }

        private bool TryParseUpdateManifest(string json, out AppUpdateManifest manifest, out string error)
        {
            manifest = null;
            error = "";

            if (string.IsNullOrWhiteSpace(json))
            {
                error = "manifest ว่างหรือดาวน์โหลดไม่ได้";
                return false;
            }

            AppUpdateManifest parsed = new AppUpdateManifest();
            parsed.Version = NormalizeVersionText(GetJsonString(json, "version"));
            parsed.DownloadUrl = GetJsonString(json, "downloadUrl");
            parsed.Sha256 = GetJsonString(json, "sha256").Trim().ToLowerInvariant();
            parsed.ForceUpdate = SimpleConfig.GetJsonBool(json, "forceUpdate", false);
            parsed.Changelog = ParseJsonStringArray(json, "changelog", 6, 180);

            Version version;
            if (string.IsNullOrWhiteSpace(parsed.Version) || !Version.TryParse(parsed.Version, out version))
            {
                error = "manifest version ไม่ถูกต้อง";
                return false;
            }

            manifest = parsed;
            return true;
        }

        private List<string> ParseJsonStringArray(string json, string key, int maxItems, int maxItemLength)
        {
            List<string> values = new List<string>();
            if (string.IsNullOrEmpty(json)) return values;

            Match arrayMatch = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\\[(.*?)\\]", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (!arrayMatch.Success) return values;

            MatchCollection matches = Regex.Matches(arrayMatch.Groups[1].Value, "\"((?:\\\\.|[^\"])*)\"");
            foreach (Match match in matches)
            {
                string value = UnescapeJsonString(match.Groups[1].Value).Trim();
                if (value.Length == 0) continue;
                if (value.Length > maxItemLength) value = value.Substring(0, maxItemLength) + "...";
                values.Add(value);
                if (values.Count >= maxItems) break;
            }

            return values;
        }

        private void ShowUpdatePrompt(AppUpdateManifest manifest)
        {
            if (manifest == null) return;

            StringBuilder message = new StringBuilder();
            message.Append("มีเวอร์ชันใหม่ ").Append("v").Append(manifest.Version).Append("\n");
            message.Append("เวอร์ชันปัจจุบัน ").Append(AppInfo.DisplayVersion).Append("\n\n");
            if (manifest.Changelog.Count > 0)
            {
                message.Append("รายการเปลี่ยนแปลง:\n");
                foreach (string item in manifest.Changelog)
                {
                    message.Append("- ").Append(item).Append("\n");
                }
                message.Append("\n");
            }
            message.Append("กด ใช่ เพื่อดาวน์โหลด อัปเดต และรีสตาร์ทโปรแกรม");
            if (manifest.ForceUpdate)
            {
                message.Append("\n\nอัปเดตนี้ถูกตั้งเป็นบังคับโดยผู้พัฒนา");
            }

            DialogResult choice = CustomMessageBox.Show(
                message.ToString(),
                "พบอัปเดตใหม่",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Information);

            if (choice == DialogResult.Yes)
            {
                BeginDownloadAndInstallUpdate(manifest);
                return;
            }

            SetSidebarSyncStatus("อัปเดต: เลื่อนอัปเดตไว้ก่อน");
            if (manifest.ForceUpdate)
            {
                Application.Exit();
            }
        }

        private void BeginDownloadAndInstallUpdate(AppUpdateManifest manifest)
        {
            if (manifest == null || updateInstallInProgress) return;
            updateInstallInProgress = true;
            SetSidebarSyncStatus("อัปเดต: กำลังดาวน์โหลด...");
            SetLauncherStatus("กำลังดาวน์โหลดอัปเดตโปรแกรม...");
            ShowUpdateProgress("กำลังดาวน์โหลดไฟล์อัปเดต กรุณาอย่าปิดโปรแกรม");

            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    Uri packageUri;
                    if (!TryCreateHttpsUri(manifest.DownloadUrl, out packageUri))
                    {
                        throw new InvalidOperationException("downloadUrl ต้องเป็น HTTPS เท่านั้น");
                    }

                    byte[] packageBytes = DownloadBytesStrict(packageUri, AppInfo.UpdatePackageMaxBytes, 60000);
                    SetUpdateProgressMessage("ดาวน์โหลดสำเร็จ กำลังตรวจสอบไฟล์อัปเดต...");
                    if (!LooksLikeWindowsExecutable(packageBytes))
                    {
                        throw new InvalidOperationException("ไฟล์ที่ดาวน์โหลดไม่ใช่ Windows executable ที่ถูกต้อง");
                    }

                    string actualHash = ComputeSha256Hex(packageBytes);
                    if (!string.Equals(actualHash, manifest.Sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException("SHA256 ไม่ตรงกับ manifest จึงหยุดอัปเดตเพื่อความปลอดภัย");
                    }

                    string updatesDir = Path.Combine(AppPaths.CacheDirectory, "updates");
                    Directory.CreateDirectory(updatesDir);
                    string stagingPath = Path.Combine(updatesDir, "SoftStoreHub-" + SanitizeForFileName(manifest.Version) + ".exe.new");
                    File.WriteAllBytes(stagingPath, packageBytes);

                    if (this.IsHandleCreated)
                    {
                        this.BeginInvoke((MethodInvoker)delegate
                        {
                            SetSidebarSyncStatus("อัปเดต: ตรวจสอบไฟล์สำเร็จ");
                            SetLauncherStatus("ดาวน์โหลดอัปเดตสำเร็จ กำลังรีสตาร์ทโปรแกรม...");
                            SetUpdateProgressMessage("ตรวจสอบไฟล์สำเร็จ กำลังติดตั้งและรีสตาร์ทโปรแกรม...");
                            InstallDownloadedUpdate(stagingPath, manifest.Sha256);
                        });
                    }
                }
                catch (Exception ex)
                {
                    if (this.IsHandleCreated)
                    {
                        this.BeginInvoke((MethodInvoker)delegate
                        {
                            updateInstallInProgress = false;
                            SetSidebarSyncStatus("อัปเดต: ล้มเหลว");
                            HideUpdateProgress();
                            CustomMessageBox.Show(ex.Message, "อัปเดตไม่สำเร็จ", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        });
                    }
                }
            });
        }

        private void InstallDownloadedUpdate(string stagingPath, string expectedSha256)
        {
            try
            {
                string updatesDir = Path.GetFullPath(Path.Combine(AppPaths.CacheDirectory, "updates"));
                string fullStagingPath = Path.GetFullPath(stagingPath);
                string updatesRoot = updatesDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (!fullStagingPath.StartsWith(updatesRoot, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("ตำแหน่งไฟล์อัปเดตไม่ถูกต้อง");
                }

                string currentExe = Application.ExecutablePath;
                string appDir = Path.GetDirectoryName(currentExe);
                string backupPath = Path.Combine(appDir, Path.GetFileName(currentExe) + ".bak");
                string scriptPath = Path.Combine(Path.GetTempPath(), "SoftStoreHubUpdate-" + Guid.NewGuid().ToString("N") + ".ps1");

                StringBuilder script = new StringBuilder();
                script.AppendLine("$ErrorActionPreference = 'SilentlyContinue'");
                script.AppendLine("$source = '" + EscapePowerShellSingleQuoted(fullStagingPath) + "'");
                script.AppendLine("$target = '" + EscapePowerShellSingleQuoted(currentExe) + "'");
                script.AppendLine("$backup = '" + EscapePowerShellSingleQuoted(backupPath) + "'");
                script.AppendLine("$expected = '" + EscapePowerShellSingleQuoted(expectedSha256 ?? "") + "'");
                script.AppendLine("Start-Sleep -Milliseconds 700");
                script.AppendLine("for ($i = 0; $i -lt 60; $i++) {");
                script.AppendLine("  try {");
                script.AppendLine("    if (Test-Path -LiteralPath $target) { Copy-Item -LiteralPath $target -Destination $backup -Force -ErrorAction SilentlyContinue }");
                script.AppendLine("    Copy-Item -LiteralPath $source -Destination $target -Force -ErrorAction Stop");
                script.AppendLine("    if ($expected.Length -eq 64) {");
                script.AppendLine("      $hashCmd = Get-Command Get-FileHash -ErrorAction SilentlyContinue");
                script.AppendLine("      if ($hashCmd -ne $null) {");
                script.AppendLine("        $actual = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash.ToLowerInvariant()");
                script.AppendLine("        if ($actual -ne $expected.ToLowerInvariant()) { throw 'Hash check failed after copy' }");
                script.AppendLine("      }");
                script.AppendLine("    }");
                script.AppendLine("    Start-Process -FilePath $target");
                script.AppendLine("    Remove-Item -LiteralPath $source -Force -ErrorAction SilentlyContinue");
                script.AppendLine("    Remove-Item -LiteralPath $MyInvocation.MyCommand.Path -Force -ErrorAction SilentlyContinue");
                script.AppendLine("    exit 0");
                script.AppendLine("  } catch {");
                script.AppendLine("    Start-Sleep -Seconds 1");
                script.AppendLine("  }");
                script.AppendLine("}");
                script.AppendLine("try { Start-Process -FilePath $target } catch {}");
                script.AppendLine("exit 1");

                File.WriteAllText(scriptPath, script.ToString(), new UTF8Encoding(false));

                System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo();
                psi.FileName = "powershell.exe";
                psi.Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File " + QuoteProcessArgument(scriptPath);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden;
                System.Diagnostics.Process.Start(psi);

                DesignSystem.DisposeFonts();
                Application.Exit();
            }
            catch (Exception ex)
            {
                updateInstallInProgress = false;
                SetSidebarSyncStatus("อัปเดต: ติดตั้งไม่สำเร็จ");
                HideUpdateProgress();
                CustomMessageBox.Show(ex.Message, "ติดตั้งอัปเดตไม่สำเร็จ", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SetSidebarSyncStatus(string text)
        {
            try
            {
                if (sidebar == null) return;
                if (this.InvokeRequired)
                {
                    if (!this.IsHandleCreated) return;
                    this.BeginInvoke((MethodInvoker)delegate { sidebar.SetSyncTimeText(text); });
                }
                else
                {
                    sidebar.SetSyncTimeText(text);
                }
            }
            catch { }
        }

        private bool TryCreateHttpsUri(string value, out Uri uri)
        {
            uri = null;
            if (string.IsNullOrWhiteSpace(value)) return false;
            if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out uri)) return false;
            return string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(uri.Host);
        }

        private Uri AddNoCacheQuery(Uri uri)
        {
            if (uri == null) return null;
            UriBuilder builder = new UriBuilder(uri);
            string noCache = "t=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
            if (string.IsNullOrEmpty(builder.Query))
            {
                builder.Query = noCache;
            }
            else
            {
                builder.Query = builder.Query.TrimStart('?') + "&" + noCache;
            }
            return builder.Uri;
        }

        private void EnsureTls12()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch { }
        }

        private string DownloadStringStrict(Uri uri, int maxBytes, int timeoutMs)
        {
            return Encoding.UTF8.GetString(DownloadBytesStrict(uri, maxBytes, timeoutMs));
        }

        private byte[] DownloadBytesStrict(Uri uri, int maxBytes, int timeoutMs)
        {
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(uri);
            request.UserAgent = "SoftStoresHub/" + AppInfo.CurrentVersion;
            request.Timeout = timeoutMs;
            request.ReadWriteTimeout = timeoutMs;
            request.AllowAutoRedirect = true;

            using (WebResponse response = request.GetResponse())
            {
                if (response.ResponseUri == null || !string.Equals(response.ResponseUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("ปลายทางอัปเดตต้องเป็น HTTPS ตลอดเส้นทาง");
                }

                if (response.ContentLength > maxBytes)
                {
                    throw new InvalidOperationException("ไฟล์อัปเดตใหญ่เกินกว่าที่กำหนด");
                }

                using (Stream stream = response.GetResponseStream())
                {
                    return ReadStreamLimited(stream, maxBytes);
                }
            }
        }

        private bool LooksLikeWindowsExecutable(byte[] bytes)
        {
            return bytes != null && bytes.Length > 2 && bytes[0] == 0x4D && bytes[1] == 0x5A;
        }

        private string ComputeSha256Hex(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes);
                StringBuilder sb = new StringBuilder();
                foreach (byte b in hash)
                {
                    sb.Append(b.ToString("x2"));
                }
                return sb.ToString();
            }
        }

        private int CompareVersions(string left, string right)
        {
            Version leftVersion;
            Version rightVersion;
            if (!Version.TryParse(NormalizeVersionText(left), out leftVersion)) leftVersion = new Version(0, 0, 0, 0);
            if (!Version.TryParse(NormalizeVersionText(right), out rightVersion)) rightVersion = new Version(0, 0, 0, 0);
            return leftVersion.CompareTo(rightVersion);
        }

        private string NormalizeVersionText(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            return value.Trim().TrimStart('v', 'V');
        }

        private string SanitizeForFileName(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "update";
            string clean = Regex.Replace(value, "[^A-Za-z0-9._-]", "_");
            return clean.Length == 0 ? "update" : clean;
        }

        private string EscapePowerShellSingleQuoted(string value)
        {
            return (value ?? "").Replace("'", "''");
        }

        private string QuoteProcessArgument(string value)
        {
            return "\"" + (value ?? "").Replace("\"", "\\\"") + "\"";
        }

        private string FindFiveMExecutable()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string defaultPath = Path.Combine(localAppData, "FiveM", "FiveM.exe");
            if (File.Exists(defaultPath)) return defaultPath;

            try
            {
                foreach (System.Diagnostics.Process process in System.Diagnostics.Process.GetProcessesByName("FiveM"))
                {
                    try
                    {
                        if (!string.IsNullOrEmpty(process.MainModule.FileName) && File.Exists(process.MainModule.FileName))
                        {
                            return process.MainModule.FileName;
                        }
                    }
                    catch { }
                    finally { process.Dispose(); }
                }
            }
            catch { }

            return "";
        }

        private string NormalizeBuildArgument(string build)
        {
            if (string.IsNullOrWhiteSpace(build)) return "";
            string value = build.Trim();
            return Regex.IsMatch(value, @"^\d{1,5}$") ? value : "";
        }

        private string NormalizePureArgument(string pureMode)
        {
            if (string.IsNullOrWhiteSpace(pureMode)) return "";
            string value = pureMode.Trim();
            return value == "1" || value == "2" ? value : "";
        }

        private bool HasCachedServerLaunchSettings(Server server)
        {
            if (server == null) return false;

            // Build/Pure alone are not enough: a server can have valid Build/Pure
            // values while its pool value is missing. In that case refresh the
            // server metadata before Join so the first Join receives its pool.
            return NormalizeBuildArgument(server.Build).Length > 0 &&
                NormalizePureArgument(server.PureMode).Length > 0 &&
                NormalizePoolSizesIncrease(server.PoolSizesIncrease).Length > 0;
        }

        private bool RefreshFiveMServerLaunchSettingsFromApi(Server server, string clean, bool isJoinCode)
        {
            if (server == null || string.IsNullOrWhiteSpace(clean)) return false;

            try
            {
                SetLauncherStatus("กำลังตรวจค่า Build/Pure/Pool ของเซิร์ฟเวอร์...");

                string url;
                if (IsWebAddress(server.Ip))
                {
                    url = BuildWebEndpoint(server.Ip, "info.json");
                }
                else if (isJoinCode)
                {
                    url = "https://servers-frontend.fivem.net/api/servers/single/" + clean;
                }
                else
                {
                    string host = clean;
                    if (!host.Contains(":")) host += ":30120";
                    url = "http://" + host + "/info.json";
                }

                string json = DownloadStringLimited(url, 4 * 1024 * 1024);
                if (string.IsNullOrWhiteSpace(json)) return false;

                string build = GetJsonString(json, "sv_enforceGameBuild");
                string pure = GetJsonString(json, "sv_pureLevel");
                string poolSizes = GetJsonRawOrString(json, "sv_poolSizesIncrease");
                bool hasPoolSizesKey = Regex.IsMatch(json, "\"sv_poolSizesIncrease\"\\s*:", RegexOptions.IgnoreCase);

                bool changed = false;
                if (NormalizeBuildArgument(build).Length > 0 && server.Build != build)
                {
                    server.Build = build;
                    changed = true;
                }

                if (NormalizePureArgument(pure).Length > 0 && server.PureMode != pure)
                {
                    server.PureMode = pure;
                    changed = true;
                }

                if (hasPoolSizesKey)
                {
                    string compactPool = CompactPoolSizesIncrease(poolSizes);
                    string existingPool = CompactPoolSizesIncrease(server.PoolSizesIncrease);
                    if (compactPool != existingPool)
                    {
                        server.PoolSizesIncrease = compactPool;
                        changed = true;
                    }
                }

                if (changed)
                {
                    SaveServers();
                    SetLauncherStatus("อัปเดตค่าเซิร์ฟเวอร์สำหรับ Join ครั้งนี้แล้ว");
                }

                return hasPoolSizesKey;
            }
            catch
            {
                return false;
            }
        }

        private void ApplyFiveMServerLaunchSettings(Server server, bool launchSettingsKnown)
        {
            if (server == null) return;

            string poolSizes = NormalizePoolSizesIncrease(server.PoolSizesIncrease);
            if (poolSizes.Length == 0 && !launchSettingsKnown) return;

            try
            {
                string iniPath = GetFiveMIniPath();
                string dir = Path.GetDirectoryName(iniPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                WritePrivateProfileString("Game", "PoolSizesIncrease", poolSizes.Length > 0 ? poolSizes : null, iniPath);
                SetLauncherStatus(poolSizes.Length > 0 ? "เตรียมค่า pool size ของ FiveM สำหรับเซิร์ฟนี้แล้ว" : "ล้างค่า pool size เดิมก่อนเข้าเซิร์ฟนี้แล้ว");
            }
            catch { }
        }

        private string NormalizePoolSizesIncrease(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 512) return "";

            string trimmed = value.Trim();
            if (trimmed.StartsWith("{") && trimmed.EndsWith("}") &&
                Regex.IsMatch(trimmed, "^\\{\\s*\"[A-Za-z0-9_]+\"\\s*:\\s*\\d{1,6}(\\s*,\\s*\"[A-Za-z0-9_]+\"\\s*:\\s*\\d{1,6})*\\s*\\}$"))
            {
                return trimmed;
            }

            if (!Regex.IsMatch(trimmed, "^[A-Za-z0-9_]+\\s*:\\s*\\d{1,6}(\\s*,\\s*[A-Za-z0-9_]+\\s*:\\s*\\d{1,6})*$"))
            {
                return "";
            }

            StringBuilder sb = new StringBuilder();
            sb.Append("{");
            string[] pairs = trimmed.Split(',');
            for (int i = 0; i < pairs.Length; i++)
            {
                string[] parts = pairs[i].Split(':');
                if (parts.Length != 2) return "";
                if (i > 0) sb.Append(",");
                sb.Append("\"").Append(parts[0].Trim()).Append("\":").Append(parts[1].Trim());
            }
            sb.Append("}");
            return sb.ToString();
        }

        private string GetFiveMIniPath()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FiveM",
                "FiveM.app",
                "CitizenFX.ini");
        }

        private string ReadFiveMPoolSizesIncrease()
        {
            try
            {
                string iniPath = GetFiveMIniPath();
                if (!File.Exists(iniPath)) return "";

                bool inGameSection = false;
                using (FileStream fs = new FileStream(iniPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (StreamReader reader = new StreamReader(fs, Encoding.UTF8, true))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        string trimmed = line.Trim();
                        if (trimmed.Length == 0 || trimmed.StartsWith(";")) continue;

                        if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
                        {
                            inGameSection = string.Equals(trimmed, "[Game]", StringComparison.OrdinalIgnoreCase);
                            continue;
                        }

                        if (inGameSection && trimmed.StartsWith("PoolSizesIncrease=", StringComparison.OrdinalIgnoreCase))
                        {
                            return trimmed.Substring("PoolSizesIncrease=".Length).Trim();
                        }
                    }
                }
            }
            catch { }

            return "";
        }

        private string CompactPoolSizesIncrease(string value)
        {
            string normalized = NormalizePoolSizesIncrease(value);
            if (normalized.Length == 0) return "";

            MatchCollection matches = Regex.Matches(normalized, "\"([A-Za-z0-9_]+)\"\\s*:\\s*(\\d{1,6})");
            if (matches.Count == 0) return "";

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < matches.Count; i++)
            {
                if (i > 0) sb.Append(",");
                sb.Append(matches[i].Groups[1].Value).Append(":").Append(matches[i].Groups[2].Value);
            }
            return sb.ToString();
        }

        private void StartFiveMServerSettingsLearning(Server server, string poolSizeBaseline)
        {
            if (server == null || string.IsNullOrEmpty(server.Id)) return;

            string serverId = server.Id;
            string baseline = NormalizePoolSizesIncrease(poolSizeBaseline);

            System.Threading.ThreadPool.QueueUserWorkItem(state =>
            {
                DateTime deadline = DateTime.UtcNow.AddSeconds(120);
                while (DateTime.UtcNow < deadline)
                {
                    string current = NormalizePoolSizesIncrease(ReadFiveMPoolSizesIncrease());
                    if (current.Length > 0 && current != baseline)
                    {
                        string compact = CompactPoolSizesIncrease(current);
                        if (compact.Length > 0 && this.IsHandleCreated)
                        {
                            this.BeginInvoke((MethodInvoker)delegate
                            {
                                Server target = servers.Find(s => s.Id == serverId);
                                if (target == null) return;

                                string existing = NormalizePoolSizesIncrease(target.PoolSizesIncrease);
                                if (existing != current)
                                {
                                    target.PoolSizesIncrease = compact;
                                    SaveServers();
                                    SetLauncherStatus("จดจำค่า pool size ของเซิร์ฟนี้ไว้สำหรับครั้งถัดไปแล้ว");
                                }
                            });
                        }
                        return;
                    }

                    System.Threading.Thread.Sleep(1000);
                }
            });
        }

        public static void ApplyFiveMGraphicsOptimization(bool enable)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CitizenFX");
                string file = Path.Combine(dir, "gta5_settings.xml");
                string backup = Path.Combine(dir, "gta5_settings.xml.bak");

                if (enable)
                {
                    if (!File.Exists(file)) return;
                    if (!File.Exists(backup)) File.Copy(file, backup, true);

                    XmlDocument doc = new XmlDocument();
                    doc.Load(file);
                    XmlNode graphics = doc.SelectSingleNode("//Settings/graphics");
                    if (graphics != null)
                    {
                        SetXmlAttributeValue(graphics, "LodScale", "0.000000");
                        SetXmlAttributeValue(graphics, "PedLodBias", "0.000000");
                        SetXmlAttributeValue(graphics, "VehicleLodBias", "0.000000");
                        SetXmlAttributeValue(graphics, "ShadowQuality", "0");
                        SetXmlAttributeValue(graphics, "ReflectionQuality", "0");
                        SetXmlAttributeValue(graphics, "ReflectionMSAA", "0");
                        SetXmlAttributeValue(graphics, "MSAA", "0");
                        SetXmlAttributeValue(graphics, "TextureQuality", "0");
                        SetXmlAttributeValue(graphics, "WaterQuality", "0");
                        SetXmlAttributeValue(graphics, "GrassQuality", "0");
                        SetXmlAttributeValue(graphics, "ShaderQuality", "0");
                        SetXmlAttributeValue(graphics, "Shadow_SoftShadows", "0");
                        SetXmlAttributeValue(graphics, "Shadow_Distance", "0.000000");
                        SetXmlAttributeValue(graphics, "Shadow_LongShadows", "false");
                        SetXmlAttributeValue(graphics, "UltraShadows_Enabled", "false");
                        SetXmlAttributeValue(graphics, "CityDensity", "0.000000");
                    }
                    doc.Save(file);
                }
                else
                {
                    if (File.Exists(backup)) File.Copy(backup, file, true);
                }
            }
            catch { }
        }

        private static void SetXmlAttributeValue(XmlNode parent, string nodeName, string attrValue)
        {
            XmlNode node = parent.SelectSingleNode(nodeName);
            if (node == null)
            {
                XmlElement elem = parent.OwnerDocument.CreateElement(nodeName);
                elem.SetAttribute("value", attrValue);
                parent.AppendChild(elem);
            }
            else
            {
                if (node.Attributes["value"] != null) node.Attributes["value"].Value = attrValue;
            }
        }

        public bool TryNormalizeAddress(string raw, out string clean, out bool isJoinCode, out string error)
        {
            clean = ""; isJoinCode = false; error = null;
            if (string.IsNullOrWhiteSpace(raw)) { error = "ที่อยู่ว่างเปล่า"; return false; }
            string trim = raw.Trim();
            if (trim.StartsWith("fivem://connect/", StringComparison.OrdinalIgnoreCase)) trim = trim.Substring(16);
            if (Regex.IsMatch(trim, "^[a-z0-9]{3,12}$", RegexOptions.IgnoreCase) && !trim.Contains(".") && !trim.Contains(":")) { clean = trim.ToLower(); isJoinCode = true; return true; }
            if (trim.StartsWith("cfx.re/join/", StringComparison.OrdinalIgnoreCase))
            {
                string joinCode = trim.Substring(12).Trim();
                if (Regex.IsMatch(joinCode, "^[a-z0-9]{3,12}$", RegexOptions.IgnoreCase)) { clean = joinCode.ToLower(); isJoinCode = true; return true; }
                error = "Join code ไม่ถูกต้อง";
                return false;
            }

            // Resolve web connect URLs to a current join code. Keep the URL as a fallback
            // so FiveM can still receive the original target if the resolver is unavailable.
            if (Regex.IsMatch(trim, @"^https?://", RegexOptions.IgnoreCase))
            {
                Uri webUri;
                if (!Uri.TryCreate(trim, UriKind.Absolute, out webUri) ||
                    (webUri.Scheme != Uri.UriSchemeHttp && webUri.Scheme != Uri.UriSchemeHttps) ||
                    string.IsNullOrWhiteSpace(webUri.Host))
                {
                    error = "Web connect URL ไม่ถูกต้อง";
                    return false;
                }

                string resolvedCode;
                if (TryResolveWebUrlToJoinCode(webUri.AbsoluteUri, out resolvedCode))
                {
                    clean = resolvedCode;
                    isJoinCode = true;
                    return true;
                }

                clean = webUri.AbsoluteUri;
                return true;
            }

            if (trim.Contains("/"))
            {
                error = "กรุณากรอกเฉพาะ hostname/IP และ port เท่านั้น";
                return false;
            }

            // Validate IP port format
            Match ipMatch = Regex.Match(trim, @"^((?:25[0-5]|2[0-4][0-9]|[01]?[0-9][0-9]?)\.(?:25[0-5]|2[0-4][0-9]|[01]?[0-9][0-9]?)\.(?:25[0-5]|2[0-4][0-9]|[01]?[0-9][0-9]?)\.(?:25[0-5]|2[0-4][0-9]|[01]?[0-9][0-9]?))(?::(\d+))?$", RegexOptions.IgnoreCase);
            if (ipMatch.Success) { string ip = ipMatch.Groups[1].Value; string port = ipMatch.Groups[2].Success ? ipMatch.Groups[2].Value : "30120"; clean = ip + ":" + port; return true; }
            Match hostMatch = Regex.Match(trim, @"^([a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?(?:\.[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?)*)(?::(\d{1,5}))?$", RegexOptions.IgnoreCase);
            if (hostMatch.Success)
            {
                string port = hostMatch.Groups[2].Success ? hostMatch.Groups[2].Value : "";
                int portNumber;
                if (port.Length > 0 && (!int.TryParse(port, out portNumber) || portNumber < 1 || portNumber > 65535))
                {
                    error = "Port ไม่ถูกต้อง";
                    return false;
                }

                clean = hostMatch.Groups[1].Value.ToLower();
                if (port.Length > 0) clean += ":" + port;
                return true;
            }

            error = "รูปแบบ IP หรือโดเมนไม่ถูกต้อง";
            return false;
        }

        private bool TryResolveWebUrlToJoinCode(string url, out string joinCode)
        {
            joinCode = "";
            Uri current;
            if (!Uri.TryCreate(url, UriKind.Absolute, out current) ||
                (current.Scheme != Uri.UriSchemeHttp && current.Scheme != Uri.UriSchemeHttps) ||
                string.IsNullOrWhiteSpace(current.Host)) return false;

            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }

            for (int redirectCount = 0; redirectCount <= 6; redirectCount++)
            {
                Match directMatch = Regex.Match(current.AbsoluteUri, @"cfx\.re/join/([A-Za-z0-9]{3,12})", RegexOptions.IgnoreCase);
                if (directMatch.Success)
                {
                    joinCode = directMatch.Groups[1].Value.ToLowerInvariant();
                    return true;
                }

                HttpWebResponse response = null;
                try
                {
                    HttpWebRequest request = (HttpWebRequest)WebRequest.Create(current);
                    request.UserAgent = "SoftStoresHub/" + AppInfo.CurrentVersion;
                    request.Timeout = 8000;
                    request.ReadWriteTimeout = 8000;
                    request.AllowAutoRedirect = false;
                    response = (HttpWebResponse)request.GetResponse();
                }
                catch (WebException ex)
                {
                    response = ex.Response as HttpWebResponse;
                }
                catch
                {
                    return false;
                }

                if (response == null) return false;
                using (response)
                {
                    string token = response.Headers["x-citizenfx-join-token"];
                    Match tokenMatch = Regex.Match(token ?? "", @"^[A-Za-z0-9]{3,12}$");
                    if (tokenMatch.Success)
                    {
                        joinCode = tokenMatch.Value.ToLowerInvariant();
                        return true;
                    }

                    string location = response.Headers["Location"];
                    Uri next;
                    if (!string.IsNullOrWhiteSpace(location) && Uri.TryCreate(current, location, out next) &&
                        (next.Scheme == Uri.UriSchemeHttp || next.Scheme == Uri.UriSchemeHttps))
                    {
                        Match locationMatch = Regex.Match(next.AbsoluteUri, @"cfx\.re/join/([A-Za-z0-9]{3,12})", RegexOptions.IgnoreCase);
                        if (locationMatch.Success)
                        {
                            joinCode = locationMatch.Groups[1].Value.ToLowerInvariant();
                            return true;
                        }

                        current = next;
                        continue;
                    }

                    try
                    {
                        using (Stream stream = response.GetResponseStream())
                        {
                            string body = Encoding.UTF8.GetString(ReadStreamLimited(stream, 64 * 1024));
                            Match bodyMatch = Regex.Match(body, @"(?:fivem://connect/)?(?:https?://)?cfx\.re/join/([A-Za-z0-9]{3,12})", RegexOptions.IgnoreCase);
                            if (bodyMatch.Success)
                            {
                                joinCode = bodyMatch.Groups[1].Value.ToLowerInvariant();
                                return true;
                            }
                        }
                    }
                    catch { }
                }

                return false;
            }

            return false;
        }

        public string DownloadStringLimited(string url, int maxBytes)
        {
            try
            {
                System.Net.HttpWebRequest request = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
                request.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36";
                request.Timeout = 3000;
                request.ReadWriteTimeout = 3000;

                using (System.Net.WebResponse response = request.GetResponse())
                using (Stream stream = response.GetResponseStream())
                {
                    if (response.ContentLength > maxBytes) throw new InvalidOperationException("Response is too large.");
                    return Encoding.UTF8.GetString(ReadStreamLimited(stream, maxBytes));
                }
            }
            catch { return ""; }
        }

        private byte[] ReadStreamLimited(Stream stream, int maxBytes)
        {
            if (stream == null) return new byte[0];
            using (MemoryStream ms = new MemoryStream())
            {
                byte[] buffer = new byte[8192];
                int total = 0;
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    total += read;
                    if (total > maxBytes) throw new InvalidOperationException("Response is too large.");
                    ms.Write(buffer, 0, read);
                }
                return ms.ToArray();
            }
        }

        public int GetJsonInt(string json, string key, int fallback)
        {
            if (string.IsNullOrEmpty(json)) return fallback;
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"?(\\d+)\"?", RegexOptions.IgnoreCase);
            int v;
            return m.Success && int.TryParse(m.Groups[1].Value, out v) ? v : fallback;
        }

        public string GetJsonString(string json, string key)
        {
            if (string.IsNullOrEmpty(json)) return "";
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"((?:\\\\.|[^\"])*)\"", RegexOptions.IgnoreCase);
            return m.Success ? UnescapeJsonString(m.Groups[1].Value).Trim() : "";
        }

        public string GetJsonRawOrString(string json, string key)
        {
            string text = GetJsonString(json, key);
            if (text.Length > 0 || Regex.IsMatch(json ?? "", "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"\"", RegexOptions.IgnoreCase))
            {
                return text;
            }

            Match m = Regex.Match(json ?? "", "\"" + Regex.Escape(key) + "\"\\s*:\\s*(\\{[^{}]*\\})", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.Trim() : "";
        }

        private string UnescapeJsonString(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            return value
                .Replace("\\\"", "\"")
                .Replace("\\\\", "\\")
                .Replace("\\/", "/")
                .Replace("\\n", "\n")
                .Replace("\\r", "\r")
                .Replace("\\t", "\t");
        }

        private string CleanServerName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            string clean = Regex.Replace(name, @"\^[0-9A-Fa-f]", "");
            clean = Regex.Replace(clean, @"\s+", " ").Trim();
            return clean;
        }

        private void MigrateLegacyUserDataFiles()
        {
            TryMigrateLegacyFile(legacyConfigFilePath, configFilePath);
            TryMigrateLegacyFile(legacyDataFilePath, dataFilePath);
            TryMigrateLegacyDirectory(legacyCachePath, AppPaths.CacheDirectory);
            // The old dialog cache only needs its logo files. Keep migration scoped
            // so unrelated files in the legacy directory are never copied.
            TryMigrateLegacyDirectory(
                Path.Combine(legacyDialogCachePath, "logos"),
                Path.Combine(AppPaths.CacheDirectory, "logos"));
        }

        private void TryMigrateLegacyFile(string legacyPath, string targetPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(legacyPath) || string.IsNullOrWhiteSpace(targetPath)) return;
                string legacyFull = Path.GetFullPath(legacyPath);
                string targetFull = Path.GetFullPath(targetPath);
                if (string.Equals(legacyFull, targetFull, StringComparison.OrdinalIgnoreCase)) return;
                if (!File.Exists(legacyFull) || File.Exists(targetFull)) return;

                string targetDir = Path.GetDirectoryName(targetFull);
                if (!string.IsNullOrWhiteSpace(targetDir)) Directory.CreateDirectory(targetDir);
                File.Copy(legacyFull, targetFull, false);
            }
            catch { }
        }

        private void TryMigrateLegacyDirectory(string legacyPath, string targetPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(legacyPath) || string.IsNullOrWhiteSpace(targetPath)) return;
                string legacyFull = Path.GetFullPath(legacyPath);
                string targetFull = Path.GetFullPath(targetPath);
                if (string.Equals(legacyFull, targetFull, StringComparison.OrdinalIgnoreCase)) return;
                if (!Directory.Exists(legacyFull)) return;

                Directory.CreateDirectory(targetFull);
                foreach (string sourceFile in Directory.GetFiles(legacyFull, "*", SearchOption.AllDirectories))
                {
                    string relative = sourceFile.Substring(legacyFull.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    if (string.IsNullOrWhiteSpace(relative)) continue;

                    string targetFile = Path.GetFullPath(Path.Combine(targetFull, relative));
                    string safeRoot = targetFull.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                    if (!targetFile.StartsWith(safeRoot, StringComparison.OrdinalIgnoreCase)) continue;

                    string targetDir = Path.GetDirectoryName(targetFile);
                    if (!string.IsNullOrWhiteSpace(targetDir)) Directory.CreateDirectory(targetDir);
                    if (!File.Exists(targetFile)) File.Copy(sourceFile, targetFile, false);
                }
            }
            catch { }
        }

        private void EnsureReadmeFile()
        {
            try
            {
                Directory.CreateDirectory(UserDataDirectory);
                string readmePath = Path.Combine(UserDataDirectory, "README.txt");
                string content =
                    "SOFT STORES HUB README\r\n" +
                    "\r\n" +
                    "นี่เป็นเพียง HUB สำหรับเข้า server FiveM ของทางร้าน SOFT STORE เท่านั้น\r\n" +
                    "โปรแกรมนี้ไม่มีส่วนเกี่ยวข้องกับโปรแกรมช่วยเล่น โปรแกรมโกง หรือเครื่องมือเอาเปรียบผู้เล่น\r\n" +
                    "\r\n" +
                    "หากคิดว่าโปรแกรมนี้ผิดกฎของ server ของท่าน กรุณาติดต่อ SOFT STORE เพื่อความบริสุทธิ์ของทางร้าน\r\n" +
                    "Discord: https://discord.gg/MX9F43kKFY\r\n" +
                    "\r\n" +
                    "ข้อมูล config, server list, cache และไฟล์อัปเดตของโปรแกรมถูกเก็บไว้ที่:\r\n" +
                    UserDataDirectory + "\r\n";

                if (!File.Exists(readmePath) || File.ReadAllText(readmePath, Encoding.UTF8) != content)
                {
                    File.WriteAllText(readmePath, content, Encoding.UTF8);
                }
            }
            catch { }
        }

        private void LoadConfig()
        {
            config = LauncherConfig.Default();
            if (File.Exists(configFilePath))
            {
                try
                {
                    string json = File.ReadAllText(configFilePath, Encoding.UTF8);
                    config.ThemePreset = SimpleConfig.GetJsonValue(json, "themePreset", config.ThemePreset);
                    config.ShowPlayerCount = SimpleConfig.GetJsonBool(json, "showPlayerCount", config.ShowPlayerCount);
                    config.ShowDetailsPanel = SimpleConfig.GetJsonBool(json, "showDetailsPanel", config.ShowDetailsPanel);
                    config.AutoUpdateEnabled = SimpleConfig.GetJsonBool(json, "autoUpdateEnabled", config.AutoUpdateEnabled);
                    config.PlayerRefreshSeconds = SimpleConfig.GetJsonInt(json, "playerRefreshSeconds", config.PlayerRefreshSeconds);
                    config.OptimizeGraphics = SimpleConfig.GetJsonBool(json, "optimizeGraphics", config.OptimizeGraphics);
                }
                catch { }
            }
            else SaveConfig();
        }

        private void SaveConfig()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\n");
            sb.AppendFormat("  \"themePreset\": \"{0}\",\n", SimpleConfig.Escape(config.ThemePreset));
            sb.AppendFormat("  \"showPlayerCount\": {0},\n", config.ShowPlayerCount ? "true" : "false");
            sb.AppendFormat("  \"showDetailsPanel\": {0},\n", config.ShowDetailsPanel ? "true" : "false");
            sb.AppendFormat("  \"autoUpdateEnabled\": {0},\n", config.AutoUpdateEnabled ? "true" : "false");
            sb.AppendFormat("  \"playerRefreshSeconds\": {0},\n", config.PlayerRefreshSeconds);
            sb.AppendFormat("  \"optimizeGraphics\": {0}\n", config.OptimizeGraphics ? "true" : "false");
            sb.Append("}");
            string dir = Path.GetDirectoryName(configFilePath);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(configFilePath, sb.ToString(), Encoding.UTF8);
        }

        private void LoadServers()
        {
            if (File.Exists(dataFilePath))
            {
                try { servers = SimpleJson.Deserialize(File.ReadAllText(dataFilePath, Encoding.UTF8)); }
                catch { }
            }
        }

        private class ServerMetadata
        {
            public string ServerId = "";
            public string Name = "";
            public string Build = "";
            public string PureMode = "";
            public string PoolSizesIncrease = "";
            public string LogoUrl = "";
            public bool HasPoolSizesKey = false;
        }

        private void StartServerMetadataRepair()
        {
            List<Server> snapshot = new List<Server>(servers);
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                foreach (Server server in snapshot)
                {
                    if (server == null || !NeedsServerMetadataRepair(server)) continue;

                    ServerMetadata metadata = FetchServerMetadata(server);
                    if (metadata == null) continue;

                    try
                    {
                        if (!this.IsHandleCreated) continue;
                        this.BeginInvoke((MethodInvoker)delegate
                        {
                            ApplyServerMetadata(metadata);
                        });
                    }
                    catch { }
                }
            });
        }

        private bool NeedsServerMetadataRepair(Server server)
        {
            if (server == null) return false;
            if (string.IsNullOrWhiteSpace(server.LogoUrl) || !IsLogoAvailable(server.LogoUrl)) return true;
            if (string.IsNullOrWhiteSpace(server.Build)) return true;
            if (string.IsNullOrWhiteSpace(server.PureMode) || server.PureMode == "None") return true;
            if (IsGeneratedServerName(server.Name, server.Ip)) return true;
            return false;
        }

        private bool IsGeneratedServerName(string name, string ip)
        {
            if (string.IsNullOrWhiteSpace(name)) return true;
            string cleanName = name.Trim();
            string cleanIp = (ip ?? "").Trim();
            if (string.Equals(cleanName, cleanIp, StringComparison.OrdinalIgnoreCase)) return true;
            if (IsWebAddress(cleanIp) && IsJoinCodeText(cleanName)) return true;
            if (Regex.IsMatch(cleanName, @"^\d{1,3}(\.\d{1,3}){3}(:\d{1,5})?$")) return true;
            return false;
        }

        private ServerMetadata FetchServerMetadata(Server server)
        {
            string clean;
            bool isJoinCode;
            string validationError;
            if (!TryNormalizeAddress(server.Ip, out clean, out isJoinCode, out validationError)) return null;
            bool isWebAddress = IsWebAddress(server.Ip);

            ServerMetadata metadata = new ServerMetadata();
            metadata.ServerId = server.Id;

            try
            {
                if (isWebAddress)
                {
                    string dynamicJson = DownloadStringLimited(BuildWebEndpoint(server.Ip, "dynamic.json"), 128 * 1024);
                    metadata.Name = CleanServerName(GetJsonString(dynamicJson, "hostname"));

                    string infoJson = DownloadStringLimited(BuildWebEndpoint(server.Ip, "info.json"), MaxServerInfoJsonBytes);
                    if (string.IsNullOrWhiteSpace(metadata.Name)) metadata.Name = CleanServerName(GetJsonString(infoJson, "sv_projectName"));
                    if (string.IsNullOrWhiteSpace(metadata.Name)) metadata.Name = CleanServerName(GetJsonString(infoJson, "hostname"));
                    metadata.Build = GetJsonString(infoJson, "sv_enforceGameBuild");
                    metadata.PureMode = GetJsonString(infoJson, "sv_pureLevel");
                    metadata.PoolSizesIncrease = CompactPoolSizesIncrease(GetJsonRawOrString(infoJson, "sv_poolSizesIncrease"));
                    metadata.HasPoolSizesKey = Regex.IsMatch(infoJson, "\"sv_poolSizesIncrease\"\\s*:", RegexOptions.IgnoreCase);

                    string iconBase64 = GetJsonString(infoJson, "icon");
                    if (!string.IsNullOrWhiteSpace(iconBase64))
                    {
                        metadata.LogoUrl = CacheLogoDataUri("data:image/png;base64," + iconBase64);
                    }
                }
                else if (isJoinCode)
                {
                    string json = DownloadStringLimited("https://servers-frontend.fivem.net/api/servers/single/" + clean, MaxServerInfoJsonBytes);
                    metadata.Name = CleanServerName(GetJsonString(json, "hostname"));
                    if (string.IsNullOrWhiteSpace(metadata.Name)) metadata.Name = CleanServerName(GetJsonString(json, "sv_projectName"));
                    metadata.Build = GetJsonString(json, "sv_enforceGameBuild");
                    metadata.PureMode = GetJsonString(json, "sv_pureLevel");
                    metadata.PoolSizesIncrease = CompactPoolSizesIncrease(GetJsonRawOrString(json, "sv_poolSizesIncrease"));
                    metadata.HasPoolSizesKey = Regex.IsMatch(json, "\"sv_poolSizesIncrease\"\\s*:", RegexOptions.IgnoreCase);

                    string iconVersion = GetJsonString(json, "iconVersion");
                    if (!string.IsNullOrWhiteSpace(iconVersion))
                    {
                        metadata.LogoUrl = CacheLogoUrl("https://servers-live.fivem.net/servers/icon/" + clean + "/" + iconVersion + ".png");
                    }
                }
                else
                {
                    string host = clean;
                    if (!host.Contains(":")) host += ":30120";

                    try
                    {
                        string dynamicJson = DownloadStringLimited("http://" + host + "/dynamic.json", 128 * 1024);
                        metadata.Name = CleanServerName(SimpleConfig.GetJsonValue(dynamicJson, "hostname", ""));
                    }
                    catch { }

                    string infoJson = DownloadStringLimited("http://" + host + "/info.json", MaxServerInfoJsonBytes);
                    if (string.IsNullOrWhiteSpace(metadata.Name)) metadata.Name = CleanServerName(GetJsonString(infoJson, "sv_projectName"));
                    if (string.IsNullOrWhiteSpace(metadata.Name)) metadata.Name = CleanServerName(GetJsonString(infoJson, "hostname"));
                    metadata.Build = GetJsonString(infoJson, "sv_enforceGameBuild");
                    metadata.PureMode = GetJsonString(infoJson, "sv_pureLevel");
                    metadata.PoolSizesIncrease = CompactPoolSizesIncrease(GetJsonRawOrString(infoJson, "sv_poolSizesIncrease"));
                    metadata.HasPoolSizesKey = Regex.IsMatch(infoJson, "\"sv_poolSizesIncrease\"\\s*:", RegexOptions.IgnoreCase);

                    string iconBase64 = GetJsonString(infoJson, "icon");
                    if (!string.IsNullOrWhiteSpace(iconBase64))
                    {
                        metadata.LogoUrl = CacheLogoDataUri("data:image/png;base64," + iconBase64);
                    }
                }
            }
            catch
            {
                return null;
            }

            return metadata;
        }

        private void ApplyServerMetadata(ServerMetadata metadata)
        {
            if (metadata == null || string.IsNullOrEmpty(metadata.ServerId)) return;

            Server target = servers.Find(s => s.Id == metadata.ServerId);
            if (target == null) return;

            bool changed = false;
            bool needsVisualRefresh = false;

            if (!string.IsNullOrWhiteSpace(metadata.Name) && IsGeneratedServerName(target.Name, target.Ip) && target.Name != metadata.Name)
            {
                target.Name = metadata.Name;
                changed = true;
            }

            if (NormalizeBuildArgument(metadata.Build).Length > 0 && target.Build != metadata.Build)
            {
                target.Build = metadata.Build;
                changed = true;
            }

            if (NormalizePureArgument(metadata.PureMode).Length > 0 && target.PureMode != metadata.PureMode)
            {
                target.PureMode = metadata.PureMode;
                changed = true;
            }

            if (metadata.HasPoolSizesKey)
            {
                string existingPool = CompactPoolSizesIncrease(target.PoolSizesIncrease);
                if (existingPool != metadata.PoolSizesIncrease)
                {
                    target.PoolSizesIncrease = metadata.PoolSizesIncrease;
                    changed = true;
                }
            }

            if (!string.IsNullOrWhiteSpace(metadata.LogoUrl))
            {
                bool logoWasMissing = !IsLogoAvailable(target.LogoUrl);
                if (target.LogoUrl != metadata.LogoUrl || logoWasMissing)
                {
                    target.LogoUrl = metadata.LogoUrl;
                    changed = true;
                    needsVisualRefresh = true;
                }
            }

            if (changed)
            {
                SaveServers();
            }

            if (changed || needsVisualRefresh)
            {
                RefreshServerList();
                if (selectedServerId == target.Id)
                {
                    detailsPanel.ShowServerDetails(target);
                }
            }
        }

        private bool IsLogoAvailable(string logoUrl)
        {
            if (string.IsNullOrWhiteSpace(logoUrl)) return false;
            try
            {
                if (logoUrl.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase)) return true;
                if (logoUrl.StartsWith("cache:", StringComparison.OrdinalIgnoreCase))
                {
                    string relative = logoUrl.Substring("cache:".Length).Replace("/", "\\");
                    string root = Path.GetFullPath(AppPaths.CacheDirectory);
                    string path = Path.GetFullPath(Path.Combine(root, relative));
                    string safeRoot = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                    return path.StartsWith(safeRoot, StringComparison.OrdinalIgnoreCase) && File.Exists(path);
                }
                if (logoUrl == "app_logo.png")
                {
                    return File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app_logo.png"));
                }
            }
            catch { }
            return false;
        }

        private string CacheLogoUrl(string url)
        {
            try
            {
                Uri uri;
                if (!TryCreateHttpsUri(url, out uri)) return "";
                byte[] bytes = DownloadBytesStrict(uri, MaxLogoBytes, 6000);
                return CacheLogoBytes(bytes);
            }
            catch
            {
                return "";
            }
        }

        private string CacheLogoDataUri(string dataUri)
        {
            try
            {
                int comma = dataUri.IndexOf(",");
                if (comma < 0) return "";
                byte[] bytes = Convert.FromBase64String(dataUri.Substring(comma + 1));
                return CacheLogoBytes(bytes);
            }
            catch
            {
                return "";
            }
        }

        private string CacheLogoBytes(byte[] bytes)
        {
            byte[] normalized = NormalizeLogoBytes(bytes);
            if (normalized.Length == 0) return "";

            string logosDir = Path.Combine(AppPaths.CacheDirectory, "logos");
            Directory.CreateDirectory(logosDir);
            string hash = ComputeSha256Hex(normalized);
            string fileName = hash + ".png";
            string path = Path.Combine(logosDir, fileName);
            if (!File.Exists(path)) File.WriteAllBytes(path, normalized);
            return "cache:logos/" + fileName;
        }

        private byte[] NormalizeLogoBytes(byte[] bytes)
        {
            try
            {
                if (bytes == null || bytes.Length == 0 || !IsSupportedImage(bytes)) return new byte[0];
                if (bytes.Length <= MaxLogoBytes) return bytes;

                using (MemoryStream input = new MemoryStream(bytes))
                using (Image img = Image.FromStream(input))
                using (Bitmap resized = new Bitmap(96, 96))
                using (Graphics g = Graphics.FromImage(resized))
                using (MemoryStream output = new MemoryStream())
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(Color.Transparent);
                    g.DrawImage(img, new Rectangle(0, 0, 96, 96));
                    resized.Save(output, System.Drawing.Imaging.ImageFormat.Png);
                    byte[] normalized = output.ToArray();
                    return normalized.Length <= MaxLogoBytes ? normalized : new byte[0];
                }
            }
            catch
            {
                return new byte[0];
            }
        }

        private bool IsSupportedImage(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 8) return false;
            return (bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) ||
                   (bytes[0] == 0xFF && bytes[1] == 0xD8);
        }

        public void SaveServers()
        {
            try
            {
                string dir = Path.GetDirectoryName(dataFilePath);
                if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(dataFilePath, SimpleJson.Serialize(servers), Encoding.UTF8);
            }
            catch { }
        }

        public ContextMenuStrip CreateServerActionMenu(Server server)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Renderer = new ToolStripProfessionalRenderer(new DarkThemeColorTable());
            menu.BackColor = Color.FromArgb(15, 16, 38);
            menu.ForeColor = Color.White;

            ToolStripMenuItem itemEdit = new ToolStripMenuItem("แก้ไขเซิร์ฟเวอร์");
            itemEdit.ForeColor = Color.White;
            itemEdit.Click += (s, e) => {
                using (ServerDialog dlg = new ServerDialog(server))
                {
                    if (dlg.ShowDialog() == DialogResult.OK)
                    {
                        Server updatedServer = dlg.ServerData;
                        int idx = servers.FindIndex(sv => sv.Id == server.Id);
                        if (idx >= 0) servers[idx] = updatedServer;
                        SaveServers();
                        RefreshServerList();
                        QueryServerStatsAsync(updatedServer);
                        StartServerMetadataRepair();
                    }
                }
            };
            menu.Items.Add(itemEdit);

            ToolStripMenuItem itemDel = new ToolStripMenuItem("ลบเซิร์ฟเวอร์");
            itemDel.ForeColor = Color.White;
            itemDel.Click += (s, e) => {
                if (CustomMessageBox.Show("คุณแน่ใจหรือไม่ที่จะลบเซิร์ฟเวอร์ " + server.Name + "?", "ยืนยันการลบ", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                {
                    servers.Remove(server);
                    if (selectedServerId == server.Id && servers.Count > 0) selectedServerId = servers[0].Id;
                    SaveServers();
                    RefreshServerList();
                }
            };
            menu.Items.Add(itemDel);
            return menu;
        }

        private GraphicsPath GetRoundedRectPath(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int diameter = radius * 2;
            path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    public static class DoubleBufferHelper
    {
        public static void EnableDoubleBuffer(Control ctrl)
        {
            var prop = ctrl.GetType().GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (prop != null)
            {
                prop.SetValue(ctrl, true, null);
            }
        }
    }
}
