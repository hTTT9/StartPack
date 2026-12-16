// Строка «связь»: таблетки YouTube / Discord / Spotify / Telegram с цветной точкой.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace StartPack
{
    public class NetBar : Control
    {
        public List<NetTarget> Targets = new List<NetTarget>();
        public event EventHandler Recheck;
        public event Action<NetTarget> Explain;     // красная таблетка: «почему не работает?»
        float sc = 1f;
        int hover = -1;
        readonly ToolTip tip = new ToolTip { InitialDelay = 300 };
        string tipShown;
        readonly List<Rectangle> pills = new List<Rectangle>();

        int S(int v) { return (int)Math.Round(v * sc); }

        public NetBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) sc = g.DpiX / 96f;
            Cursor = Cursors.Hand;
        }

        Font F { get { return Fonts.Semi(9.5f); } }

        string Label(NetTarget t)
        {
            if (t.State == "ok") return t.Name + (t.Ms < 0 ? "  работает" : "  " + t.Ms + " мс");
            if (t.State == "fail") return t.Name + "  нет связи";
            if (t.State == "checking") return t.Name + "  …";
            return t.Name;
        }

        // Ширина таблетки — под самую длинную надпись («нет связи», «999 мс»),
        // чтобы во время проверки строка не прыгала и не уезжала под соседние кнопки.
        int PillW(NetTarget t)
        {
            int w = 0;
            foreach (string s in new[] { t.Name + "  нет связи", t.Name + "  999 мс", Label(t) })
                w = Math.Max(w, TextRenderer.MeasureText(s, F).Width);
            return w + S(34);
        }

        // Ширина всех таблеток — чтобы родитель мог прижать полосу вправо.
        public int NeededWidth()
        {
            int w = 0;
            foreach (NetTarget t in Targets) w += PillW(t) + S(8);
            return Math.Max(0, w - S(8));
        }

        void Layout2()
        {
            pills.Clear();
            int x = Math.Max(0, Width - NeededWidth());
            foreach (NetTarget t in Targets)
            {
                int w = Math.Min(PillW(t), Math.Max(S(10), (Width + S(8)) / Targets.Count - S(8)));
                pills.Add(new Rectangle(x, (Height - S(30)) / 2, w, S(30)));
                x += w + S(8);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Theme th = Theme.Current;
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : th.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Layout2();
            for (int i = 0; i < Targets.Count; i++)
            {
                NetTarget t = Targets[i];
                Rectangle r = pills[i];
                Color pillBg = i == hover ? th.SurfaceAlt : th.Surface;
                if (t.State == "ok") pillBg = Gfx.Mix(pillBg, th.Green, 0.10f);
                else if (t.State == "fail") pillBg = Gfx.Mix(pillBg, th.Red, 0.12f);
                Gfx.Fill(g, r, r.Height / 2f, pillBg);
                Gfx.Stroke(g, new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), r.Height / 2f, th.Border, 1f);
                Color dot = t.State == "ok" ? th.Green : t.State == "fail" ? th.Red : t.State == "checking" ? th.Blue : th.TextFaint;
                // точка и надпись — по центру таблетки (ширина у таблетки постоянная)
                int d = S(8);
                string label = Label(t);
                if (TextRenderer.MeasureText(label, F, Size.Empty, TextFormatFlags.NoPadding).Width + S(26) > r.Width) label = t.Name;
                if (TextRenderer.MeasureText(label, F, Size.Empty, TextFormatFlags.NoPadding).Width + S(18) > r.Width)
                    label = label.Substring(0, Math.Min(3, label.Length)) + "…";
                int tw = TextRenderer.MeasureText(label, F, Size.Empty, TextFormatFlags.NoPadding).Width;
                int cx = r.X + (r.Width - (d + S(6) + tw)) / 2;
                using (var b = new SolidBrush(dot)) g.FillEllipse(b, cx, r.Y + (r.Height - d) / 2, d, d);
                Gfx.Text(g, label, F, new Rectangle(cx + d + S(6), r.Y, tw + S(4), r.Height), t.State == "fail" ? th.Red : th.Text,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = pills.FindIndex(r => r.Contains(e.Location));
            if (h != hover) { hover = h; Invalidate(); }
            string tt = null;
            if (h >= 0 && h < Targets.Count)
            {
                NetTarget t = Targets[h];
                tt = t.State == "ok" ? (t.ViaProxy ? "Telegram работает через TG WS Proxy" + (t.Ms >= 0 ? ": " + t.Ms + " мс до сервера прокси" : "") : t.Name + " отвечает (" + t.Ms + " мс)" + (t.ViaSocks > 0 ? " через ByeDPI" : "")) + ". Нажмите, чтобы проверить ещё раз."
                   : t.State == "fail" ? t.Name + ": " + t.Error + ". Нажмите — Старт-пак подскажет, в чём дело и как исправить."
                   : "Проверить связь с " + t.Name;
            }
            if (tt != tipShown) { tipShown = tt; tip.SetToolTip(this, tt ?? ""); }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int i = pills.FindIndex(r => r.Contains(e.Location));
            if (i < 0 || i >= Targets.Count) return;
            if (Targets[i].State == "fail" && Explain != null) Explain(Targets[i]);
            else if (Recheck != null) Recheck(this, EventArgs.Empty);
        }
    }
}
