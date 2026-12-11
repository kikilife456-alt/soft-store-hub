using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace FiveMLauncher.UI
{
    public class Sidebar : Panel
    {
        public event EventHandler<string> TabSelected;
        public event EventHandler CloseFiveMClicked;

        private Button btnNavServers;
        private Button btnNavBoost;
        private Button btnNavDiscord;
        private Button btnNavSettings;
        private Button btnNavCache;
        private Button btnCloseFiveM;

        private Label lblStatus;
        private Label lblSyncTime;
        private Label lblVersion;
        private string activeTabKey = "servers";

        public Sidebar()
        {
            this.Width = 200;
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.FromArgb(20, 10, 11, 28); // Dark translucent sidebar

            InitializeComponents();
        }

        private void InitializeComponents()
        {
            // Branding Logo Image
            PictureBox pbLogo = new PictureBox();
            pbLogo.Size = new Size(28, 28);
            pbLogo.Location = new Point(DesignSystem.SpaceM, 18);
            pbLogo.SizeMode = PictureBoxSizeMode.Zoom;
            pbLogo.BackColor = Color.Transparent;

            string logoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app_logo.png");
            if (File.Exists(logoPath))
            {
                try
                {
                    using (Image temp = Image.FromFile(logoPath))
                    {
                        pbLogo.Image = new Bitmap(temp);
                    }
                }
                catch { }
            }
            if (pbLogo.Image == null)
            {
                try
                {
                    using (Icon appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
                    {
                        if (appIcon != null)
                        {
                            pbLogo.Image = appIcon.ToBitmap();
                        }
                    }
                }
                catch { }
            }
            pbLogo.Paint += (s, e) =>
            {
                if (pbLogo.Image != null) return;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(2, 2, pbLogo.Width - 4, pbLogo.Height - 4);
                using (SolidBrush bg = new SolidBrush(DesignSystem.Primary))
                {
                    e.Graphics.FillEllipse(bg, rect);
                }
                TextRenderer.DrawText(e.Graphics, "S", DesignSystem.FontSubtitle, pbLogo.ClientRectangle, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
            this.Controls.Add(pbLogo);

            Label lblLogoText = new Label();
            lblLogoText.Font = DesignSystem.FontSubtitle;
            lblLogoText.ForeColor = DesignSystem.Text;
            lblLogoText.Text = "SOFT STORES HUB";
            lblLogoText.Location = new Point(52, 20);
            lblLogoText.Size = new Size(140, 24);
            this.Controls.Add(lblLogoText);

            // Tab Buttons
            btnNavServers = CreateNavButton("รายการเซิร์ฟเวอร์", new Point(10, 80), "servers");
            btnNavBoost = CreateNavButton("Boost FPS", new Point(10, 130), "boost");
            btnNavDiscord = CreateNavButton("Discord ร้าน", new Point(10, 180), "discord");
            btnNavCache = CreateNavButton("ล้าง Cache FiveM", new Point(10, 230), "cache");
            btnCloseFiveM = CreateCloseFiveMButton(new Point(10, 280));
            btnNavSettings = CreateNavButton("ตั้งค่า", new Point(10, 500), "settings");
            btnNavSettings.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            this.Resize += (s, e) =>
            {
                if (btnNavSettings != null)
                {
                    btnNavSettings.Location = new Point(10, Math.Max(320, this.Height - 180));
                }
            };

            // Sidebar Footer Info
            lblStatus = new Label();
            lblStatus.Text = "\uE73E Connected"; // Checked badge icon
            lblStatus.Font = DesignSystem.FontIconS;
            lblStatus.ForeColor = DesignSystem.Success;
            lblStatus.Location = new Point(DesignSystem.SpaceM, this.Height - 114);
            lblStatus.Size = new Size(180, 20);
            lblStatus.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            this.Controls.Add(lblStatus);

            lblSyncTime = new Label();
            lblSyncTime.Text = "อัปเดต: โหลดเสร็จสิ้น";
            lblSyncTime.Font = DesignSystem.FontCaption;
            lblSyncTime.ForeColor = DesignSystem.TextMuted;
            lblSyncTime.Location = new Point(DesignSystem.SpaceM, this.Height - 92);
            lblSyncTime.Size = new Size(180, 20);
            lblSyncTime.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            this.Controls.Add(lblSyncTime);

            // Version Info Footer
            lblVersion = new Label();
            lblVersion.Text = AppInfo.DisplayVersion;
            lblVersion.Font = DesignSystem.FontCaption;
            lblVersion.ForeColor = DesignSystem.TextMuted;
            lblVersion.TextAlign = ContentAlignment.MiddleCenter;
            lblVersion.Location = new Point(10, this.Height - 50);
            lblVersion.Size = new Size(180, 20);
            lblVersion.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            this.Controls.Add(lblVersion);

            // Apply default selection layout
            UpdateNavButtonsVisual();
        }

        private Button CreateNavButton(string text, Point location, string tabKey)
        {
            Button btn = new Button();
            btn.Size = new Size(180, 40);
            btn.Location = location;
            btn.Cursor = Cursors.Hand;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.UseVisualStyleBackColor = false;
            btn.BackColor = this.BackColor;
            btn.FlatAppearance.MouseOverBackColor = this.BackColor;
            btn.FlatAppearance.MouseDownBackColor = this.BackColor;
            btn.Tag = tabKey;

            bool isHovered = false;
            btn.MouseEnter += (s, e) => { isHovered = true; btn.Invalidate(); };
            btn.MouseLeave += (s, e) => { isHovered = false; btn.Invalidate(); };
            btn.Click += (s, e) => {
                SwitchTab(tabKey);
            };

            // Custom GDI+ Painting to split MDL2 icons and Segoe UI texts cleanly
            btn.Paint += (s, e) => {
                try
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                    using (SolidBrush clearBrush = new SolidBrush(this.BackColor))
                    {
                        e.Graphics.FillRectangle(clearBrush, btn.ClientRectangle);
                    }

                    Rectangle rect = new Rectangle(0, 0, btn.Width - 1, btn.Height - 1);
                    bool isActive = activeTabKey == tabKey;

                    // Fill background (subtle tint for active)
                    using (GraphicsPath path = GetRoundedRectPath(rect, 6))
                    {
                        Color bg = isActive
                            ? Color.FromArgb(29, 25, 58)
                            : (isHovered ? Color.FromArgb(18, 20, 42) : this.BackColor);
                        using (SolidBrush brush = new SolidBrush(bg))
                        {
                            e.Graphics.FillPath(brush, path);
                        }
                    }

                    // Draw left vertical active indicator line
                    if (isActive)
                    {
                        using (SolidBrush barBrush = new SolidBrush(DesignSystem.Primary))
                        {
                            e.Graphics.FillRectangle(barBrush, 2, 8, 4, btn.Height - 16);
                        }
                    }

                    string labelText = text.Trim();

                    Rectangle iconChip = new Rectangle(15, 8, 24, 24);
                    Color iconBg = isActive
                        ? Color.FromArgb(34, DesignSystem.Primary)
                        : (isHovered ? Color.FromArgb(18, 148, 163, 184) : Color.Transparent);
                    if (iconBg.A > 0)
                    {
                        using (GraphicsPath iconBgPath = GetRoundedRectPath(iconChip, 8))
                        using (SolidBrush iconBgBrush = new SolidBrush(iconBg))
                        {
                            e.Graphics.FillPath(iconBgBrush, iconBgPath);
                        }
                    }

                    Color iconColor = isActive ? DesignSystem.Primary : (isHovered ? Color.FromArgb(190, 148, 163, 184) : Color.FromArgb(120, 148, 163, 184));
                    TextRenderer.DrawText(e.Graphics, GetNavIcon(tabKey), DesignSystem.FontIconM, iconChip, iconColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

                    Rectangle textRect = new Rectangle(46, 0, btn.Width - 52, btn.Height);
                    Color textColor = isActive ? DesignSystem.Text : (isHovered ? Color.FromArgb(205, 214, 226) : DesignSystem.TextMuted);
                    TextRenderer.DrawText(e.Graphics, labelText, DesignSystem.FontBodyBold, textRect, textColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                }
                catch
                {
                    string fallback = text.Trim();
                    Rectangle textRect = new Rectangle(44, 0, btn.Width - 52, btn.Height);
                    TextRenderer.DrawText(e.Graphics, fallback, DesignSystem.FontBodyBold, textRect, DesignSystem.TextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                }
            };

            this.Controls.Add(btn);
            return btn;
        }

        private Button CreateCloseFiveMButton(Point location)
        {
            Button btn = new Button();
            btn.Text = "ปิด FiveM ทั้งหมด";
            btn.AccessibleName = "ปิด FiveM ทั้งหมด";
            btn.AccessibleDescription = "ปิด process ของ FiveM ทั้งหมดหลังจากยืนยัน";
            btn.Size = new Size(180, 40);
            btn.Location = location;
            btn.Cursor = Cursors.Hand;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.UseVisualStyleBackColor = false;
            btn.BackColor = this.BackColor;
            btn.FlatAppearance.MouseOverBackColor = this.BackColor;
            btn.FlatAppearance.MouseDownBackColor = this.BackColor;

            bool isHovered = false;
            btn.MouseEnter += (s, e) => { isHovered = true; btn.Invalidate(); };
            btn.MouseLeave += (s, e) => { isHovered = false; btn.Invalidate(); };
            btn.Click += (s, e) =>
            {
                var handler = CloseFiveMClicked;
                if (handler != null) handler(this, EventArgs.Empty);
            };

            btn.Paint += (s, e) =>
            {
                try
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                    Rectangle rect = new Rectangle(0, 0, btn.Width - 1, btn.Height - 1);
                    using (GraphicsPath path = GetRoundedRectPath(rect, 6))
                    using (SolidBrush brush = new SolidBrush(isHovered ? Color.FromArgb(75, 22, 38) : Color.FromArgb(48, 17, 30)))
                    {
                        e.Graphics.FillPath(brush, path);
                    }

                    Rectangle iconRect = new Rectangle(15, 8, 24, 24);
                    TextRenderer.DrawText(e.Graphics, "\uE7E8", DesignSystem.FontIconM, iconRect, DesignSystem.Error, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    Rectangle textRect = new Rectangle(46, 0, btn.Width - 52, btn.Height);
                    TextRenderer.DrawText(e.Graphics, "ปิด FiveM ทั้งหมด", DesignSystem.FontBodyBold, textRect, isHovered ? DesignSystem.Text : Color.FromArgb(248, 180, 190), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                }
                catch
                {
                    TextRenderer.DrawText(e.Graphics, "ปิด FiveM ทั้งหมด", DesignSystem.FontBodyBold, btn.ClientRectangle, DesignSystem.Error, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            };

            this.Controls.Add(btn);
            return btn;
        }

        private string GetNavIcon(string tabKey)
        {
            if (tabKey == "servers") return DesignSystem.IconServers;
            if (tabKey == "boost") return DesignSystem.IconBoost;
            if (tabKey == "discord") return DesignSystem.IconDiscord;
            if (tabKey == "settings") return DesignSystem.IconSettings;
            if (tabKey == "cache") return DesignSystem.IconCache;
            return DesignSystem.IconServers;
        }

        private void SwitchTab(string tabKey)
        {
            activeTabKey = tabKey;
            UpdateNavButtonsVisual();
            var handler = TabSelected;
            if (handler != null)
            {
                handler(this, tabKey);
            }
        }

        private void UpdateNavButtonsVisual()
        {
            btnNavServers.Invalidate();
            btnNavBoost.Invalidate();
            btnNavDiscord.Invalidate();
            btnNavSettings.Invalidate();
            btnNavCache.Invalidate();
        }

        public void SetActiveTab(string tabKey)
        {
            if (string.IsNullOrWhiteSpace(tabKey)) return;
            activeTabKey = tabKey;
            UpdateNavButtonsVisual();
        }

        public void SetStatusText(string status, Color color)
        {
            lblStatus.Text = status;
            lblStatus.ForeColor = color;
        }

        public void SetSyncTimeText(string text)
        {
            lblSyncTime.Text = text;
        }

        public void SetVersionText(string text)
        {
            lblVersion.Text = text;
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
}
