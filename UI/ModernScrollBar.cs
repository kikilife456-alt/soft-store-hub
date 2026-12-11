using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FiveMLauncher.UI
{
    public class ModernScrollBar : Control
    {
        private int _value;
        private int _maximum;
        private int _viewportSize = 1;
        private bool _hovered;
        private bool _dragging;
        private int _dragOffset;

        public event EventHandler ValueChanged;

        public int Value
        {
            get { return _value; }
            set
            {
                int next = Math.Max(0, Math.Min(_maximum, value));
                if (_value == next) return;
                _value = next;
                Invalidate();
                var handler = ValueChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        public int Maximum
        {
            get { return _maximum; }
            set
            {
                _maximum = Math.Max(0, value);
                if (_value > _maximum) _value = _maximum;
                Invalidate();
            }
        }

        public int ViewportSize
        {
            get { return _viewportSize; }
            set
            {
                _viewportSize = Math.Max(1, value);
                Invalidate();
            }
        }

        public ModernScrollBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor, true);
            Width = 12;
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (!_dragging) _hovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || _maximum <= 0) return;
            Rectangle thumb = GetThumbRectangle();
            if (thumb.Contains(e.Location))
            {
                _dragging = true;
                _dragOffset = e.Y - thumb.Y;
                Capture = true;
            }
            else
            {
                Value += e.Y < thumb.Y ? -_viewportSize : _viewportSize;
            }
            Invalidate();
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging)
            {
                Rectangle track = GetTrackRectangle();
                Rectangle thumb = GetThumbRectangle();
                int travel = Math.Max(1, track.Height - thumb.Height);
                int y = Math.Max(track.Y, Math.Min(track.Bottom - thumb.Height, e.Y - _dragOffset));
                Value = (int)Math.Round((double)(y - track.Y) * _maximum / travel);
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _dragging = false;
                Capture = false;
                Point point = PointToClient(Cursor.Position);
                _hovered = ClientRectangle.Contains(point);
                Invalidate();
            }
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle track = GetTrackRectangle();
            using (GraphicsPath trackPath = RoundedPath(track, 4))
            using (SolidBrush trackBrush = new SolidBrush(Color.FromArgb(28, 30, 54)))
            {
                e.Graphics.FillPath(trackBrush, trackPath);
            }

            if (_maximum <= 0) return;

            Rectangle thumb = GetThumbRectangle();
            Color thumbColor = _dragging ? DesignSystem.Primary : (_hovered ? Color.FromArgb(174, 139, 255) : Color.FromArgb(104, 78, 168));
            using (GraphicsPath thumbPath = RoundedPath(thumb, 4))
            using (SolidBrush thumbBrush = new SolidBrush(thumbColor))
            {
                e.Graphics.FillPath(thumbBrush, thumbPath);
            }
        }

        private Rectangle GetTrackRectangle()
        {
            return new Rectangle(3, 4, Math.Max(4, Width - 6), Math.Max(8, Height - 8));
        }

        private Rectangle GetThumbRectangle()
        {
            Rectangle track = GetTrackRectangle();
            int thumbHeight = _maximum <= 0
                ? track.Height
                : Math.Max(30, (int)Math.Round((double)track.Height * _viewportSize / (_viewportSize + _maximum)));
            thumbHeight = Math.Min(track.Height, thumbHeight);
            int travel = Math.Max(0, track.Height - thumbHeight);
            int thumbY = _maximum <= 0 ? track.Y : track.Y + (int)Math.Round((double)travel * _value / _maximum);
            return new Rectangle(track.X, thumbY, track.Width, thumbHeight);
        }

        private GraphicsPath RoundedPath(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int diameter = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
            path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
