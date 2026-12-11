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

namespace FiveMLauncher
{
    public class ServerDialog : Form
    {
        public Server ServerData { get; private set; }

        private TextBox txtName;
        private TextBox txtIp;
        private Label lblSavingStatus;
        private Button btnSave;
        private Button btnCancel;
        private Label lblTitle;
        private bool isEditMode;

        // FiveM info.json may contain a Base64 server icon. Keep a bounded read,
        // but allow normal servers whose metadata is larger than 512 KiB.
        private const int MaxInfoJsonBytes = 4 * 1024 * 1024;
        private const int MaxLogoBytes = 128 * 1024;
        // Keep dialog-created logos in the same per-user cache that ServerCard reads.
        private static readonly string cacheDir = AppPaths.CacheDirectory;

        public ServerDialog(Server data, string defaultTitle = "")
        {
            isEditMode = data != null;
            ServerData = data ?? new Server();

            this.Text = string.IsNullOrEmpty(defaultTitle) ? "\u0e40\u0e1e\u0e34\u0e48\u0e21\u0e40\u0e0b\u0e34\u0e23\u0e4c\u0e1f\u0e40\u0e27\u0e2d\u0e23\u0e4c\u0e43\u0e2b\u0e21\u0e48" : defaultTitle;
            this.Size = isEditMode ? new Size(420, 240) : new Size(420, 200);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.None;
            this.BackColor = AppTheme.Current.Card;
            this.ForeColor = AppTheme.Current.Text;
            this.ShowInTaskbar = false;

            // Custom Title Bar
            Panel titleBar = new Panel();
            titleBar.Dock = DockStyle.Top;
            titleBar.Height = 40;
            titleBar.BackColor = AppTheme.Current.Card;

            lblTitle = new Label();
            lblTitle.Text = this.Text;
            lblTitle.ForeColor = AppTheme.Current.Text;
            lblTitle.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            lblTitle.Location = new Point(14, 11);
            lblTitle.AutoSize = true;
            titleBar.Controls.Add(lblTitle);

            // Close button (X)
            Button btnClose = new Button();
            btnClose.Text = "\uE10A";
            btnClose.Font = new Font("Segoe MDL2 Assets", 9f);
            btnClose.Size = new Size(40, 40);
            btnClose.Location = new Point(this.Width - 40, 0);
            btnClose.FlatStyle = FlatStyle.Flat;
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.BackColor = Color.Transparent;
            btnClose.ForeColor = AppTheme.Current.Muted;
            btnClose.Cursor = Cursors.Hand;
            btnClose.Click += (s, e) => this.DialogResult = DialogResult.Cancel;
            titleBar.Controls.Add(btnClose);

            this.Controls.Add(titleBar);

            int startY = 60;
            int labelX = 20;
            int inputX = 140;
            int inputWidth = 250;
            int rowSpacing = 38;

            // Form Inputs
            if (isEditMode)
            {
                txtName = CreateFormInput(inputX, startY, inputWidth);
                AddFormLabel("\u0e0a\u0e37\u0e48\u0e2d\u0e40\u0e0b\u0e34\u0e23\u0e4c\u0e1f\u0e40\u0e27\u0e2d\u0e23\u0e4c", labelX, startY);
                AddPlaceholder(txtName, "\u0e40\u0e27\u0e49\u0e19\u0e27\u0e48\u0e32\u0e07\u0e44\u0e27\u0e49\u0e40\u0e1e\u0e37\u0e48\u0e2d\u0e14\u0e36\u0e07\u0e0a\u0e37\u0e48\u0e2d\u0e2d\u0e31\u0e15\u0e42\u0e19\u0e21\u0e31\u0e15\u0e34");
                this.Controls.Add(txtName);
                startY += rowSpacing;
            }

            // Server IP/Code
            AddFormLabel("IP SERVER *", labelX, startY);
            txtIp = CreateFormInput(inputX, startY, inputWidth);
            AddPlaceholder(txtIp, "\u0e40\u0e0a\u0e48\u0e19 127.0.0.1:30120, oax8plx \u0e2b\u0e23\u0e37\u0e2d https://play.whatcity.co.th/training1");
            this.Controls.Add(txtIp);

            // Saving status indicator
            startY += 30;
            lblSavingStatus = new Label();
            lblSavingStatus.Text = "";
            lblSavingStatus.ForeColor = AppTheme.Current.Accent;
            lblSavingStatus.Font = new Font("Segoe UI", 8.5f, FontStyle.Italic);
            lblSavingStatus.Location = new Point(inputX, startY);
            lblSavingStatus.Size = new Size(inputWidth, 18);
            this.Controls.Add(lblSavingStatus);

            // Bottom controls
            btnSave = new Button();
            btnSave.Text = "\u0e1a\u0e31\u0e19\u0e17\u0e36\u0e01\u0e02\u0e49\u0e2d\u0e21\u0e39\u0e25";
            btnSave.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            btnSave.BackColor = AppTheme.Current.Accent;
            btnSave.ForeColor = GetReadableTextColor(AppTheme.Current.Accent);
            btnSave.FlatStyle = FlatStyle.Flat;
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Size = new Size(110, 32);
            btnSave.Location = new Point(this.Width - 130, this.Height - 48);
            btnSave.Cursor = Cursors.Hand;
            btnSave.Click += BtnSave_Click;

            // Rounded Save Button
            btnSave.Paint += (s, e) => {
                try
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    Rectangle rect = new Rectangle(0, 0, btnSave.Width - 1, btnSave.Height - 1);
                    using (GraphicsPath path = GetRoundedRectPath(rect, 4))
                    using (SolidBrush bgBrush = new SolidBrush(btnSave.BackColor))
                    {
                        e.Graphics.FillPath(bgBrush, path);
                    }
                    TextRenderer.DrawText(e.Graphics, btnSave.Text, btnSave.Font, btnSave.ClientRectangle, btnSave.ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                catch
                {
                    TextRenderer.DrawText(e.Graphics, btnSave.Text, btnSave.Font, btnSave.ClientRectangle, btnSave.ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            };

            btnCancel = new Button();
            btnCancel.Text = "\u0e22\u0e01\u0e40\u0e25\u0e34\u0e01";
            btnCancel.Font = new Font("Segoe UI", 9f);
            btnCancel.BackColor = AppTheme.Current.Button;
            btnCancel.ForeColor = GetReadableTextColor(AppTheme.Current.Button);
            btnCancel.FlatStyle = FlatStyle.Flat;
            btnCancel.FlatAppearance.BorderSize = 0;
            btnCancel.Size = new Size(90, 32);
            btnCancel.Location = new Point(this.Width - 230, this.Height - 48);
            btnCancel.Cursor = Cursors.Hand;
            btnCancel.Click += (s, e) => this.DialogResult = DialogResult.Cancel;

            btnCancel.Paint += (s, e) => {
                try
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    Rectangle rect = new Rectangle(0, 0, btnCancel.Width - 1, btnCancel.Height - 1);
                    using (GraphicsPath path = GetRoundedRectPath(rect, 4))
                    using (SolidBrush bgBrush = new SolidBrush(btnCancel.BackColor))
                    {
                        e.Graphics.FillPath(bgBrush, path);
                    }
                    TextRenderer.DrawText(e.Graphics, btnCancel.Text, btnCancel.Font, btnCancel.ClientRectangle, btnCancel.ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                catch
                {
                    TextRenderer.DrawText(e.Graphics, btnCancel.Text, btnCancel.Font, btnCancel.ClientRectangle, btnCancel.ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            };

            this.Controls.Add(btnSave);
            this.Controls.Add(btnCancel);

            LoadServerData();
        }

        private void AddFormLabel(string text, int x, int y)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.ForeColor = AppTheme.Current.Text;
            lbl.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            lbl.Location = new Point(x, y + 3);
            lbl.Size = new Size(115, 20);
            this.Controls.Add(lbl);
        }

        private TextBox CreateFormInput(int x, int y, int width)
        {
            TextBox txt = new TextBox();
            txt.BackColor = AppTheme.Current.Input;
            txt.ForeColor = AppTheme.Current.Text;
            txt.BorderStyle = BorderStyle.FixedSingle;
            txt.Font = new Font("Segoe UI", 9.5f);
            txt.Location = new Point(x, y);
            txt.Size = new Size(width, 28);
            return txt;
        }

        private void AddPlaceholder(TextBox txt, string placeholderText)
        {
            Label watermark = new Label();
            watermark.Text = placeholderText;
            watermark.ForeColor = AppTheme.Current.Muted;
            watermark.BackColor = AppTheme.Current.Input;
            watermark.Font = new Font("Segoe UI", 8.5f, FontStyle.Italic);
            watermark.Location = new Point(txt.Location.X + 6, txt.Location.Y + 4);
            watermark.Size = new Size(txt.Width - 12, txt.Height - 8);
            watermark.Cursor = Cursors.IBeam;
            watermark.Click += (s, e) => txt.Focus();

            txt.GotFocus += (s, e) => watermark.Visible = false;
            txt.LostFocus += (s, e) => { if (string.IsNullOrEmpty(txt.Text)) watermark.Visible = true; };

            this.Controls.Add(watermark);
            watermark.BringToFront();

            txt.Tag = watermark;
        }

        private Color GetReadableTextColor(Color background)
        {
            int brightness = ((background.R * 299) + (background.G * 587) + (background.B * 114)) / 1000;
            return brightness > 155 ? Color.FromArgb(24, 26, 32) : Color.White;
        }

        private void LoadServerData()
        {
            if (txtName != null) txtName.Text = ServerData.Name;
            txtIp.Text = ServerData.Ip;

            if (txtName != null && !string.IsNullOrEmpty(txtName.Text) && txtName.Tag != null) ((Label)txtName.Tag).Visible = false;
            if (!string.IsNullOrEmpty(txtIp.Text) && txtIp.Tag != null) ((Label)txtIp.Tag).Visible = false;
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            string name = isEditMode ? txtName.Text.Trim() : "";
            string ip = txtIp.Text.Trim();

            if (string.IsNullOrEmpty(ip))
            {
                CustomMessageBox.Show("\u0e01\u0e23\u0e38\u0e13\u0e32\u0e01\u0e23\u0e2d\u0e01 [IP SERVER] \u0e14\u0e49\u0e27\u0e22\u0e04\u0e23\u0e31\u0e1a \u0e2a\u0e48\u0e27\u0e19\u0e0a\u0e37\u0e48\u0e2d server \u0e40\u0e27\u0e49\u0e19\u0e27\u0e48\u0e32\u0e07\u0e40\u0e1e\u0e37\u0e48\u0e2d\u0e14\u0e36\u0e07\u0e2d\u0e31\u0e15\u0e42\u0e19\u0e21\u0e31\u0e15\u0e34\u0e44\u0e14\u0e49", "\u0e01\u0e23\u0e2d\u0e01\u0e02\u0e49\u0e2d\u0e21\u0e39\u0e25\u0e44\u0e21\u0e48\u0e04\u0e23\u0e1a\u0e16\u0e49\u0e27\u0e19", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            btnSave.Enabled = false;
            btnCancel.Enabled = false;
            lblSavingStatus.Text = "\u0e01\u0e33\u0e25\u0e31\u0e07\u0e1a\u0e31\u0e19\u0e17\u0e36\u0e01\u0e41\u0e25\u0e30\u0e40\u0e15\u0e23\u0e35\u0e22\u0e21\u0e40\u0e02\u0e49\u0e32\u0e40\u0e25\u0e48\u0e19\u0e14\u0e48\u0e27\u0e19...";
            this.Cursor = Cursors.WaitCursor;

            // Fetch build & pure mode silently in background
            System.Threading.ThreadPool.QueueUserWorkItem(state =>
            {
                DetectAndSave(name, ip);
            });
        }

        private void DetectAndSave(string name, string ip)
        {
            string clean;
            bool isJoinCode;
            bool isWebUrl;
            string validationError;
            if (!TryNormalizeAddress(ip, out clean, out isJoinCode, out isWebUrl, out validationError))
            {
                this.Invoke((MethodInvoker)delegate
                {
                    this.Cursor = Cursors.Default;
                    btnSave.Enabled = true;
                    btnCancel.Enabled = true;
                    lblSavingStatus.Text = "";
                    CustomMessageBox.Show(validationError, "IP SERVER \u0e44\u0e21\u0e48\u0e16\u0e39\u0e01\u0e15\u0e49\u0e2d\u0e07", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                });
                return;
            }

            string storedAddress = clean;

            // Resolve a web connect URL for metadata, but keep the URL itself in the saved server entry.
            // This matters because the destination join code may change later.
            if (isWebUrl)
            {
                string resolvedCode;
                if (TryResolveWebUrl(clean, out resolvedCode))
                {
                    clean = resolvedCode;
                    isJoinCode = true;
                }
            }

            string targetUrl = "";

            if (isWebUrl)
            {
                targetUrl = BuildWebEndpoint(storedAddress, "info.json");
            }
            else if (isJoinCode)
            {
                targetUrl = "https://servers-frontend.fivem.net/api/servers/single/" + clean;
            }
            else if (!isWebUrl)
            {
                string host = clean;
                if (!host.Contains(":"))
                {
                    host += ":30120";
                }
                targetUrl = "http://" + host + "/info.json";
            }

            string build = "";
            string pureLevel = "None";
            string poolSizes = "";
            string logoUrl = "";
            string detectedName = "";

            bool fetchFailed = false;
            try
            {
                if (isWebUrl)
                {
                    try
                    {
                        string dynamicJson = DownloadStringLimited(BuildWebEndpoint(storedAddress, "dynamic.json"), 128 * 1024);
                        detectedName = CleanServerName(SimpleConfig.GetJsonValue(dynamicJson, "hostname", ""));
                    }
                    catch { }
                }
                else if (!isJoinCode)
                {
                    try
                    {
                        string dynamicHost = clean;
                        if (!dynamicHost.Contains(":")) dynamicHost += ":30120";
                        string dynamicJson = DownloadStringLimited("http://" + dynamicHost + "/dynamic.json", 128 * 1024);
                        detectedName = CleanServerName(SimpleConfig.GetJsonValue(dynamicJson, "hostname", ""));
                    }
                    catch { }
                }

                if (!string.IsNullOrWhiteSpace(targetUrl))
                {
                    HttpWebRequest request = (HttpWebRequest)WebRequest.Create(targetUrl);
                    request.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36";
                    request.Timeout = 3000;

                    using (WebResponse response = request.GetResponse())
                    using (Stream stream = response.GetResponseStream())
                    {
                        if (response.ContentLength > MaxInfoJsonBytes) throw new InvalidOperationException("Server info is too large.");
                        byte[] jsonBytes = ReadStreamLimited(stream, MaxInfoJsonBytes);
                        string json = Encoding.UTF8.GetString(jsonBytes);
                        poolSizes = CompactPoolSizesIncrease(SimpleConfig.GetJsonRawOrString(json, "sv_poolSizesIncrease"));

                        if (isJoinCode && !isWebUrl)
                        {
                            detectedName = CleanServerName(SimpleConfig.GetJsonValue(json, "hostname", ""));

                            Match mBuild = Regex.Match(json, @"""sv_enforceGameBuild""\s*:\s*""([^""]*)""");
                            if (mBuild.Success) build = mBuild.Groups[1].Value;

                            Match mPure = Regex.Match(json, @"""sv_pureLevel""\s*:\s*""([^""]*)""");
                            if (mPure.Success) pureLevel = mPure.Groups[1].Value;

                            Match mIcon = Regex.Match(json, @"""iconVersion""\s*:\s*""?([^"",""\}]*)""?");
                            if (mIcon.Success && !string.IsNullOrEmpty(mIcon.Groups[1].Value))
                            {
                                logoUrl = CacheLogoUrl("https://servers-live.fivem.net/servers/icon/" + clean + "/" + mIcon.Groups[1].Value + ".png");
                            }
                        }
                        else
                        {
                            Match mBuild = Regex.Match(json, @"""sv_enforceGameBuild""\s*:\s*""([^""]*)""");
                            if (mBuild.Success) build = mBuild.Groups[1].Value;

                            Match mPure = Regex.Match(json, @"""sv_pureLevel""\s*:\s*""([^""]*)""");
                            if (mPure.Success) pureLevel = mPure.Groups[1].Value;

                            if (string.IsNullOrEmpty(detectedName))
                            {
                                Match mProjectName = Regex.Match(json, @"""sv_projectName""\s*:\s*""([^""]*)""");
                                if (mProjectName.Success) detectedName = CleanServerName(mProjectName.Groups[1].Value);
                            }
                            if (string.IsNullOrEmpty(detectedName))
                            {
                                Match mHostname = Regex.Match(json, @"""hostname""\s*:\s*""([^""]*)""");
                                if (mHostname.Success) detectedName = CleanServerName(mHostname.Groups[1].Value);
                            }

                            Match mIcon = Regex.Match(json, @"""icon""\s*:\s*""([^""]*)""");
                            if (mIcon.Success && !string.IsNullOrEmpty(mIcon.Groups[1].Value))
                            {
                                logoUrl = CacheLogoDataUri("data:image/png;base64," + mIcon.Groups[1].Value);
                            }
                        }
                    }
                }
            }
            catch
            {
                fetchFailed = true;
                build = ServerData.Build;
                pureLevel = ServerData.PureMode;
                poolSizes = ServerData.PoolSizesIncrease;
                logoUrl = ServerData.LogoUrl;
            }

            if (pureLevel != "1" && pureLevel != "2")
            {
                pureLevel = "None";
            }

            // Save values silently
            ServerData.Name = string.IsNullOrWhiteSpace(name) ? (!string.IsNullOrWhiteSpace(detectedName) ? detectedName : clean) : name;
            ServerData.Ip = isWebUrl ? storedAddress : ip;
            ServerData.Build = build;
            ServerData.PureMode = pureLevel;
            ServerData.PoolSizesIncrease = poolSizes;
            ServerData.LogoUrl = logoUrl;

            // Return to UI thread
            this.Invoke((MethodInvoker)delegate
            {
                this.Cursor = Cursors.Default;
                if (fetchFailed && !isJoinCode && !isWebUrl)
                {
                    CustomMessageBox.Show(
                        "\u0e23\u0e31\u0e19\u0e40\u0e0a\u0e2d\u0e23\u0e4c\u0e44\u0e21\u0e48\u0e2a\u0e32\u0e21\u0e32\u0e23\u0e16\u0e14\u0e36\u0e07\u0e0a\u0e37\u0e48\u0e2d\u0e41\u0e25\u0e02\u0e49\u0e2d\u0e21\u0e39\u0e25\u0e02\u0e2d\u0e07\u0e44\u0e14\u0e1e\u0e35\u0e19\u0e35\u0e49\u0e44\u0e14\u0e49\u0e42\u0e14\u0e22\u0e15\u0e23\u0e07\n\n\u0e40\u0e0b\u0e34\u0e23\u0e4c\u0e1f\u0e40\u0e27\u0e2d\u0e23\u0e4c\u0e1b\u0e25\u0e32\u0e22\u0e17\u0e32\u0e07\u0e2d\u0e32\u0e08\u0e40\u0e1b\u0e34\u0e14\u0e01\u0e32\u0e23\u0e1b\u0e49\u0e2d\u0e01\u0e01\u0e31\u0e19\u0e01\u0e32\u0e23\u0e14\u0e36\u0e07\u0e02\u0e49\u0e2d\u0e21\u0e39\u0e25\u0e1c\u0e48\u0e32\u0e19 IP \u0e15\u0e23\u0e07 (Firewall/IP Block)\n\n\u0e41\u0e19\u0e30\u0e19\u0e33\u0e43\u0e2b\u0e49\u0e01\u0e23\u0e2d\u0e01\u0e14\u0e49\u0e27\u0e22 Join Code (cfx.re/join/xxxxxx) \u0e40\u0e1e\u0e37\u0e48\u0e2d\u0e41\u0e2a\u0e14\u0e07\u0e02\u0e49\u0e2d\u0e21\u0e39\u0e25\u0e41\u0e25\u0e40\u0e02\u0e49\u0e32\u0e40\u0e0a\u0e37\u0e48\u0e2d\u0e21\u0e15\u0e48\u0e2d\u0e44\u0e14\u0e49\u0e2a\u0e33\u0e40\u0e23\u0e4c\u0e08 100% \u0e04\u0e23\u0e31\u0e1a",
                        "\u0e14\u0e36\u0e07\u0e02\u0e49\u0e2d\u0e21\u0e39\u0e25\u0e40\u0e0b\u0e34\u0e23\u0e4c\u0e1f\u0e40\u0e27\u0e2d\u0e23\u0e4c\u0e44\u0e21\u0e48\u0e2a\u0e33\u0e40\u0e23\u0e4c\u0e08",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
                this.DialogResult = DialogResult.OK;
                this.Close();
            });
        }

        private bool TryNormalizeAddress(string ip, out string clean, out bool isJoinCode, out bool isWebUrl, out string error)
        {
            clean = "";
            isJoinCode = false;
            isWebUrl = false;
            error = "";

            if (string.IsNullOrWhiteSpace(ip))
            {
                error = "\u0e01\u0e23\u0e38\u0e13\u0e32\u0e01\u0e23\u0e2d\u0e01 IP SERVER";
                return false;
            }

            clean = ip.Trim();
            clean = Regex.Replace(clean, @"^fivem://connect/", "", RegexOptions.IgnoreCase);
            clean = Regex.Replace(clean, @"^https?://cfx\.re/join/", "", RegexOptions.IgnoreCase);
            clean = Regex.Replace(clean, @"^cfx\.re/join/", "", RegexOptions.IgnoreCase);
            if (clean.EndsWith("/")) clean = clean.Substring(0, clean.Length - 1);

            if (Regex.IsMatch(clean, @"[\s""'`<>\\]") || clean.Contains("#") || clean.Contains("@"))
            {
                error = "IP SERVER \u0e21\u0e35\u0e2d\u0e31\u0e01\u0e06\u0e23\u0e30\u0e17\u0e35\u0e48\u0e44\u0e21\u0e48\u0e1b\u0e25\u0e2d\u0e14\u0e20\u0e31\u0e22";
                return false;
            }

            if (Regex.IsMatch(clean, @"^[A-Za-z0-9]{3,12}$") && !clean.Contains(".") && !clean.Contains(":"))
            {
                isJoinCode = true;
                return true;
            }

            // Accept web URLs (http/https) - will be resolved to join code later
            if (Regex.IsMatch(clean, @"^https?://", RegexOptions.IgnoreCase))
            {
                isWebUrl = true;
                return true;
            }

            if (clean.Contains("/"))
            {
                error = "\u0e01\u0e23\u0e38\u0e13\u0e32\u0e01\u0e23\u0e2d\u0e01\u0e40\u0e09\u0e1e\u0e32\u0e20 hostname/IP \u0e41\u0e25\u0e20 port \u0e40\u0e17\u0e48\u0e32\u0e19\u0e31\u0e49\u0e19";
                return false;
            }

            string host = clean;
            string portText = "";
            if (clean.StartsWith("["))
            {
                int end = clean.IndexOf("]");
                if (end <= 1)
                {
                    error = "IPv6 \u0e44\u0e21\u0e48\u0e16\u0e39\u0e01\u0e15\u0e49\u0e2d\u0e07";
                    return false;
                }
                host = clean.Substring(1, end - 1);
                if (clean.Length > end + 1)
                {
                    if (clean[end + 1] != ':')
                    {
                        error = "\u0e23\u0e39\u0e1b\u0e41\u0e1a\u0e1a port \u0e44\u0e21\u0e48\u0e16\u0e39\u0e01\u0e15\u0e49\u0e2d\u0e07";
                        return false;
                    }
                    portText = clean.Substring(end + 2);
                }
            }
            else
            {
                int colonCount = 0;
                foreach (char c in clean) if (c == ':') colonCount++;
                if (colonCount == 1)
                {
                    int idx = clean.LastIndexOf(":");
                    host = clean.Substring(0, idx);
                    portText = clean.Substring(idx + 1);
                }
                else if (colonCount > 1)
                {
                    host = clean;
                }
            }

            if (string.IsNullOrEmpty(host) || Uri.CheckHostName(host) == UriHostNameType.Unknown)
            {
                error = "hostname/IP \u0e44\u0e21\u0e48\u0e16\u0e39\u0e01\u0e15\u0e49\u0e2d\u0e07";
                return false;
            }

            if (!string.IsNullOrEmpty(portText))
            {
                int port;
                if (!int.TryParse(portText, out port) || port < 1 || port > 65535)
                {
                    error = "port \u0e15\u0e49\u0e2d\u0e07\u0e2d\u0e22\u0e39\u0e48\u0e23\u0e30\u0e2b\u0e27\u0e48\u0e32\u0e07 1-65535";
                    return false;
                }
            }

            return true;
        }

        private bool TryResolveWebUrl(string url, out string joinCode)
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
                    request.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36";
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

        private string BuildWebEndpoint(string target, string endpoint)
        {
            Uri baseUri;
            if (!Uri.TryCreate(target, UriKind.Absolute, out baseUri) ||
                (baseUri.Scheme != Uri.UriSchemeHttp && baseUri.Scheme != Uri.UriSchemeHttps) ||
                string.IsNullOrWhiteSpace(baseUri.Host))
            {
                throw new InvalidOperationException("Web connect URL \u0e44\u0e21\u0e48\u0e16\u0e39\u0e01\u0e15\u0e49\u0e2d\u0e07");
            }

            string cleanEndpoint = (endpoint ?? "").Trim().TrimStart('/');
            if (cleanEndpoint.Length == 0) throw new InvalidOperationException("Web endpoint \u0e44\u0e21\u0e48\u0e16\u0e39\u0e01\u0e15\u0e49\u0e2d\u0e07");

            UriBuilder builder = new UriBuilder(baseUri);
            builder.Path = baseUri.AbsolutePath.TrimEnd('/') + "/" + cleanEndpoint;
            builder.Query = "";
            builder.Fragment = "";
            return builder.Uri.AbsoluteUri;
        }

        private string CompactPoolSizesIncrease(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 512) return "";
            string trimmed = value.Trim();

            if (Regex.IsMatch(trimmed, @"^[A-Za-z0-9_]+\s*:\s*\d{1,6}(\s*,\s*[A-Za-z0-9_]+\s*:\s*\d{1,6})*$"))
            {
                return Regex.Replace(trimmed, @"\s+", "");
            }

            MatchCollection matches = Regex.Matches(trimmed, @"""([A-Za-z0-9_]+)""\s*:\s*(\d{1,6})");
            if (matches.Count == 0) return "";

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < matches.Count; i++)
            {
                if (i > 0) sb.Append(",");
                sb.Append(matches[i].Groups[1].Value).Append(":").Append(matches[i].Groups[2].Value);
            }
            return sb.ToString();
        }

        private string CleanServerName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            string clean = Regex.Replace(name, @"\^[0-9A-Fa-f]", "");
            clean = Regex.Replace(clean, @"\s+", " ").Trim();
            return clean;
        }

        private string DownloadStringLimited(string url, int maxBytes)
        {
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36";
            request.Timeout = 3000;
            using (WebResponse response = request.GetResponse())
            using (Stream stream = response.GetResponseStream())
            {
                if (response.ContentLength > maxBytes) throw new InvalidOperationException("Response is too large.");
                return Encoding.UTF8.GetString(ReadStreamLimited(stream, maxBytes));
            }
        }

        private byte[] ReadStreamLimited(Stream stream, int maxBytes)
        {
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

        private string CacheLogoUrl(string url)
        {
            try
            {
                Uri uri;
                if (!Uri.TryCreate(url, UriKind.Absolute, out uri) ||
                    uri.Scheme != Uri.UriSchemeHttps ||
                    !string.Equals(uri.Host, "servers-live.fivem.net", StringComparison.OrdinalIgnoreCase))
                {
                    return "";
                }

                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(uri);
                request.UserAgent = "SoftStoresHub/" + AppInfo.CurrentVersion;
                request.Timeout = 6000;
                request.ReadWriteTimeout = 6000;

                using (WebResponse response = request.GetResponse())
                using (Stream stream = response.GetResponseStream())
                {
                    return CacheLogoBytes(ReadStreamLimited(stream, MaxLogoBytes));
                }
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
                string base64Data = dataUri.Substring(comma + 1);
                return CacheLogoBytes(Convert.FromBase64String(base64Data));
            }
            catch
            {
                return "";
            }
        }

        private string CacheLogoBytes(byte[] bytes)
        {
            try
            {
                byte[] normalized = NormalizeLogoBytes(bytes);
                if (normalized.Length == 0) return "";

                string logosDir = Path.Combine(cacheDir, "logos");
                Directory.CreateDirectory(logosDir);
                string fileName = ComputeSha256(normalized) + ".png";
                string path = Path.Combine(logosDir, fileName);
                if (!File.Exists(path)) File.WriteAllBytes(path, normalized);
                return "cache:logos/" + fileName;
            }
            catch
            {
                return "";
            }
        }

        private bool IsSupportedImage(byte[] bytes)
        {
            if (bytes.Length < 8) return false;
            return (bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) ||
                   (bytes[0] == 0xFF && bytes[1] == 0xD8);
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

        private string ComputeSha256(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes);
                StringBuilder sb = new StringBuilder();
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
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

    public static class SimpleConfig
    {
        public static string GetJsonRawOrString(string json, string key)
        {
            if (string.IsNullOrWhiteSpace(json)) return "";

            Match stringMatch = Regex.Match(
                json,
                @"""" + Regex.Escape(key) + @"""\s*:\s*""((?:\\.|[^""\\])*)""",
                RegexOptions.IgnoreCase);
            if (stringMatch.Success)
            {
                return UnescapeJsonString(stringMatch.Groups[1].Value);
            }

            Match objectMatch = Regex.Match(
                json,
                @"""" + Regex.Escape(key) + @"""\s*:\s*(\{[^{}]*\})",
                RegexOptions.IgnoreCase);
            return objectMatch.Success ? objectMatch.Groups[1].Value.Trim() : "";
        }

        private static string UnescapeJsonString(string value)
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

        public static string GetJsonValue(string json, string key, string defaultValue)
        {
            if (string.IsNullOrWhiteSpace(json)) return defaultValue;
            Match m = Regex.Match(json, @"""" + Regex.Escape(key) + @"""\s*:\s*""([^""]*)""", RegexOptions.IgnoreCase);
            if (m.Success) return m.Groups[1].Value;
            Match mNum = Regex.Match(json, @"""" + Regex.Escape(key) + @"""\s*:\s*(\d+)", RegexOptions.IgnoreCase);
            if (mNum.Success) return mNum.Groups[1].Value;
            return defaultValue;
        }

        public static bool GetJsonBool(string json, string key, bool fallback)
        {
            if (string.IsNullOrWhiteSpace(json)) return fallback;
            Match m = Regex.Match(json, @"""" + Regex.Escape(key) + @"""\s*:\s*(true|false)", RegexOptions.IgnoreCase);
            if (m.Success) return bool.Parse(m.Groups[1].Value);
            return fallback;
        }

        public static int GetJsonInt(string json, string key, int fallback)
        {
            if (string.IsNullOrWhiteSpace(json)) return fallback;
            Match m = Regex.Match(json, @"""" + Regex.Escape(key) + @"""\s*:\s*(\d+)", RegexOptions.IgnoreCase);
            int v;
            if (m.Success && int.TryParse(m.Groups[1].Value, out v)) return v;
            return fallback;
        }

        public static string Escape(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t");
        }
    }

    public static class SimpleJson
    {
        public static string GetValue(string json, string key)
        {
            return SimpleConfig.GetJsonValue(json, key, "");
        }

        public static string Serialize(List<Server> servers)
        {
            if (servers == null) return "[]";
            StringBuilder sb = new StringBuilder();
            sb.Append("[\n");
            for (int i = 0; i < servers.Count; i++)
            {
                Server s = servers[i];
                sb.Append("  {\n");
                sb.Append("    \"Id\": \"").Append(SimpleConfig.Escape(s.Id)).Append("\",\n");
                sb.Append("    \"Name\": \"").Append(SimpleConfig.Escape(s.Name)).Append("\",\n");
                sb.Append("    \"Ip\": \"").Append(SimpleConfig.Escape(s.Ip)).Append("\",\n");
                sb.Append("    \"Build\": \"").Append(SimpleConfig.Escape(s.Build)).Append("\",\n");
                sb.Append("    \"PureMode\": \"").Append(SimpleConfig.Escape(s.PureMode)).Append("\",\n");
                sb.Append("    \"PoolSizesIncrease\": \"").Append(SimpleConfig.Escape(s.PoolSizesIncrease)).Append("\",\n");
                sb.Append("    \"LogoUrl\": \"").Append(SimpleConfig.Escape(s.LogoUrl)).Append("\"\n");
                sb.Append("  }");
                if (i < servers.Count - 1) sb.Append(",");
                sb.Append("\n");
            }
            sb.Append("]");
            return sb.ToString();
        }

        public static List<Server> Deserialize(string json)
        {
            List<Server> list = new List<Server>();
            if (string.IsNullOrWhiteSpace(json)) return list;

            MatchCollection matches = Regex.Matches(json, @"\{[^{}]*\}");
            foreach (Match m in matches)
            {
                string block = m.Value;
                Server s = new Server();
                s.Id = SimpleConfig.GetJsonValue(block, "Id", Guid.NewGuid().ToString());
                s.Name = SimpleConfig.GetJsonValue(block, "Name", "");
                s.Ip = SimpleConfig.GetJsonValue(block, "Ip", "");
                s.Build = SimpleConfig.GetJsonValue(block, "Build", "");
                s.PureMode = SimpleConfig.GetJsonValue(block, "PureMode", "");
                s.PoolSizesIncrease = SimpleConfig.GetJsonValue(block, "PoolSizesIncrease", "");
                s.LogoUrl = SimpleConfig.GetJsonValue(block, "LogoUrl", "");
                if (!string.IsNullOrEmpty(s.Ip)) list.Add(s);
            }
            return list;
        }
    }

    public class CustomMessageBoxForm : Form
    {
        private Label lblCaption;
        private Label lblMessage;
        private Label lblIcon;
        private Button btnClose;
        private Panel footerPanel;
        private MessageBoxButtons buttons;

        public CustomMessageBoxForm(string messageText, string captionText, MessageBoxButtons msgButtons, MessageBoxIcon icon)
        {
            buttons = msgButtons;

            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.CenterParent;
            this.ShowInTaskbar = false;
            this.BackColor = AppTheme.Current.Surface;
            this.Size = new Size(440, 180);

            // Compute message size dynamically
            int textHeight = 40;
            using (Graphics g = this.CreateGraphics())
            {
                SizeF size = g.MeasureString(messageText, new Font("Segoe UI", 9.5f), 340);
                textHeight = Math.Max(40, (int)Math.Ceiling(size.Height));
            }
            this.Height = 110 + textHeight + 52;

            // Header/Title bar
            Panel titleBar = new Panel();
            titleBar.Dock = DockStyle.Top;
            titleBar.Height = 40;
            titleBar.BackColor = AppTheme.Current.Background;

            lblCaption = new Label();
            lblCaption.Text = string.IsNullOrEmpty(captionText) ? "\u0e41\u0e08\u0e49\u0e07\u0e40\u0e15\u0e37\u0e2d\u0e19" : captionText;
            lblCaption.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            lblCaption.ForeColor = AppTheme.Current.Accent;
            lblCaption.Location = new Point(16, 10);
            lblCaption.AutoSize = true;

            // Allow dragging window from title bar
            titleBar.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    titleBar.Capture = false;
                    Message msg = Message.Create(this.Handle, 0xA1, new IntPtr(2), IntPtr.Zero);
                    this.WndProc(ref msg);
                }
            };
            titleBar.Controls.Add(lblCaption);

            // Close button (X)
            btnClose = new Button();
            btnClose.Text = "\uE10A";
            btnClose.Font = new Font("Segoe MDL2 Assets", 9f);
            btnClose.ForeColor = Color.FromArgb(140, 140, 140);
            btnClose.BackColor = Color.Transparent;
            btnClose.FlatStyle = FlatStyle.Flat;
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.FlatAppearance.MouseOverBackColor = Color.FromArgb(232, 17, 35);
            btnClose.Size = new Size(36, 40);
            btnClose.Location = new Point(this.Width - 36, 0);
            btnClose.Click += (s, e) => { this.DialogResult = DialogResult.Cancel; this.Close(); };
            btnClose.MouseEnter += (s, e) => btnClose.ForeColor = Color.White;
            btnClose.MouseLeave += (s, e) => btnClose.ForeColor = Color.FromArgb(140, 140, 140);
            titleBar.Controls.Add(btnClose);

            this.Controls.Add(titleBar);

            // Icon Label
            lblIcon = new Label();
            lblIcon.Font = new Font("Segoe MDL2 Assets", 20f);
            lblIcon.Location = new Point(18, 52);
            lblIcon.Size = new Size(48, 48);
            lblIcon.TextAlign = ContentAlignment.MiddleCenter;

            switch (icon)
            {
                case MessageBoxIcon.Warning:
                    lblIcon.Text = "\uE7BA";
                    lblIcon.ForeColor = Color.FromArgb(245, 158, 11);
                    break;
                case MessageBoxIcon.Error:
                    lblIcon.Text = "\uEA39";
                    lblIcon.ForeColor = Color.FromArgb(239, 68, 68);
                    break;
                case MessageBoxIcon.Question:
                    lblIcon.Text = "\uE9CE";
                    lblIcon.ForeColor = Color.FromArgb(59, 130, 246);
                    break;
                case MessageBoxIcon.Information:
                    lblIcon.Text = "\uE946";
                    lblIcon.ForeColor = Color.FromArgb(34, 197, 94);
                    break;
                default:
                    lblIcon.Visible = false;
                    break;
            }

            if (lblIcon.Visible)
            {
                this.Controls.Add(lblIcon);
            }

            // Message Label
            lblMessage = new Label();
            lblMessage.Text = messageText;
            lblMessage.ForeColor = AppTheme.Current.Text;
            lblMessage.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            lblMessage.Location = new Point(lblIcon.Visible ? 76 : 24, 54);
            lblMessage.Size = new Size(lblIcon.Visible ? 340 : 392, textHeight + 10);
            lblMessage.TextAlign = ContentAlignment.MiddleLeft;
            this.Controls.Add(lblMessage);

            // Footer Panel (Buttons)
            footerPanel = new Panel();
            footerPanel.Height = 52;
            footerPanel.BackColor = AppTheme.Current.Background;
            footerPanel.Dock = DockStyle.Bottom;
            this.Controls.Add(footerPanel);

            CreateButtons();

            // Draw a rounded border
            this.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rect = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
                using (var path = GetRoundedRectPath(rect, 12))
                using (Pen pen = new Pen(AppTheme.Current.Border, 1))
                {
                    e.Graphics.DrawPath(pen, path);
                }
            };
        }

        private void CreateButtons()
        {
            List<Button> formButtons = new List<Button>();

            if (buttons == MessageBoxButtons.YesNo)
            {
                Button btnYes = CreateDialogButton("\u0e43\u0e0a\u0e48", DialogResult.Yes, true);
                Button btnNo = CreateDialogButton("\u0e44\u0e21\u0e48", DialogResult.No, false);
                formButtons.Add(btnYes);
                formButtons.Add(btnNo);
            }
            else if (buttons == MessageBoxButtons.YesNoCancel)
            {
                Button btnYes = CreateDialogButton("\u0e43\u0e0a\u0e48", DialogResult.Yes, true);
                Button btnNo = CreateDialogButton("\u0e44\u0e21\u0e48", DialogResult.No, false);
                Button btnCancel = CreateDialogButton("\u0e22\u0e01\u0e40\u0e25\u0e34\u0e01", DialogResult.Cancel, false);
                formButtons.Add(btnYes);
                formButtons.Add(btnNo);
                formButtons.Add(btnCancel);
            }
            else if (buttons == MessageBoxButtons.OKCancel)
            {
                Button btnOK = CreateDialogButton("\u0e15\u0e01\u0e25\u0e07", DialogResult.OK, true);
                Button btnCancel = CreateDialogButton("\u0e22\u0e01\u0e40\u0e25\u0e34\u0e01", DialogResult.Cancel, false);
                formButtons.Add(btnOK);
                formButtons.Add(btnCancel);
            }
            else
            {
                Button btnOK = CreateDialogButton("\u0e15\u0e01\u0e25\u0e07", DialogResult.OK, true);
                formButtons.Add(btnOK);
            }

            int buttonGap = 10;
            int rightOffset = 16;

            for (int i = 0; i < formButtons.Count; i++)
            {
                Button btn = formButtons[i];
                int x = footerPanel.Width - rightOffset - (formButtons.Count - i) * (btn.Width + buttonGap) + buttonGap;
                btn.Location = new Point(x, 10);
                footerPanel.Controls.Add(btn);
            }
        }

        private Button CreateDialogButton(string text, DialogResult result, bool isPrimary)
        {
            Button button = new Button();
            button.Text = text;
            button.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            button.Size = new Size(88, 32);
            button.Cursor = Cursors.Hand;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;

            Color backColor = isPrimary ? AppTheme.Current.Accent : AppTheme.Current.Button;
            button.BackColor = backColor;
            button.ForeColor = GetReadableTextColor(backColor);

            button.Click += (s, e) =>
            {
                this.DialogResult = result;
                this.Close();
            };

            button.Paint += (s, e) =>
            {
                try
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var path = GetRoundedRectPath(new Rectangle(0, 0, button.Width - 1, button.Height - 1), 6))
                    using (SolidBrush bgBrush = new SolidBrush(button.BackColor))
                    {
                        e.Graphics.FillPath(bgBrush, path);
                    }
                    TextRenderer.DrawText(e.Graphics, button.Text, button.Font, button.ClientRectangle, button.ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                catch
                {
                    TextRenderer.DrawText(e.Graphics, button.Text, button.Font, button.ClientRectangle, button.ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            };

            return button;
        }

        private GraphicsPath GetRoundedRectPath(Rectangle rect, int radius)
        {
            int diameter = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.StartFigure();
            path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        private Color GetReadableTextColor(Color background)
        {
            int brightness = ((background.R * 299) + (background.G * 587) + (background.B * 114)) / 1000;
            return brightness > 130 ? Color.Black : Color.White;
        }
    }

    public static class CustomMessageBox
    {
        public static DialogResult Show(string text, string caption = "\u0e41\u0e08\u0e49\u0e07\u0e40\u0e15\u0e37\u0e2d\u0e19", MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None)
        {
            Form parent = Form.ActiveForm;
            if (parent == null)
            {
                if (Application.OpenForms.Count > 0)
                {
                    parent = Application.OpenForms[0];
                }
            }

            using (var form = new CustomMessageBoxForm(text, caption, buttons, icon))
            {
                return form.ShowDialog(parent);
            }
        }
    }

    public class DarkThemeColorTable : ProfessionalColorTable
    {
        public override Color MenuItemSelected { get { return AppTheme.Current.Accent; } }
        public override Color MenuBorder { get { return AppTheme.Current.Border; } }
        public override Color MenuItemBorder { get { return Color.Transparent; } }
        public override Color MenuStripGradientBegin { get { return AppTheme.Current.Card; } }
        public override Color MenuStripGradientEnd { get { return AppTheme.Current.Card; } }
    }

    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
