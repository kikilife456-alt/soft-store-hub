using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace FiveMLauncher.UI
{
    public class ServerCard : Panel, IAnimatable
    {
        public Server ServerData { get; private set; }
        public bool IsSelected { get; set; }
        public bool IsDragSource { get; set; }
        public bool ShowPlayerCount { get; set; }

        public event EventHandler<Server> CardClicked;
        public event EventHandler<Server> JoinClicked;
        public event EventHandler<MouseEventArgs> DragStarted;

        private float _hoverProgress = 0f;
        private bool _isHovered = false;
        private Point _dragStartPoint;
        private Button _btnJoin;
        private Button _btnMore;
        private bool _isJoinHovered = false;
        private bool _isMoreHovered = false;

        public bool IsAnimating
        {
            get { return (_isHovered && _hoverProgress < 1f) || (!_isHovered && _hoverProgress > 0f); }
        }

        public ServerCard(Server server)
        {
            this.ServerData = server;
            this.ShowPlayerCount = true;
            this.Size = new Size(570, 96);
            this.Margin = new Padding(0, 0, 0, 10);
            this.Cursor = Cursors.Hand;
            this.AllowDrop = true; // Enable Drag & Drop reordering

            DoubleBufferHelper.EnableDoubleBuffer(this);
            AnimationManager.Instance.Register(this);

            InitializeCardEvents();
            InitializeButtons();
        }

        private void InitializeCardEvents()
        {
            this.MouseDown += (s, e) => {
                if (e.Button == MouseButtons.Left)
                {
                    _dragStartPoint = e.Location;
                }
                var handler = CardClicked;
                if (handler != null) handler(this, this.ServerData);
            };

            this.MouseMove += (s, e) => {
                if (e.Button == MouseButtons.Left)
                {
                    if (Math.Abs(e.X - _dragStartPoint.X) > 10 || Math.Abs(e.Y - _dragStartPoint.Y) > 10)
                    {
                        var dragHandler = DragStarted;
                        if (dragHandler != null) dragHandler(this, e);
                    }
                }
            };

            this.MouseEnter += (s, e) => {
                SetCardHover(true);
            };

            this.MouseLeave += (s, e) => {
                Point clientMouse = this.PointToClient(Control.MousePosition);
                if (!this.ClientRectangle.Contains(clientMouse))
                {
                    SetCardHover(false);
                }
            };

            // Route child control enter/leaves to maintain clean hover state
            Action<Control> routeHover = null;
            routeHover = (ctrl) => {
                ctrl.MouseEnter += (s, e) => {
                    SetCardHover(true);
                };
                ctrl.MouseLeave += (s, e) => {
                    Point clientMouse = this.PointToClient(Control.MousePosition);
                    if (!this.ClientRectangle.Contains(clientMouse))
                    {
                        SetCardHover(false);
                    }
                };
                ctrl.Click += (s, e) => {
                    var handler = CardClicked;
                    if (handler != null) handler(this, this.ServerData);
                };
                foreach (Control child in ctrl.Controls) routeHover(child);
            };
            routeHover(this);
        }

        private void InitializeButtons()
        {
            // Join Button
            _btnJoin = new Button();
            _btnJoin.Text = "Join";
            _btnJoin.Font = DesignSystem.FontBodyBold;
            _btnJoin.BackColor = DesignSystem.Primary;
            _btnJoin.ForeColor = DesignSystem.Text;
            _btnJoin.Size = new Size(100, 36);
            _btnJoin.Cursor = Cursors.Hand;
            _btnJoin.FlatStyle = FlatStyle.Flat;
            _btnJoin.FlatAppearance.BorderSize = 0;
            _btnJoin.FlatAppearance.MouseOverBackColor = DesignSystem.PrimaryHover;
            _btnJoin.MouseEnter += (s, e) => { _isJoinHovered = true; SetCardHover(true); _btnJoin.Invalidate(); };
            _btnJoin.MouseLeave += (s, e) => { _isJoinHovered = false; SetCardHoverFromMouse(); _btnJoin.Invalidate(); };
            _btnJoin.Click += (s, e) => {
                var handler = JoinClicked;
                if (handler != null) handler(this, ServerData);
            };

            _btnJoin.Paint += (s, e) => {
                try
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    Rectangle r = new Rectangle(0, 0, _btnJoin.Width - 1, _btnJoin.Height - 1);
                    using (GraphicsPath path = GetRoundedRectPath(r, 6))
                    using (SolidBrush bg = new SolidBrush(_isJoinHovered ? DesignSystem.PrimaryHover : DesignSystem.Primary))
                    {
                        e.Graphics.FillPath(bg, path);
                    }
                    TextRenderer.DrawText(e.Graphics, "Join", DesignSystem.FontBodyBold, _btnJoin.ClientRectangle, DesignSystem.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                catch
                {
                    TextRenderer.DrawText(e.Graphics, "Join", DesignSystem.FontBodyBold, _btnJoin.ClientRectangle, DesignSystem.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            };
            this.Controls.Add(_btnJoin);

            // More Options Button (Three Dots)
            _btnMore = new Button();
            _btnMore.Size = new Size(36, 36);
            _btnMore.Cursor = Cursors.Hand;
            _btnMore.FlatStyle = FlatStyle.Flat;
            _btnMore.FlatAppearance.BorderSize = 0;
            _btnMore.BackColor = Color.Transparent;

            _btnMore.MouseEnter += (s, e) => { _isMoreHovered = true; SetCardHover(true); _btnMore.Invalidate(); };
            _btnMore.MouseLeave += (s, e) => { _isMoreHovered = false; SetCardHoverFromMouse(); _btnMore.Invalidate(); };

            _btnMore.Click += (s, e) => {
                var parentForm = this.FindForm() as FiveMLauncher.MainForm;
                if (parentForm != null)
                {
                    var menu = parentForm.CreateServerActionMenu(ServerData);
                    menu.Show(_btnMore, new Point(0, _btnMore.Height));
                }
            };

            _btnMore.Paint += (s, e) => {
                try
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                    Rectangle r = new Rectangle(0, 0, _btnMore.Width - 1, _btnMore.Height - 1);
                    using (GraphicsPath path = GetRoundedRectPath(r, 6))
                    {
                        using (SolidBrush bgBrush = new SolidBrush(_isMoreHovered ? DesignSystem.SurfaceHover : Color.Transparent))
                        {
                            e.Graphics.FillPath(bgBrush, path);
                        }
                    }

                    using (SolidBrush textBrush = new SolidBrush(_isMoreHovered ? DesignSystem.Text : DesignSystem.TextMuted))
                    using (Font mdlFont = new Font("Segoe MDL2 Assets", 9.5f))
                    {
                        SizeF size = e.Graphics.MeasureString("\uE10C", mdlFont);
                        e.Graphics.DrawString("\uE10C", mdlFont, textBrush, (_btnMore.Width - size.Width) / 2, (_btnMore.Height - size.Height) / 2);
                    }
                }
                catch
                {
                    TextRenderer.DrawText(e.Graphics, "...", DesignSystem.FontBodyBold, _btnMore.ClientRectangle, DesignSystem.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            };
            this.Controls.Add(_btnMore);
            LayoutActionButtons();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                AnimationManager.Instance.Unregister(this);
            }
            base.Dispose(disposing);
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            LayoutActionButtons();
        }

        private void LayoutActionButtons()
        {
            if (_btnJoin != null)
            {
                _btnJoin.Location = new Point(Math.Max(250, this.Width - 160), (this.Height - _btnJoin.Height) / 2);
            }
            if (_btnMore != null)
            {
                _btnMore.Location = new Point(Math.Max(360, this.Width - 50), (this.Height - _btnMore.Height) / 2);
            }
        }

        public void StepAnimation()
        {
            float target = _isHovered ? 1f : 0f;
            _hoverProgress += (target - _hoverProgress) * 0.35f;
            if (Math.Abs(target - _hoverProgress) < 0.02f) _hoverProgress = target;
            this.Invalidate();
        }

        private void SetCardHover(bool isHovered)
        {
            if (_isHovered == isHovered) return;
            _isHovered = isHovered;
            AnimationManager.Instance.RequestAnimation();
        }

        private void SetCardHoverFromMouse()
        {
            Point clientMouse = this.PointToClient(Control.MousePosition);
            SetCardHover(this.ClientRectangle.Contains(clientMouse));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Rectangle rect = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
            using (GraphicsPath path = GetRoundedRectPath(rect, DesignSystem.CornerRadius))
            {
                // Make selected card the primary visual anchor using higher contrast colors
                Color normalBg = IsSelected ? Color.FromArgb(24, 25, 48) : Color.FromArgb(12, 13, 26);
                Color hoverBg = IsSelected ? Color.FromArgb(28, 29, 56) : Color.FromArgb(17, 18, 36);
                Color bg = LerpColor(normalBg, hoverBg, _hoverProgress);
                using (SolidBrush bgBrush = new SolidBrush(bg))
                {
                    e.Graphics.FillPath(bgBrush, path);
                }

                // Draw left vertical accent bar on selected server card
                if (IsSelected)
                {
                    using (SolidBrush barBrush = new SolidBrush(DesignSystem.Primary))
                    {
                        e.Graphics.FillRectangle(barBrush, 2, 8, 4, this.Height - 16);
                    }
                }

                // Lerp border color
                Color hoverBorder = Color.FromArgb(55, 65, 105);
                Color borderClr = IsDragSource ? DesignSystem.Primary : (IsSelected ? DesignSystem.Primary : LerpColor(DesignSystem.Border, hoverBorder, _hoverProgress));
                int borderWidth = (IsDragSource || IsSelected) ? 2 : 1;
                using (Pen borderPen = new Pen(borderClr, borderWidth))
                {
                    e.Graphics.DrawPath(borderPen, path);
                }
            }

            // Draw Logo or Initials placeholder (shifted left to X=20)
            Rectangle logoRect = new Rectangle(20, 20, 56, 56);
            Image logoImg = GetCachedLogoImage(ServerData.LogoUrl);
            if (logoImg == null)
            {
                logoImg = GetCachedLogoImage("app_logo.png");
            }
            try
            {
                if (logoImg != null)
                {
                    e.Graphics.DrawImage(logoImg, logoRect);
                }
                else
                {
                    // Draw circular background gradient
                    using (LinearGradientBrush logoBg = new LinearGradientBrush(logoRect, DesignSystem.Primary, Color.FromArgb(220, 30, 0), 45f))
                    {
                        e.Graphics.FillEllipse(logoBg, logoRect);
                    }
                    // Draw Initials
                    string initials = GetInitials(ServerData.Name);
                    using (SolidBrush textBrush = new SolidBrush(DesignSystem.Text))
                    {
                        SizeF size = e.Graphics.MeasureString(initials, DesignSystem.FontSubtitle);
                        e.Graphics.DrawString(initials, DesignSystem.FontSubtitle, textBrush, logoRect.X + (56 - size.Width) / 2, logoRect.Y + (56 - size.Height) / 2);
                    }
                }
            }
            finally
            {
                if (logoImg != null) logoImg.Dispose();
            }

            // Draw Labels centered vertically (Name, IP) (shifted left to X=92)
            int labelWidth = Math.Max(140, this.Width - 320);
            using (SolidBrush textBrush = new SolidBrush(DesignSystem.Text))
            using (SolidBrush accentBrush = new SolidBrush(DesignSystem.Primary))
            using (StringFormat trimFormat = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                // Draw Name
                e.Graphics.DrawString(ServerData.Name, DesignSystem.FontSubtitle, textBrush, new RectangleF(92, 22, labelWidth, 25), trimFormat);
                // Draw IP
                e.Graphics.DrawString(ServerData.Ip, DesignSystem.FontCode, accentBrush, new RectangleF(92, 48, labelWidth, 22), trimFormat);
            }

            // Draw Online Players Count badge before the Join button
            if (ShowPlayerCount && ServerData.Clients >= 0)
            {
                string countText = ServerData.MaxClients > 0
                    ? ServerData.Clients + " / " + ServerData.MaxClients
                    : ServerData.Clients + " online";
                Font countFont = DesignSystem.FontCaption;

                SizeF countSize = e.Graphics.MeasureString(countText, countFont);
                int badgeWidth = (int)countSize.Width + 24;
                int badgeHeight = 22;
                int badgeX = this.Width - 170 - badgeWidth;
                int badgeY = (this.Height - badgeHeight) / 2;

                Rectangle badgeRect = new Rectangle(badgeX, badgeY, badgeWidth, badgeHeight);
                using (GraphicsPath badgePath = GetRoundedRectPath(badgeRect, 4))
                {
                    using (SolidBrush bgBrush = new SolidBrush(Color.FromArgb(16, 255, 255, 255)))
                    {
                        e.Graphics.FillPath(bgBrush, badgePath);
                    }
                }

                // Draw green status dot
                using (SolidBrush dotBrush = new SolidBrush(DesignSystem.Success))
                {
                    e.Graphics.FillEllipse(dotBrush, badgeX + 8, badgeY + 7, 8, 8);
                }

                // Draw count text
                using (SolidBrush textBrush = new SolidBrush(DesignSystem.Text))
                {
                    e.Graphics.DrawString(countText, countFont, textBrush, badgeX + 20, badgeY + 4);
                }
            }
            else if (ShowPlayerCount)
            {
                // Loading or Offline
                string statusText = ServerData.IsQuerying ? "กำลังโหลด..." : "● Offline";
                Font countFont = DesignSystem.FontCaption;

                SizeF countSize = e.Graphics.MeasureString(statusText, countFont);
                int badgeWidth = (int)countSize.Width + 12;
                int badgeHeight = 22;
                int badgeX = this.Width - 170 - badgeWidth;
                int badgeY = (this.Height - badgeHeight) / 2;

                Rectangle badgeRect = new Rectangle(badgeX, badgeY, badgeWidth, badgeHeight);
                using (GraphicsPath badgePath = GetRoundedRectPath(badgeRect, 4))
                {
                    using (SolidBrush bgBrush = new SolidBrush(Color.FromArgb(10, 255, 255, 255)))
                    {
                        e.Graphics.FillPath(bgBrush, badgePath);
                    }
                }

                using (SolidBrush textBrush = new SolidBrush(ServerData.IsQuerying ? DesignSystem.TextMuted : DesignSystem.Error))
                {
                    e.Graphics.DrawString(statusText, countFont, textBrush, badgeX + 6, badgeY + 4);
                }
            }
        }

        private Image GetCachedLogoImage(string logoUrl)
        {
            if (string.IsNullOrEmpty(logoUrl)) return null;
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
                            return new Bitmap(temp);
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
                        byte[] bytes = File.ReadAllBytes(logoPath);
                        using (MemoryStream ms = new MemoryStream(bytes))
                        {
                            using (Image temp = Image.FromStream(ms))
                            {
                                return new Bitmap(temp);
                            }
                        }
                    }
                }
                else if (logoUrl == "app_logo.png")
                {
                    string logoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app_logo.png");
                    if (File.Exists(logoPath))
                    {
                        byte[] bytes = File.ReadAllBytes(logoPath);
                        using (MemoryStream ms = new MemoryStream(bytes))
                        {
                            using (Image temp = Image.FromStream(ms))
                            {
                                return new Bitmap(temp);
                            }
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        private string GetInitials(string name)
        {
            if (string.IsNullOrEmpty(name)) return "SV";
            string[] parts = name.Split(new[] { ' ', '-', '|' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2) return (parts[0][0].ToString() + parts[1][0].ToString()).ToUpper();
            if (name.Length >= 2) return name.Substring(0, 2).ToUpper();
            return name.ToUpper();
        }

        private Color LerpColor(Color c1, Color c2, float t)
        {
            int r = (int)(c1.R + (c2.R - c1.R) * t);
            int g = (int)(c1.G + (c2.G - c1.G) * t);
            int b = (int)(c1.B + (c2.B - c1.B) * t);
            int a = (int)(c1.A + (c2.A - c1.A) * t);
            return Color.FromArgb(a, r, g, b);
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
