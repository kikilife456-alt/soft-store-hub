using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace FiveMLauncher.UI
{
    public class DetailsPanel : Panel
    {
        public event EventHandler<Server> JoinClicked;
        public event EventHandler CloseClicked;

        private Server _server;
        private Label lblPlaceholder;

        private PictureBox pbLogo;
        private Label lblName;
        private Label lblStatus;
        private Label lblIp;
        private Label lblInfoTitle;
        private Label lblPlayersValue;
        private Label lblPingValue;
        private Label lblBuildValue;
        private Label lblPureValue;
        private Label lblInfoHint;

        private Button btnJoin;
        private Button btnCopy;
        private Button btnClose;
        private bool isJoinHovered = false;
        private bool isCopyHovered = false;

        public DetailsPanel()
        {
            this.Width = 280;
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.FromArgb(24, 25, 48); // Visual extension of selected card

            DoubleBufferHelper.EnableDoubleBuffer(this);
            InitializeComponents();
            ShowServerDetails(null);
        }

        private void InitializeComponents()
        {
            // Placeholder label when no server is selected
            lblPlaceholder = new Label();
            lblPlaceholder.Text = "เลือกเซิร์ฟเวอร์\nเพื่อดูรายละเอียดระบบ";
            lblPlaceholder.Font = DesignSystem.FontSubtitle;
            lblPlaceholder.ForeColor = DesignSystem.TextMuted;
            lblPlaceholder.TextAlign = ContentAlignment.MiddleCenter;
            lblPlaceholder.Dock = DockStyle.Fill;
            this.Controls.Add(lblPlaceholder);

            // Close Button (MDL2 'X' glyph, top-right)
            btnClose = new Button();
            btnClose.Size = new Size(28, 28);
            btnClose.Location = new Point(this.Width - 36, 12);
            btnClose.Cursor = Cursors.Hand;
            btnClose.FlatStyle = FlatStyle.Flat;
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.BackColor = Color.Transparent;

            bool isCloseHovered = false;
            btnClose.MouseEnter += (s, e) => { isCloseHovered = true; btnClose.Invalidate(); };
            btnClose.MouseLeave += (s, e) => { isCloseHovered = false; btnClose.Invalidate(); };
            btnClose.Click += (s, e) => {
                var handler = CloseClicked;
                if (handler != null) handler(this, EventArgs.Empty);
            };

            btnClose.Paint += (s, e) => {
                try
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                    using (SolidBrush textBrush = new SolidBrush(isCloseHovered ? DesignSystem.Text : DesignSystem.TextMuted))
                    using (Font mdlFont = new Font("Segoe MDL2 Assets", 9f))
                    {
                        SizeF size = e.Graphics.MeasureString("\uE10A", mdlFont);
                        e.Graphics.DrawString("\uE10A", mdlFont, textBrush, (btnClose.Width - size.Width) / 2, (btnClose.Height - size.Height) / 2);
                    }
                }
                catch
                {
                    TextRenderer.DrawText(e.Graphics, "x", DesignSystem.FontBodyBold, btnClose.ClientRectangle, DesignSystem.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            };
            this.Controls.Add(btnClose);

            // 1. HEADER SECTION
            pbLogo = new PictureBox();
            pbLogo.Size = new Size(72, 72);
            pbLogo.Location = new Point((this.Width - 72) / 2, 50);
            pbLogo.SizeMode = PictureBoxSizeMode.StretchImage;
            pbLogo.Paint += (s, e) => {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, pbLogo.Width - 1, pbLogo.Height - 1);
                using (GraphicsPath path = new GraphicsPath())
                {
                    path.AddEllipse(r);
                    pbLogo.Region = new Region(path);
                }
            };
            this.Controls.Add(pbLogo);

            lblName = new Label();
            lblName.Font = DesignSystem.FontSubtitle;
            lblName.ForeColor = DesignSystem.Text;
            lblName.Location = new Point(10, 142);
            lblName.Size = new Size(260, 48);
            lblName.TextAlign = ContentAlignment.TopCenter;
            this.Controls.Add(lblName);

            lblStatus = new Label();
            lblStatus.Font = DesignSystem.FontBodyBold;
            lblStatus.ForeColor = DesignSystem.Success;
            lblStatus.Location = new Point(10, 190);
            lblStatus.Size = new Size(260, 24);
            lblStatus.TextAlign = ContentAlignment.TopCenter;
            this.Controls.Add(lblStatus);

            lblIp = new Label();
            lblIp.Font = DesignSystem.FontCode;
            lblIp.ForeColor = DesignSystem.Secondary;
            lblIp.Location = new Point(10, 218);
            lblIp.Size = new Size(260, 24);
            lblIp.TextAlign = ContentAlignment.TopCenter;
            this.Controls.Add(lblIp);

            lblInfoTitle = new Label();
            lblInfoTitle.Text = "ข้อมูลเซิร์ฟเวอร์";
            lblInfoTitle.Font = DesignSystem.FontBodyBold;
            lblInfoTitle.ForeColor = DesignSystem.Text;
            lblInfoTitle.Location = new Point(20, 270);
            lblInfoTitle.Size = new Size(240, 22);
            this.Controls.Add(lblInfoTitle);

            lblPlayersValue = CreateMetricTile("สมาชิก", new Point(20, 302));
            lblPingValue = CreateMetricTile("Ping", new Point(144, 302));
            lblBuildValue = CreateMetricTile("Game Build", new Point(20, 366));
            lblPureValue = CreateMetricTile("Pure Mode", new Point(144, 366));

            lblInfoHint = new Label();
            lblInfoHint.Text = "ข้อมูลอัปเดตตามรอบตรวจสอบสถานะ";
            lblInfoHint.Font = DesignSystem.FontCaption;
            lblInfoHint.ForeColor = DesignSystem.TextMuted;
            lblInfoHint.Location = new Point(20, 432);
            lblInfoHint.Size = new Size(240, 34);
            this.Controls.Add(lblInfoHint);

            // 2. ACTION BUTTONS SECTION (Placed at fixed bottom coordinates to prevent overlapping)
            btnJoin = new Button();
            btnJoin.Text = "Join Server   " + DesignSystem.IconPlay;
            btnJoin.Font = new Font("Segoe MDL2 Assets", 10f, FontStyle.Bold);
            btnJoin.BackColor = DesignSystem.Primary;
            btnJoin.ForeColor = DesignSystem.Text;
            btnJoin.Size = new Size(240, 48);
            btnJoin.Location = new Point(20, 500);
            btnJoin.Cursor = Cursors.Hand;
            btnJoin.FlatStyle = FlatStyle.Flat;
            btnJoin.FlatAppearance.BorderSize = 0;
            btnJoin.FlatAppearance.MouseOverBackColor = DesignSystem.PrimaryHover;
            btnJoin.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            btnJoin.MouseEnter += (s, e) => { isJoinHovered = true; btnJoin.Invalidate(); };
            btnJoin.MouseLeave += (s, e) => { isJoinHovered = false; btnJoin.Invalidate(); };
            btnJoin.Click += (s, e) => {
                if (_server != null)
                {
                    var handler = JoinClicked;
                    if (handler != null) handler(this, _server);
                }
            };
            btnJoin.Paint += (s, e) => {
                try
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                    Rectangle r = new Rectangle(0, 0, btnJoin.Width - 1, btnJoin.Height - 1);
                    using (GraphicsPath path = GetRoundedRectPath(r, 24))
                    using (SolidBrush bgBrush = new SolidBrush(isJoinHovered ? DesignSystem.PrimaryHover : DesignSystem.Primary))
                    {
                        e.Graphics.FillPath(bgBrush, path);
                    }
                    using (SolidBrush textBrush = new SolidBrush(DesignSystem.Text))
                    {
                        e.Graphics.DrawString("Join Server", DesignSystem.FontBodyBold, textBrush, 64, (btnJoin.Height - 18) / 2);
                        e.Graphics.DrawString(DesignSystem.IconPlay, DesignSystem.FontIconM, textBrush, 154, (btnJoin.Height - 16) / 2);
                    }
                }
                catch
                {
                    TextRenderer.DrawText(e.Graphics, "Join Server", DesignSystem.FontBodyBold, btnJoin.ClientRectangle, DesignSystem.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            };
            this.Controls.Add(btnJoin);

            btnCopy = new Button();
            btnCopy.Size = new Size(240, 44);
            btnCopy.Location = new Point(20, 564);
            btnCopy.Cursor = Cursors.Hand;
            btnCopy.FlatStyle = FlatStyle.Flat;
            btnCopy.FlatAppearance.BorderSize = 1;
            btnCopy.FlatAppearance.BorderColor = DesignSystem.Border;
            btnCopy.FlatAppearance.MouseOverBackColor = DesignSystem.SurfaceHover;
            btnCopy.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            btnCopy.MouseEnter += (s, e) => { isCopyHovered = true; btnCopy.Invalidate(); };
            btnCopy.MouseLeave += (s, e) => { isCopyHovered = false; btnCopy.Invalidate(); };
            btnCopy.Click += (s, e) => {
                if (_server != null)
                {
                    Clipboard.SetText(_server.Ip);
                    MessageBox.Show("คัดลอก IP เซิร์ฟเวอร์เรียบร้อยแล้ว!", "คัดลอกสำเร็จ", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };
            btnCopy.Paint += (s, e) => {
                try
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                    Rectangle r = new Rectangle(0, 0, btnCopy.Width - 1, btnCopy.Height - 1);
                    using (GraphicsPath path = GetRoundedRectPath(r, 6))
                    using (SolidBrush bgBrush = new SolidBrush(isCopyHovered ? DesignSystem.SurfaceHover : this.BackColor))
                    using (Pen borderPen = new Pen(DesignSystem.Border, 1))
                    {
                        e.Graphics.FillPath(bgBrush, path);
                        e.Graphics.DrawPath(borderPen, path);
                    }
                    using (SolidBrush iconBrush = new SolidBrush(DesignSystem.Primary))
                    using (SolidBrush textBrush = new SolidBrush(DesignSystem.Text))
                    {
                        e.Graphics.DrawString(DesignSystem.IconCopy, DesignSystem.FontIconS, iconBrush, 40, (btnCopy.Height - 14) / 2);
                        e.Graphics.DrawString("Copy", DesignSystem.FontBodyBold, textBrush, 64, (btnCopy.Height - 18) / 2);
                    }
                }
                catch
                {
                    TextRenderer.DrawText(e.Graphics, "Copy", DesignSystem.FontBodyBold, btnCopy.ClientRectangle, DesignSystem.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            };
            this.Controls.Add(btnCopy);

            LayoutDetailsControls();
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            LayoutDetailsControls();
        }

        private void LayoutDetailsControls()
        {
            int width = Math.Max(260, this.ClientSize.Width);
            int left = 20;
            int contentWidth = Math.Max(220, width - 40);
            int tileGap = 8;
            int tileWidth = Math.Max(96, (contentWidth - tileGap) / 2);

            if (btnClose != null) btnClose.Location = new Point(width - 40, 12);
            if (pbLogo != null) pbLogo.Location = new Point((width - pbLogo.Width) / 2, 50);

            if (lblName != null)
            {
                lblName.Location = new Point(left, 142);
                lblName.Size = new Size(contentWidth, 48);
            }
            if (lblStatus != null)
            {
                lblStatus.Location = new Point(left, 190);
                lblStatus.Size = new Size(contentWidth, 24);
            }
            if (lblIp != null)
            {
                lblIp.Location = new Point(left, 218);
                lblIp.Size = new Size(contentWidth, 24);
            }
            if (lblInfoTitle != null)
            {
                lblInfoTitle.Location = new Point(left, 270);
                lblInfoTitle.Size = new Size(contentWidth, 22);
            }

            LayoutMetricTile(lblPlayersValue, new Point(left, 302), new Size(tileWidth, 54));
            LayoutMetricTile(lblPingValue, new Point(left + tileWidth + tileGap, 302), new Size(tileWidth, 54));
            LayoutMetricTile(lblBuildValue, new Point(left, 366), new Size(tileWidth, 54));
            LayoutMetricTile(lblPureValue, new Point(left + tileWidth + tileGap, 366), new Size(tileWidth, 54));

            if (lblInfoHint != null)
            {
                lblInfoHint.Location = new Point(left, 432);
                lblInfoHint.Size = new Size(contentWidth, 34);
            }

            int buttonY = Math.Max(482, this.ClientSize.Height - 132);
            if (btnJoin != null)
            {
                btnJoin.Location = new Point(left, buttonY);
                btnJoin.Size = new Size(contentWidth, 48);
            }
            if (btnCopy != null)
            {
                btnCopy.Location = new Point(left, buttonY + 64);
                btnCopy.Size = new Size(contentWidth, 44);
            }
        }

        private void LayoutMetricTile(Label valueLabel, Point location, Size size)
        {
            if (valueLabel == null || valueLabel.Parent == null) return;
            Panel tile = valueLabel.Parent as Panel;
            if (tile == null) return;
            tile.Location = location;
            tile.Size = size;
            foreach (Control child in tile.Controls)
            {
                child.Size = new Size(Math.Max(40, tile.Width - 20), child.Height);
            }
            tile.Invalidate();
        }

        public void ShowServerDetails(Server server)
        {
            this._server = server;
            if (server == null)
            {
                lblPlaceholder.Visible = true;

                pbLogo.Visible = false;
                lblName.Visible = false;
                lblStatus.Visible = false;
                lblIp.Visible = false;
                SetInfoVisible(false);
                btnJoin.Visible = false;
                btnCopy.Visible = false;
                return;
            }

            lblPlaceholder.Visible = false;

            pbLogo.Visible = true;
            lblName.Visible = true;
            lblStatus.Visible = true;
            lblIp.Visible = true;
            SetInfoVisible(true);
            btnJoin.Visible = true;
            btnCopy.Visible = true;

            lblName.Text = server.Name;
            lblIp.Text = server.Ip;

            // Set dynamic status and ping
            if (server.IsOnline)
            {
                lblStatus.Text = "● Online (" + (server.Ping >= 0 ? server.Ping.ToString() : "—") + " ms)";
                lblStatus.ForeColor = DesignSystem.Success;
            }
            else
            {
                lblStatus.Text = server.IsQuerying ? "กำลังตรวจสอบสถานะ..." : "● Offline";
                lblStatus.ForeColor = server.IsQuerying ? DesignSystem.TextMuted : DesignSystem.Error;
            }

            LoadLogo(server.LogoUrl);
            UpdateMetricValues(server);
        }

        private Label CreateMetricTile(string title, Point location)
        {
            Panel tile = new Panel();
            tile.Location = location;
            tile.Size = new Size(116, 54);
            tile.BackColor = Color.FromArgb(18, 19, 42);
            tile.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0, tile.Width - 1, tile.Height - 1);
                using (GraphicsPath path = GetRoundedRectPath(rect, 8))
                using (SolidBrush bg = new SolidBrush(tile.BackColor))
                using (Pen border = new Pen(Color.FromArgb(38, 48, 82), 1))
                {
                    e.Graphics.FillPath(bg, path);
                    e.Graphics.DrawPath(border, path);
                }
            };
            this.Controls.Add(tile);

            Label titleLabel = new Label();
            titleLabel.Text = title;
            titleLabel.Font = DesignSystem.FontCaption;
            titleLabel.ForeColor = DesignSystem.TextMuted;
            titleLabel.Location = new Point(10, 7);
            titleLabel.Size = new Size(96, 18);
            tile.Controls.Add(titleLabel);

            Label valueLabel = new Label();
            valueLabel.Text = "—";
            valueLabel.Font = DesignSystem.FontBodyBold;
            valueLabel.ForeColor = DesignSystem.Text;
            valueLabel.Location = new Point(10, 26);
            valueLabel.Size = new Size(96, 20);
            valueLabel.AutoEllipsis = true;
            tile.Controls.Add(valueLabel);

            return valueLabel;
        }

        private void SetInfoVisible(bool visible)
        {
            lblPlayersValue.Parent.Visible = visible;
            lblPingValue.Parent.Visible = visible;
            lblBuildValue.Parent.Visible = visible;
            lblPureValue.Parent.Visible = visible;
            lblInfoTitle.Visible = visible;
            lblInfoHint.Visible = visible;
        }

        private void UpdateMetricValues(Server server)
        {
            lblPlayersValue.Text = server.Clients >= 0
                ? (server.MaxClients > 0 ? server.Clients + "/" + server.MaxClients : server.Clients.ToString())
                : "ไม่ทราบ";
            lblPingValue.Text = server.Ping >= 0 ? server.Ping + " ms" : "—";
            lblBuildValue.Text = string.IsNullOrWhiteSpace(server.Build) ? "Auto" : server.Build;

            string pure = "ไม่บังคับ";
            if (server.PureMode == "1") pure = "Pure 1";
            if (server.PureMode == "2") pure = "Pure 2";
            lblPureValue.Text = pure;
        }

        private void LoadLogo(string logoUrl)
        {
            pbLogo.Image = null;
            if (string.IsNullOrEmpty(logoUrl)) logoUrl = "app_logo.png";

            try
            {
                if (logoUrl.StartsWith("data:image/"))
                {
                    string base64Data = logoUrl.Substring(logoUrl.IndexOf(",") + 1);
                    byte[] bytes = Convert.FromBase64String(base64Data);
                    using (MemoryStream ms = new MemoryStream(bytes))
                    {
                        using (Image temp = Image.FromStream(ms))
                        {
                            pbLogo.Image = new Bitmap(temp);
                        }
                    }
                }
                else if (logoUrl.StartsWith("cache:"))
                {
                    string relative = logoUrl.Substring("cache:".Length).Replace("/", "\\");
                    string cacheDir = FiveMLauncher.AppPaths.CacheDirectory;
                    string logoPath = Path.Combine(cacheDir, relative);
                    if (File.Exists(logoPath))
                    {
                        using (Image temp = Image.FromFile(logoPath))
                        {
                            pbLogo.Image = new Bitmap(temp);
                        }
                    }
                }
                else if (logoUrl == "app_logo.png")
                {
                    string logoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app_logo.png");
                    if (File.Exists(logoPath))
                    {
                        using (Image temp = Image.FromFile(logoPath))
                        {
                            pbLogo.Image = new Bitmap(temp);
                        }
                    }
                }
            }
            catch { }

            if (pbLogo.Image == null)
            {
                pbLogo.Image = CreateFallbackLogo(_server != null ? _server.Name : "SV");
            }
        }

        private Image CreateFallbackLogo(string name)
        {
            Bitmap bitmap = new Bitmap(72, 72);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0, 72, 72);
                using (LinearGradientBrush bg = new LinearGradientBrush(rect, DesignSystem.Primary, Color.FromArgb(30, 41, 59), 45f))
                {
                    g.FillEllipse(bg, rect);
                }

                string initials = GetInitials(name);
                TextRenderer.DrawText(
                    g,
                    initials,
                    DesignSystem.FontSubtitle,
                    rect,
                    Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            return bitmap;
        }

        private string GetInitials(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "SV";
            string[] parts = name.Split(new[] { ' ', '-', '|' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2) return (parts[0][0].ToString() + parts[1][0].ToString()).ToUpper();
            if (name.Length >= 2) return name.Substring(0, 2).ToUpper();
            return name.ToUpper();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            // Draw left border line
            using (Pen borderPen = new Pen(DesignSystem.Border, 1))
            {
                e.Graphics.DrawLine(borderPen, 0, 0, 0, this.Height);
            }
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
