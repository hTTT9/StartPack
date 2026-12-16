// Шапка: плашка «как дела» (всё работает / что не так — по нажатию подсказка)
// и всплывающая полоска внизу окна для сообщений о том, что только что произошло.

using System;
using System.Drawing;
using System.Windows.Forms;

namespace StartPack
{
    // Плашка состояния под заголовком: цветная точка и короткий текст. Если есть что сделать — нажимается.
    public class HealthPill : Control
    {
        public Color Dot;
        public bool Clickable;
        bool hover;
        float sc = 1f;
        readonly ToolTip tip = new ToolTip { InitialDelay = 400 };

        int S(int v) { return (int)Math.Round(v * sc); }

        public HealthPill()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) sc = g.DpiX / 96f;
            Height = S(28);
        }

        public void Set(string text, Color dot, bool clickable, string hint)
        {
            if (Text == text && Dot == dot && Clickable == clickable && tip.GetToolTip(this) == (hint ?? "")) return;
            Text = text; Dot = dot; Clickable = clickable;
            Cursor = clickable ? Cursors.Hand : Cursors.Default;
            tip.SetToolTip(this, hint ?? "");
            Invalidate();
        }

        public int Needed { get { return TextRenderer.MeasureText(Text ?? "", Fonts.Semi(9.5f), Size.Empty, TextFormatFlags.NoPadding).Width + S(40); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            Theme t = Theme.Current;
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : t.Bg);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int w = Math.Min(Width, Needed);
            var r = new Rectangle(0, 0, w - 1, Height - 1);
            Color bg = Gfx.Mix(t.SurfaceAlt, Dot, hover && Clickable ? 0.22f : 0.12f);
            Gfx.Fill(g, r, r.Height / 2f, bg);
            int d = S(8);
            using (var b = new SolidBrush(Dot)) g.FillEllipse(b, S(12), (Height - d) / 2, d, d);
            Gfx.Text(g, Text ?? "", Fonts.Semi(9.5f), new Rectangle(S(26), 0, w - S(34), Height), t.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
    }

    // Заметная кнопка «★ Звезда на GitHub»: жёлтая звезда на тёплой подложке.
    public class StarButton : Control
    {
        bool hover;
        float sc = 1f;

        int S(int v) { return (int)Math.Round(v * sc); }

        public StarButton(string text)
        {
            Text = text;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) sc = g.DpiX / 96f;
            Cursor = Cursors.Hand;
            Size = new Size(TextRenderer.MeasureText(text, Fonts.Semi(9.5f), Size.Empty, TextFormatFlags.NoPadding).Width + S(52), S(36));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Theme t = Theme.Current;
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : t.Bg);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Color star = Color.FromArgb(245, 180, 0);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            Gfx.Fill(g, r, S(10), Gfx.Mix(t.SurfaceAlt, star, hover ? 0.26f : 0.14f));
            Gfx.Stroke(g, new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), S(10), Gfx.Mix(t.Border, star, 0.45f), 1f);
            // залитая звезда — «★», не контур
            using (var b = new SolidBrush(star))
            using (var f = new Font("Segoe UI Symbol", 12f * (96f / 96f), FontStyle.Regular))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString("★", f, b, new RectangleF(S(6), 0, S(26), Height), sf);
            Gfx.Text(g, Text, Fonts.Semi(9.5f), new Rectangle(S(34), 0, Width - S(40), Height), t.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
    }

    // Вкладка слева в настройках: значок и название; выбранная — подсвечена и с полоской акцента.
    public class NavItem : Control
    {
        public bool Selected;
        readonly string glyph;
        bool hover;
        float sc = 1f;

        int S(int v) { return (int)Math.Round(v * sc); }

        public NavItem(string text, string glyph)
        {
            Text = text;
            this.glyph = glyph;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) sc = g.DpiX / 96f;
            Height = S(40);
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Theme t = Theme.Current;
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : t.Bg);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (Selected || hover) Gfx.Fill(g, r, S(8), Selected ? t.SurfaceAlt : t.Surface);
            if (Selected) Gfx.Fill(g, new RectangleF(0, S(10), S(3), Height - S(20)), S(2), t.Accent);
            Gfx.Text(g, glyph, Fonts.Icons(11f), new Rectangle(S(14), 0, S(20), Height), Selected ? t.Accent : t.TextDim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            Gfx.Text(g, Text, Selected ? Fonts.Semi(10f) : Fonts.Ui(10f), new Rectangle(S(44), 0, Width - S(48), Height), Selected ? t.Text : t.TextDim,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
    }

    // Всплывающая полоска внизу окна: одно сообщение за раз, само прячется через несколько секунд, щелчок — спрятать.
    public class Toast : Control
    {
        readonly Timer timer = new Timer();
        float sc = 1f;
        readonly ToolTip tip = new ToolTip();

        int S(int v) { return (int)Math.Round(v * sc); }

        readonly Timer slide=new Timer { Interval=16 };
        int shownAt;
        protected override void Dispose(bool disposing)
        {
            if(disposing) { slide.Dispose(); timer.Dispose(); tip.Dispose(); }
            base.Dispose(disposing);
        }
        public Toast()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) sc = g.DpiX / 96f;
            Visible = false;
            Cursor = Cursors.Hand;
            slide.Tick+=delegate {
                if(!Visible || Parent==null || unchecked(Environment.TickCount-shownAt)>=150) slide.Stop();
                if(Parent!=null) Place(Parent);
            };
            timer.Tick += delegate { timer.Stop(); Visible = false; };
            Click += delegate { timer.Stop(); Visible = false; };
        }

        public void Pop(string text, Control host)
        {
            if (string.IsNullOrEmpty(text)) return;
            Text = text;
            tip.SetToolTip(this, text);
            Font f = Fonts.Ui(10f);
            int maxW = Math.Max(S(200), host.ClientSize.Width - S(64));
            Size sz = TextRenderer.MeasureText(text, f, new Size(maxW - S(40), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            Size = new Size(Math.Min(maxW, sz.Width + S(40)), Math.Min(S(80), sz.Height + S(22)));
            shownAt=Environment.TickCount; if(Theme.Motion) slide.Start();
            Place(host);
            Visible = true;
            BringToFront();
            Invalidate();
            timer.Stop();
            // длинное сообщение — дольше, чтобы успеть прочитать
            timer.Interval = Math.Min(12000, 4500 + text.Length * 40);
            timer.Start();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            // скруглённые углы поверх карточек — без квадратных уголков чужого цвета
            using (var path = new System.Drawing.Drawing2D.GraphicsPath())
            {
                int r = S(20), w = Width, h = Height;
                if (w <= r || h <= r) return;
                path.AddArc(0, 0, r, r, 180, 90);
                path.AddArc(w - r, 0, r, r, 270, 90);
                path.AddArc(w - r, h - r, r, r, 0, 90);
                path.AddArc(0, h - r, r, r, 90, 90);
                path.CloseFigure();
                Region = new Region(path);
            }
        }

        public void Place(Control host)
        {
            int maxWidth = Math.Max(S(200), host.ClientSize.Width - S(64));
            if (Width > maxWidth)
            {
                Size textSize = TextRenderer.MeasureText(Text, Fonts.Ui(10f), new Size(maxWidth - S(40), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                Size = new Size(maxWidth, Math.Min(S(80), textSize.Height + S(22)));
            }
            Location = new Point((host.ClientSize.Width - Width) / 2, host.ClientSize.Height - Height - S(14) + (slide.Enabled ? (int)(S(12)*(1-Math.Min(1,unchecked(Environment.TickCount-shownAt)/150f))) : 0));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Theme t = Theme.Current;
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : t.Bg);
            // как у системных подсказок: «перевёрнутые» цвета, чтобы было заметно поверх карточек
            Color bg = t.Dark ? Gfx.Mix(t.Text, t.Bg, 0.08f) : Gfx.Mix(t.Text, t.Bg, 0.12f);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            Gfx.Fill(g, r, S(10), bg);
            Gfx.Text(g, Text ?? "", Fonts.Ui(10f), new Rectangle(S(20), 0, Width - S(40), Height), t.Bg,
                TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }
}
