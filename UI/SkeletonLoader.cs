using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FiveMLauncher.UI
{
    public class SkeletonLoader : Panel, IAnimatable
    {
        private float _pulseAlpha = 0.4f;
        private bool _growing = true;

        public bool IsAnimating
        {
            get { return this.Visible; }
        }

        public SkeletonLoader()
        {
            this.Size = new Size(570, 96);
            this.Margin = new Padding(0, 0, 0, 10);

            DoubleBufferHelper.EnableDoubleBuffer(this);
            AnimationManager.Instance.Register(this);
        }

        public void StepAnimation()
        {
            if (_growing)
            {
                _pulseAlpha += 0.02f;
                if (_pulseAlpha >= 0.7f) { _pulseAlpha = 0.7f; _growing = false; }
            }
            else
            {
                _pulseAlpha -= 0.02f;
                if (_pulseAlpha <= 0.3f) { _pulseAlpha = 0.3f; _growing = true; }
            }
            this.Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle rect = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
            using (GraphicsPath path = GetRoundedRectPath(rect, DesignSystem.CornerRadius))
            {
                // Draw card container background
                using (SolidBrush bgBrush = new SolidBrush(DesignSystem.Surface))
                {
                    e.Graphics.FillPath(bgBrush, path);
                }
                // Draw card outline
                using (Pen borderPen = new Pen(DesignSystem.Border, 1))
                {
                    e.Graphics.DrawPath(borderPen, path);
                }
            }

            // Draw pulsating placeholder layers
            int alpha = (int)(255 * _pulseAlpha);
            using (SolidBrush pulseBrush = new SolidBrush(Color.FromArgb(alpha, 30, 41, 59)))
            {
                // Pulse status circle
                e.Graphics.FillEllipse(pulseBrush, 20, 42, 10, 10);

                // Pulse avatar/logo
                e.Graphics.FillEllipse(pulseBrush, 50, 20, 56, 56);

                // Pulse Title
                e.Graphics.FillRectangle(pulseBrush, 122, 22, 180, 16);

                // Pulse Subtitle
                e.Graphics.FillRectangle(pulseBrush, 122, 48, 120, 12);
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
