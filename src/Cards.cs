// Список программ карточками: переключатель, значок, название, состояние, кнопки. Перетаскивание меняет порядок.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace StartPack
{
    public class CardInfo
    {
        public Color Dot;
        public string Status = "";
        public string Detail = "";
        public string Badge;                 // «↓ 1.10.4» — есть обновление
        public List<KeyValuePair<string, string>> Chips = new List<KeyValuePair<string, string>>();  // id → текст
        public bool Off;
        public int Progress = -1;
        public string Tip;
        public bool Running;                 // работает — кнопка «Остановить»/«Закрыть», иначе «Запустить»
        public string Action;                // надпись на кнопке; null — кнопки нет (например, программа не установлена)
        public bool ActionDisabled;          // занята (идёт запуск, загрузка) — кнопка видна, но не нажимается
        public string Link, LinkTip;         // страница проекта на GitHub — маленькая кнопка-звёздочка
    }

    public class CardList : Control
    {
        public List<Item> Items = new List<Item>();
        public Func<Item, CardInfo> Describe;
        public Func<Item, Image> IconOf;
        public string EmptyText = "";

        public event Action<Item> ToggleClick, RunClick, StopClick, BadgeClick, Activate;
        public event Action<Item, Point> MenuClick;
        public event Action<Item, string> ChipClick;
        public event Action<Item> LinkClick;
        public event Action<string, Point> SectionClick;   // щелчок по заголовку раздела — поменять разделы местами
        public Func<string, string> SectionGlyph;   // значок раздела
        public Func<string, string> SectionNote;    // «работает 2 из 3»
        public event Action<int, int> Reorder;
        public Item Selected;                // выделенная карточка: ↑ ↓ двигают её по списку
        public Func<Item, string> SectionOf;  // заголовок раздела (null — без разделов)
        public Func<Item, bool> BadgeOf;      // маленький щит на значке: программа идёт через обход
        public bool Compact;                  // компактный вид: ниже карточки, мельче шрифт

        float sc = 1f;
        public bool Filtered;
        public Func<string, bool> Folded;
        public Func<string, Color> SectionColor;
        public Action<string> ToggleSection, RunSection;
        public Action<Item, string, int> Transfer;
        string dropGroup;
        int dropY;
        readonly Timer frames = new Timer { Interval=15 };
        readonly Dictionary<Rectangle, Color> pulses = new Dictionary<Rectangle, Color>();
        readonly System.Diagnostics.Stopwatch motionClock = System.Diagnostics.Stopwatch.StartNew();

        void DrawPulse(Graphics g, Rectangle track)
        {
            float length = track.Width / 3f;
            float offset = Theme.Motion ? (float)(1 + Math.Sin(motionClock.Elapsed.TotalSeconds * 3.2)) : 1;
            Gfx.Fill(g, new RectangleF(track.Left + offset * length, track.Top, length, track.Height),
                S(1), Theme.Current.Accent);
        }

        void NextFrame(object sender, EventArgs e)
        {
            if (!Visible || !Theme.Motion) { frames.Stop(); return; }
            if (animating) Invalidate();
            else if (pulses.Count != 0)
            {
                foreach (var track in pulses.Keys.ToArray())
                {
                    Invalidate(track);
                    Update();
                }
            }
            else frames.Stop();
        }
        readonly Dictionary<Item, Point> previous = new Dictionary<Item, Point>();
        readonly Dictionary<Item, bool> states = new Dictionary<Item, bool>();
        int layoutAt, hoverAt, toggleAt, stateAt;
        Item switching, changing;
        bool animating;

        float Phase(int stamp)
        {
            int age=unchecked(Environment.TickCount-stamp);
            if(!Theme.Motion || stamp==0 || age<0 || age>=160) return 1f;
            animating=true;
            float f=age/160f;
            return 1-(1-f)*(1-f);
        }

        public void Transition()
        {
            previous.Clear();
            if(!Theme.Motion || !Visible) return;
            Relayout();
            for(int i=0;i<Items.Count;i++)
                if(tops[i]>=0) previous[Items[i]]=GeoAt(i,new CardInfo()).Card.Location;
            layoutAt=Environment.TickCount;
        }

        protected override void Dispose(bool disposing)
        {
            if(disposing) { frames.Dispose(); tip.Dispose(); }
            base.Dispose(disposing);
        }

        int scroll;

        public void RefreshList(bool reset)
        {
            if (reset) scroll = 0;
            if (Selected != null && !Items.Contains(Selected)) Selected = null;
            scroll = Math.Min(scroll, MaxScroll);
            Invalidate();
        }

        bool Closed(string s) { return s != null && !Filtered && Folded != null && Folded(s); }
        bool Custom { get { return Sections.Mode == Sections.Custom && SectionOf != null; } }

        Item hoverItem; string hoverPart;
        Item downItem; string downPart; Point downPos;
        bool dragging; int dragFrom = -1, dragTo = -1;
        readonly ToolTip tip = new ToolTip { InitialDelay = 500, ReshowDelay = 200 };
        string tipShown;

        int S(int v) { return (int)Math.Round(v * sc); }
        public bool Tiles;
        int extra, radius;
        float textStep;
        public Action<string,string> MoveHeader;
        string headerFrom, headerTo;
        readonly List<int> columns = new List<int>();
        int Cols { get { return Tiles ? Math.Max(1, Math.Min(4, Width / S(265))) : 1; } }
        int CardH { get { return S((Tiles ? 174 : Compact ? 54 : 74) + extra); } }
        int runningRgb,stoppedRgb;
        public void Style(Config c)
        {
            runningRgb=c.RunningRgb;stoppedRgb=c.StoppedRgb;
            Tiles=c.Tiles; Compact=!Tiles && c.Compact;
            textStep=Math.Min(2,Math.Max(0,c.CardText));
            extra=Math.Min(2,Math.Max(0,c.CardSize))*10;
            radius=c.Corners==1?2:c.Corners==2?20:12;
            RefreshList(false);
        }
        int Gap { get { return Compact ? S(6) : S(10); } }
        int HeaderH { get { return Compact ? S(30) : S(36); } }
        int Ctl { get { return Compact ? S(26) : S(30); } }   // высота кнопок на карточке

        // Где стоит каждая карточка (с учётом заголовков разделов) — считается заново перед рисованием и щелчками.
        readonly List<int> tops = new List<int>();
        readonly List<KeyValuePair<int, string>> heads = new List<KeyValuePair<int, string>>();
        public int SectionCount { get { Relayout(); return heads.Count; } }
        int contentH;

        void Relayout()
        {
            columns.Clear();
            tops.Clear();
            heads.Clear();
            int y = 0;
            int i = 0;
            var names = SectionOf == null ? new List<string>() : Items.Select(SectionOf).Distinct().ToList();
            if (Custom && !Filtered) names = Sections.Order.Concat(names).Distinct().ToList();
            foreach (string name in names)
            {
                if (name != null)
                {
                    heads.Add(new KeyValuePair<int, string>(y, name));
                    y += HeaderH;
                }
                bool hidden = name != null && Closed(name);
                int col=0;
                while (i < Items.Count && Sec(i) == name)
                {
                    tops.Add(hidden ? -1 : y);
                    columns.Add(col);
                    if (!hidden && ++col == Cols) { y += CardH + Gap; col=0; }
                    i++;
                }
                if (col>0) y+=CardH+Gap;
            }
            while (i < Items.Count) { columns.Add(0); tops.Add(y); y += CardH + Gap; i++; }
            contentH = Math.Max(0, y + S(4) - (tops.Count > 0 && tops[tops.Count - 1] == y - CardH - Gap ? Gap : 0));
            scroll = Math.Min(scroll, Math.Max(0, contentH - Height));
        }

        int CardTop(int i) { if (tops.Count != Items.Count) Relayout(); return i >= 0 && i < tops.Count ? tops[i] : 0; }

        string Sec(int i) { return SectionOf != null && i >= 0 && i < Items.Count ? SectionOf(Items[i]) : null; }

        public CardList()
        {
            frames.Tick += NextFrame;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) sc = g.DpiX / 96f;
        }

        int ContentHeight { get { Relayout(); return contentH; } }
        int MaxScroll { get { return Math.Max(0, ContentHeight - Height); } }
        bool HasBar { get { return contentH > Height; } }

        public void ScrollTo(int i)
        {
            if (i < 0 || i >= Items.Count) return;
            if (Sec(i) != null && Closed(Sec(i)) && ToggleSection != null) ToggleSection(Sec(i));
            Relayout();
            int top = CardTop(i), bottom = top + CardH;
            if (Sec(i) != null && i == FirstOfSection(i)) top -= HeaderH;   // показать и заголовок раздела
            if (top < scroll) scroll = Math.Max(0, top);
            else if (bottom > scroll + Height) scroll = bottom - Height + S(4);
            scroll = Math.Max(0, Math.Min(MaxScroll, scroll));
            Invalidate();
        }

        // ---------- разметка карточки

        internal class Geo
        {
            public Rectangle Card, Toggle, Icon, Run, Menu, Badge, Text, Link;
            public List<KeyValuePair<string, Rectangle>> Chips = new List<KeyValuePair<string, Rectangle>>();
        }

        static string QuickLabel(KeyValuePair<string,string> c, bool shortText)
        {
            if(c.Key=="vpnserver") return "Сервер";
            if(shortText && c.Key=="hostspath") return "Установить";
            if(shortText && c.Key=="checkhosts") return "Проверить";
            if(shortText && c.Key=="fixhosts") return "Починить";
            return c.Value;
        }

        int ListRight { get { return Width - (HasBar ? S(12) : 0) - 1; } }
        int IconSize { get { return Compact ? S(32) : S(40); } }
        int TextLeft { get { return S(24) + IconSize + S(16); } }

        // Единые колонки для заголовков, карточек и проверки попадания мыши.
        Rectangle MenuColumn(int right, int cy, int height)
        {
            int w = Compact ? S(30) : S(34);
            return new Rectangle(right-S(8)-w, cy-height/2, w, height);
        }
        Rectangle SwitchColumn(Rectangle menu, int cy, int height)
        {
            int w = Compact ? S(34) : S(40);
            return new Rectangle(menu.Left-S(12)-w, cy-height/2, w, height);
        }
        internal Rectangle SectionPlay(int top)
        {
            int h = HeaderH-Gap/2, cy = top+h/2;
            return SwitchColumn(MenuColumn(ListRight,cy,h),cy,h);
        }
        int QuickWidth { get { return ListRight<S(900) ? S(106) : S(125); } }
        int StatusLeft
        {
            get
            {
                int runLeft=SectionPlay(0).Left-S(18)-ActionW;
                return Math.Min(ListRight/2, runLeft-2*QuickWidth-S(108));
            }
        }

        internal Geo GeoAt(int i, CardInfo ci)
        {
            var g = new Geo();
            int w = Width - (HasBar ? S(12) : 0);
            g.Card = new Rectangle(0, CardTop(i) - scroll, w - 1, CardH);
            var quick = ci.Chips.Where(c => c.Key=="hostspath" || c.Key=="checkhosts" || c.Key=="fixhosts" ||
                c.Key=="vpnserver" || c.Key=="connect" || c.Key=="disconnect").ToList();
            if (Tiles)
            {
                int width=(w+Gap)/Cols-Gap;
                int left=columns[i]*(width+Gap), top=g.Card.Top;
                g.Card=new Rectangle(left,top,width-1,CardH);
                g.Icon=new Rectangle(left+S(20),top+S(20),S(42),S(42));
                g.Text=new Rectangle(left+S(74),top+S(8),width-S(118),S(76));
                g.Menu=new Rectangle(g.Card.Right-S(38),top+S(10),S(32),S(32));
                if (!string.IsNullOrEmpty(ci.Link))
                    g.Link=new Rectangle(g.Menu.Left,g.Menu.Bottom+S(2),g.Menu.Width,S(32));
                g.Toggle=new Rectangle(left+S(20),g.Card.Bottom-S(39),S(38),S(21));
                if(ci.Action!=null) g.Run=new Rectangle(g.Card.Right-S(14)-ActionW,g.Card.Bottom-S(44),ActionW,S(32));
                for (int j=0;j<quick.Count;j++)
                {
                    int unit=(width-S(20))/quick.Count;
                    g.Chips.Add(new KeyValuePair<string,Rectangle>(quick[j].Key,
                        new Rectangle(left+S(12)+j*unit, g.Card.Bottom-S(81), unit-S(6), S(30))));
                }
                if(ci.Action==null && ci.Chips.Count>0 && quick.Count==0) g.Badge=new Rectangle(g.Card.Right-S(144),g.Card.Bottom-S(44),S(130),S(32));
                return g;
            }
            int cy = g.Card.Y + CardH / 2;
            int th = Compact ? S(18) : S(22), ic = IconSize;
            g.Icon = new Rectangle(S(24), cy-ic/2, ic, ic);
            int mb=Compact?S(30):S(34);
            g.Menu=MenuColumn(g.Card.Right,cy,mb);
            g.Toggle=SwitchColumn(g.Menu,cy,th);
            int x=g.Toggle.Left-S(18);
            if (ci.Action != null)
            {
                g.Run = new Rectangle(x - ActionW, cy - Ctl / 2, ActionW, Ctl);
                x = g.Run.X - S(8);
            }
            for(int j=quick.Count-1;j>=0;j--)
            {
                int cw=QuickWidth;
                x-=cw;
                g.Chips.Add(new KeyValuePair<string,Rectangle>(quick[j].Key,new Rectangle(x,cy-Ctl/2,cw,Ctl)));
                x-=S(6);
            }
            if(ci.Action==null && ci.Chips.Count>0 && quick.Count==0)
            {
                g.Badge=new Rectangle(x-ActionW,cy-Ctl/2,ActionW,Ctl);
                x=g.Badge.Left-S(8);
            }
            if (!string.IsNullOrEmpty(ci.Link))
            {
                g.Link=new Rectangle(x-mb,cy-mb/2,mb,mb);
                x=g.Link.Left-S(4);
            }
            int textLeft=TextLeft;
            g.Text=new Rectangle(textLeft,g.Card.Y,Math.Max(S(40),x-textLeft-S(10)),CardH);
            return g;
        }

        // ширина кнопки «Запустить/Остановить» — одна на все карточки, чтобы колонка была ровной
        int actionW = -1;
        int ActionW
        {
            get
            {
                if (actionW < 0)
                {
                    int w = 0;
                    foreach (string s in new[] { "Запустить", "Остановить", "Закрыть" })
                        w = Math.Max(w, TextRenderer.MeasureText(s, Fonts.Semi(9.5f)).Width);
                    actionW = w + S(16) + S(8) + S(24);
                }
                return actionW;
            }
        }

        // ---------- рисование

        protected override void OnPaint(PaintEventArgs e)
        {
            Theme t = Theme.Current;
            Graphics g = e.Graphics;
            g.Clear(t.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            // Пока движется только индикатор, не опрашиваем процессы и не рисуем весь список.
            Color background;
            if (!animating && pulses.TryGetValue(e.ClipRectangle, out background))
            {
                using (var brush = new SolidBrush(background)) g.FillRectangle(brush, e.ClipRectangle);
                DrawPulse(g, e.ClipRectangle);
                return;
            }
            pulses.Clear();
            animating=false;
            float layout=Phase(layoutAt);
            if(layout==1) previous.Clear();
            if(states.Count>Items.Count+8) states.Clear();
            Relayout();
            if (Items.Count == 0 && (!Custom || Filtered || Sections.Order.Length == 0))
            {
                Gfx.Text(g, Filtered ? "Нет совпадений. Измените поиск или нажмите Esc." : EmptyText, Fonts.Ui(10.5f), new Rectangle(S(20), 0, Width - S(40), Math.Min(Height, S(260))), t.TextDim,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                return;
            }

            int listW = Width - (HasBar ? S(12) : 0);
            foreach (var h in heads)
            {
                int hy = h.Key - scroll;
                if (hy + HeaderH < 0 || hy > Height) continue;
                Font hf = Fonts.Semi(Compact ? 10f : 11f);
                string caption = h.Value;
                var hr = new Rectangle(S(4), hy, listW - S(8), HeaderH - Gap / 2);
                Size hs = TextRenderer.MeasureText(caption, hf, Size.Empty, TextFormatFlags.NoPadding);
                int hx = hr.X;
                Color accent = SectionColor == null ? t.Accent : SectionColor(h.Value);
                if ((dragging && dropGroup == h.Value) || headerTo == h.Value) Gfx.Fill(g, hr, S(6), Gfx.Mix(t.Bg, accent, 0.26f));
                if (!Filtered)
                {
                    DrawIconBtn(g, new Rectangle(hx, hy, S(28), hr.Height), Closed(h.Value) ? "\uE76C" : "\uE70D", hoverPart == "fold:" + h.Value, t.Text);
                    hx += S(32);
                }
                var menu=MenuColumn(ListRight,hy+hr.Height/2,hr.Height);
                DrawIconBtn(g,menu,Glyph.More,hoverPart=="section:"+h.Value,t.Text);
                var play = SectionPlay(hy);
                bool hot = hoverPart == "start:" + h.Value;
                Gfx.Fill(g, play, S(7), Gfx.Mix(t.Bg, t.Accent, hot ? 0.24f : 0.10f));
                DrawIconBtn(g, play, Glyph.Play, hot, t.Accent);
                hr.Width = play.Left-S(12)-hr.Left;
                string hg = SectionGlyph != null ? SectionGlyph(h.Value) : null;
                if (!string.IsNullOrEmpty(hg))
                {
                    Gfx.Text(g, hg, Fonts.Icons(Compact ? 9f : 10f), new Rectangle(S(24), hr.Y, IconSize, hr.Height), accent,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                    hx = TextLeft;
                }
                bool hh = hoverPart == "section:" + h.Value;
                Gfx.Text(g, caption, hf, new Rectangle(hx, hr.Y, hr.Right - hx, hr.Height), hh ? t.Text : Gfx.Mix(t.Text, accent, 0.25f), TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                int lineX = hx + hs.Width + S(12);
                string note = SectionNote != null ? SectionNote(h.Value) : null;
                if (!string.IsNullOrEmpty(note) && lineX < hr.Right - S(80))
                {
                    Font nf2 = Fonts.Ui(Compact ? 8.5f : 9f);
                    int nw = TextRenderer.MeasureText(note, nf2, Size.Empty, TextFormatFlags.NoPadding).Width;
                    Gfx.Text(g, note, nf2, new Rectangle(lineX, hr.Y, Math.Min(nw + S(4), hr.Right - lineX), hr.Height), t.TextDim, TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                    lineX += nw + S(12);
                }
                if (hh && lineX < hr.Right) using (var pen = new Pen(t.Border, 1f))
                    g.DrawLine(pen, lineX, hr.Y + hr.Height / 2, hr.Right, hr.Y + hr.Height / 2);
            }

            for (int i = 0; i < Items.Count; i++)
            {
                if (tops[i] < 0 || tops[i] + CardH < scroll || tops[i] > scroll + Height) continue;
                Item it = Items[i];
                CardInfo ci = Describe != null ? Describe(it) : new CardInfo();
                Geo geo = GeoAt(i, ci);
                if (geo.Card.Bottom < 0 || geo.Card.Top > Height) continue;
                bool hov = hoverItem == it && !dragging;
                bool isDragged = dragging && dragFrom == i;

                var saved=g.Save();
                Point old;
                if(layout<1)
                {
                    if(previous.TryGetValue(it,out old))
                        g.TranslateTransform((old.X-geo.Card.X)*(1-layout),(old.Y-geo.Card.Y)*(1-layout));
                    else g.TranslateTransform(0,-S(14)*(1-layout));
                }
                bool prior;
                if(states.TryGetValue(it,out prior) && prior!=ci.Running) { changing=it; stateAt=Environment.TickCount; }
                states[it]=ci.Running;
                Color cardBg = hov ? Gfx.Mix(t.Surface,t.SurfaceHover,Phase(hoverAt)) : t.Surface;
                if(changing==it) cardBg=Gfx.Mix(cardBg,t.Accent,.16f*(1-Phase(stateAt)));
                bool special=ci.Dot==t.Red || ci.Dot==t.Amber || it.Busy;
                int custom=special?0:ci.Running?runningRgb:stoppedRgb;
                if(custom!=0) cardBg=Gfx.Mix(cardBg,Color.FromArgb(custom),.09f);
                else if (ci.Running && !ci.Off && t.Dark) cardBg = Gfx.Mix(cardBg, t.Green, 0.045f);   // работает — чуть зеленее
                int rad = S(radius==0?12:radius);
                Gfx.Fill(g, geo.Card, rad, cardBg);
                // полоска состояния слева: цвет точки (работает, ошибка, остановлена)
                Color stateInk=custom==0?ci.Dot:Theme.Readable(custom,cardBg);
                if (custom!=0 || ci.Running || ci.Dot == t.Red)
                {
                    int sh = geo.Card.Height - (Compact ? S(22) : S(30));
                    Gfx.Fill(g, new RectangleF(geo.Card.X + S(2), geo.Card.Y + (geo.Card.Height - sh) / 2f, S(2), sh), S(1), stateInk);
                }
                if (isDragged || hov) Gfx.Stroke(g, new RectangleF(geo.Card.X + 0.5f, geo.Card.Y + 0.5f, geo.Card.Width - 1, geo.Card.Height - 1), rad,
                    isDragged ? t.Accent : t.Border, isDragged ? 1.5f * sc : 1f);

                if (hov && !Filtered)
                    using (var ink=new SolidBrush(t.TextDim))
                        for(int n=0;n<6;n++) g.FillEllipse(ink,geo.Card.X+S(8+5*(n%2)),geo.Card.Top+CardH/2+S(-7+6*(n/2)),S(3),S(3));

                // переключатель
                Color tc = !ci.Off ? (hoverPart == "toggle" && hov ? t.AccentHover : t.Accent) : (hoverPart == "toggle" && hov ? Gfx.Mix(t.Track, t.Text, 0.15f) : t.Track);
                Gfx.Fill(g, geo.Toggle, geo.Toggle.Height / 2f, tc);
                float k = geo.Toggle.Height - 6 * sc;
                float pos=switching==it?Phase(toggleAt):1;
                float kx=geo.Toggle.Left+3*sc+(geo.Toggle.Width-k-6*sc)*(ci.Off?1-pos:pos);
                using (var b = new SolidBrush(!ci.Off ? t.OnAccent : Color.White)) g.FillEllipse(b, kx, geo.Toggle.Y + 3 * sc, k, k);

                // значок
                Image img = IconOf != null ? IconOf(it) : null;
                if (img != null)
                {
                    if (ci.Off)
                    {
                        using (var ia = new System.Drawing.Imaging.ImageAttributes())
                        {
                            var cm = new System.Drawing.Imaging.ColorMatrix { Matrix33 = 0.45f };
                            ia.SetColorMatrix(cm);
                            g.DrawImage(img, geo.Icon, 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, ia);
                        }
                    }
                    else g.DrawImage(img, geo.Icon);
                }
                if (BadgeOf != null && BadgeOf(it))
                {
                    int bs = Compact ? S(15) : S(17);
                    var br = new Rectangle(geo.Icon.Right - bs + S(4), geo.Icon.Bottom - bs + S(4), bs, bs);
                    using (var b = new SolidBrush(cardBg)) g.FillEllipse(b, br.X - S(2), br.Y - S(2), br.Width + S(4), br.Height + S(4));
                    using (var b = new SolidBrush(ci.Off ? t.TextFaint : t.Accent)) g.FillEllipse(b, br);
                    Gfx.Text(g, Glyph.Shield, Fonts.Icons(Compact ? 6.5f : 7.5f), br, t.OnAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }

                // текст
                Color nameC = ci.Off ? Gfx.Mix(t.TextDim, t.Text, 0.42f) : t.Text;
                Font nf = Fonts.Semi((Compact ? 10.5f : 12f)+textStep), sf = Fonts.Ui((Compact ? 9f : 9.5f)+textStep);
                int nameH = TextRenderer.MeasureText("Ag", nf).Height, subH = TextRenderer.MeasureText("Ag", sf).Height;
                // При нехватке места весь список одновременно переходит на две строки.
                bool inline = !Tiles && StatusLeft >= TextLeft + S(285);
                int nameW = inline ? StatusLeft - geo.Text.X - S(10) : geo.Text.Width;
                bool wrap = Tiles && TextRenderer.MeasureText(it.Name,nf).Width > nameW;
                if (wrap) nameH *= 2;
                int top = geo.Text.Y + (geo.Text.Height - nameH - (inline ? 0 : subH + S(2))) / 2;
                Gfx.Text(g, it.Name, nf, new Rectangle(geo.Text.X, top, nameW, nameH), nameC,
                    TextFormatFlags.EndEllipsis | (wrap ? TextFormatFlags.WordBreak : TextFormatFlags.SingleLine) | TextFormatFlags.NoPadding);
                int ly = inline ? geo.Text.Y + (geo.Text.Height-subH)/2 : top + nameH + S(2);
                int sx = inline ? StatusLeft : geo.Text.X;
                Color statusColor = custom!=0 ? stateInk : special ? ci.Dot : ci.Running ? t.Green : t.TextDim;
                Gfx.Text(g, ci.Status ?? "", sf, new Rectangle(sx, ly, geo.Text.Right-sx, subH), statusColor,
                    TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                if (it.Busy && ci.Progress<0)
                {
                    var track = new Rectangle(geo.Card.Left+S(16),geo.Card.Bottom-S(5),geo.Card.Width-S(32),S(2));
                    if (Theme.Motion && ClientRectangle.Contains(track)) pulses[track] = cardBg;
                    DrawPulse(g,track);



                }
                foreach(var ch in geo.Chips)
                {
                    var action=ci.Chips.First(c=>c.Key==ch.Key);
                    bool hot=hov && hoverPart=="chip:"+ch.Key;
                    string caption=QuickLabel(action,false);
                    string longest=action.Key=="fixhosts" ? "Проверить hosts" : caption;
                    if(TextRenderer.MeasureText(longest,Fonts.Semi(9.5f),Size.Empty,TextFormatFlags.NoPadding).Width+S(8)>ch.Value.Width)
                        caption=QuickLabel(action,true);
                    Gfx.Fill(g,ch.Value,S(7),hot?Gfx.Mix(t.SurfaceAlt,t.Accent,.16f):t.SurfaceAlt);
                    Gfx.Text(g,caption,Fonts.Semi(9.5f),ch.Value,t.Text,TextFormatFlags.NoPadding|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
                }
                if (!geo.Badge.IsEmpty)
                {
                    Gfx.Fill(g,geo.Badge,S(7),t.SurfaceAlt);
                    Gfx.Text(g,ci.Chips.Last().Value,Fonts.Semi(9.5f),geo.Badge,t.Text,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
                }

                // ▶ и ⋯
                if (ci.Badge!=null)
                    using (var marker=new SolidBrush(t.Blue)) g.FillEllipse(marker,geo.Menu.Right-S(8),geo.Menu.Top+S(2),S(6),S(6));
                if (ci.Action != null) DrawAction(g, geo.Run, ci, hov && hoverPart == "run");
                if (!geo.Link.IsEmpty) DrawIconBtn(g, geo.Link, Glyph.Star, hov && hoverPart == "link", t.Amber);
                DrawIconBtn(g, geo.Menu, Glyph.More, hov && hoverPart == "menu", t.Text);
                if (Selected == it && Focused && ShowFocusCues)
                    Gfx.Stroke(g, new RectangleF(geo.Card.X + 1, geo.Card.Y + 1, geo.Card.Width - 2, geo.Card.Height - 2), rad, t.Blue, 1.6f * sc);

                // полоска загрузки
                if (ci.Progress >= 0)
                {
                    var track = new RectangleF(geo.Text.X, geo.Card.Bottom - S(9), geo.Card.Right - S(16) - geo.Text.X, S(3));
                    Gfx.Fill(g, track, S(2), t.SurfaceAlt);
                    Gfx.Fill(g, new RectangleF(track.X, track.Y, track.Width * Math.Min(100, ci.Progress) / 100f, track.Height), S(2), t.Accent);
                }
                g.Restore(saved);
            }
            if(animating || pulses.Count!=0) frames.Start(); else frames.Stop();

            // куда упадёт перетаскиваемая карточка
            if (dragging && dragTo >= 0 && (dropGroup != null || (dragTo != dragFrom && dragTo != dragFrom + 1)))
            {
                int y = dropGroup != null ? dropY - scroll : (dragTo < Items.Count && Sec(dragTo) == Sec(dragFrom) ? CardTop(dragTo) : CardTop(dragTo - 1) + CardH + Gap) - scroll - Gap / 2;
                if(Tiles && dragTo<Items.Count && tops[dragTo]>=0 && Sec(dragTo)==(dropGroup??Sec(dragFrom)))
                {
                    var dest=GeoAt(dragTo,new CardInfo()).Card;
                    Gfx.Fill(g,new RectangleF(Math.Max(0,dest.Left-S(5)),dest.Top,S(4),dest.Height),S(2),t.Accent);
                }
                else Gfx.Fill(g, new RectangleF(S(8), y - S(2), Width - S(28), S(4)), S(2), t.Accent);
            }

            // тонкая полоса прокрутки
            if (HasBar)
            {
                float ratio = Height / (float)contentH;
                float h = Math.Max(S(40), Height * ratio);
                float y = (Height - h) * (scroll / (float)Math.Max(1, MaxScroll));
                Gfx.Fill(g, new RectangleF(Width - S(6), y, S(4), h), S(2), t.SurfaceAlt);
            }
        }

        // «▶ Запустить» / «■ Остановить»: залитая таблетка с надписью
        void DrawAction(Graphics g, Rectangle r, CardInfo ci, bool hover)
        {
            Theme t = Theme.Current;
            // «Запустить» — зелёная, «Остановить/Закрыть» — спокойная, краснеет только под мышью
            Color tone = ci.Running ? t.Red : t.Accent;
            float k = ci.ActionDisabled ? 0.06f : ci.Running ? (hover ? 0.28f : 0f) : (hover ? 0.30f : 0.18f);
            Gfx.Fill(g, r, S(8), Gfx.Mix(t.SurfaceAlt, tone, k));
            Color fg = ci.ActionDisabled ? t.TextFaint : ci.Running ? (hover ? Gfx.Mix(tone, t.Text, 0.25f) : t.Text) : (hover ? Gfx.Mix(tone, t.Text, 0.25f) : tone);
            var icon = new Rectangle(r.X + S(10), r.Y, S(16), r.Height);
            if (ci.Running) Gfx.StopMark(g, icon, ci.ActionDisabled ? t.TextFaint : tone, S(10));
            else Gfx.Text(g, Glyph.Play, Fonts.Icons(9.5f), icon, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            Gfx.Text(g, ci.Action, Fonts.Semi(9.5f), new Rectangle(icon.Right + S(6), r.Y, r.Right - icon.Right - S(8), r.Height), fg,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }

        void DrawIconBtn(Graphics g, Rectangle r, string glyph, bool hover, Color hoverColor)
        {
            Theme t = Theme.Current;
            if (hover) Gfx.Fill(g, r, S(8), t.SurfaceAlt);
            if (glyph == Glyph.Stop) { Gfx.StopMark(g, r, hover ? hoverColor : t.TextDim, S(11)); return; }
            Gfx.Text(g, glyph, Fonts.Icons(11f), r, hover ? hoverColor : t.TextDim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        // ---------- мышь

        internal void HitTest(Point p, out Item item, out string part, out int index)
        {
            item = null; part = null; index = -1;
            Relayout();
            foreach (var h in heads)
            {
                int hy = h.Key - scroll;
                if (p.Y >= hy && p.Y < hy + HeaderH - Gap / 2) { part = (!Filtered && p.X < S(34) ? "fold:" : SectionPlay(hy).Contains(p) ? "start:" : "section:") + h.Value; return; }
            }
            for (int i = 0; i < Items.Count; i++)
            {
                if (tops[i] < 0 || tops[i] + CardH < scroll || tops[i] > scroll + Height) continue;
                CardInfo ci = Describe != null ? Describe(Items[i]) : new CardInfo();
                Geo geo = GeoAt(i, ci);
                if (!geo.Card.Contains(p)) continue;
                item = Items[i]; index = i;
                if (Rectangle.Inflate(geo.Toggle, S(6), S(10)).Contains(p)) part = "toggle";
                else if (!geo.Run.IsEmpty && geo.Run.Contains(p)) part = "run";
                else if (geo.Menu.Contains(p)) part = "menu";
                else if (!geo.Link.IsEmpty && geo.Link.Contains(p)) part = "link";
                else if (!geo.Badge.IsEmpty && geo.Badge.Contains(p)) part = "chip:"+ci.Chips.Last().Key;
                else
                {
                    foreach (var ch in geo.Chips) if (ch.Value.Contains(p)) { part = "chip:" + ch.Key; break; }
                    if (part == null) part = "body";
                }
                return;
            }
        }

        string TipFor(Item it, string part)
        {
            if (part != null && part.StartsWith("fold:")) return "Свернуть или развернуть раздел";
            if (part != null && part.StartsWith("start:")) return "Запустить включённые программы раздела, включая скрытые фильтром";
            if (part != null && part.StartsWith("section:"))
                return "Нажмите для настройки порядка, цвета и значка.\nПорядок разделов — это и порядок «Запустить всё».";
            if (it == null) return null;
            if (part=="chip:hostspath") return "Установить SpotifyHostsFix из Старт-пака. Файл hosts останется без изменений.";
            if (part=="chip:checkhosts") return "Проверить hosts для Spotify";
            if (part=="chip:fixhosts") return "Починить hosts. Потребуются права администратора. Открытый Spotify перезапустится.";
            if (part=="chip:vpnserver") return "Выбрать сервер VPN";
            switch (part)
            {
                case "toggle": return it.Enabled ? "Участвует в «Запустить всё» — нажмите, чтобы исключить" : "Не участвует в «Запустить всё» — нажмите, чтобы включить";
                case "run":
                    CardInfo rc = Describe != null ? Describe(it) : null;
                    if (rc == null || !rc.Running) return "Запустить только эту программу";
                    return VpnCtl.IsVpn(it) ? "Закрыть полностью (сначала отключит VPN)" : rc.Action + " программу";
                case "menu": return "Ещё: изменить, обновить, порядок…";
                case "link":
                    CardInfo lc = Describe != null ? Describe(it) : null;
                    return lc != null ? lc.LinkTip : null;
                case "badge": return "Обновить до новой версии";
                case "body":
                    // путь к файлу не показываем — только если на карточке есть что объяснить (ошибка, старый драйвер…)
                    CardInfo ci = Describe != null ? Describe(it) : null;
                    return it.Name + (ci == null ? "" : "\n" + ci.Status + "\n" + ci.Detail);
            }
            return null;
        }

        bool BeforeSlot(int i,int y,int x)
        {
            if(!Tiles) return y < CardTop(i)+CardH/2;
            if(y<CardTop(i)) return true;
            if(y>=CardTop(i)+CardH) return false;
            var rect=GeoAt(i,new CardInfo()).Card;
            return x<rect.Left+rect.Width/2;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!Filtered && e.Button==MouseButtons.Left && downPart!=null && downPart.StartsWith("section:") &&
                (headerFrom!=null || Math.Abs(e.Y-downPos.Y)>S(6)))
            {
                headerFrom=downPart.Substring(8);
                if(e.Y<S(24)) scroll=Math.Max(0,scroll-S(14));
                if(e.Y>Height-S(24)) scroll=Math.Min(MaxScroll,scroll+S(14));
                headerTo=heads.LastOrDefault(h=>h.Key<=e.Y+scroll).Value;
                Cursor=Cursors.SizeNS; Invalidate(); return;
            }
            if (!Filtered && downItem != null && Items.Contains(downItem) && downPart == "body" && e.Button == MouseButtons.Left && !dragging &&
                (Math.Abs(e.X - downPos.X) > S(6) || Math.Abs(e.Y - downPos.Y) > S(6)))
            {
                dragging = true;
                dragFrom = Items.IndexOf(downItem);
                Cursor = Cursors.SizeNS;
                tip.Hide(this);
            }
            if (dragging)
            {
                if (dragFrom < 0 || dragFrom >= Items.Count || Items[dragFrom] != downItem)
                {
                    headerFrom=headerTo=downPart=null; dragging = false; downItem = null; dropGroup = null; Cursor = Cursors.Default;
                    Invalidate();
                    return;
                }
                Relayout();
                if (e.Y < S(20)) scroll = Math.Max(0, scroll - S(12));
                else if (e.Y > Height - S(20)) scroll = Math.Min(MaxScroll, scroll + S(12));
                int yy = e.Y + scroll, slot = Items.Count;
                dropGroup = null;
                if (Custom && heads.Count > 0)
                {
                    var target = heads.LastOrDefault(h => h.Key <= yy);
                    if (target.Value == null) target = heads[0];
                    if (target.Value == Sections.NoGroup && Sec(dragFrom) != Sections.NoGroup)
                    {
                        dragTo = -1;
                        Invalidate();
                        return;
                    }
                    dropGroup = target.Value;
                    dropY = target.Key + HeaderH - Gap / 2;
                    slot = 0;
                    for (int j = 0; j < Items.Count; j++)
                    {
                        if (Sec(j) != dropGroup)
                        {
                            if (Sections.Rank(Items[j]) < Array.IndexOf(Sections.Order, dropGroup) || dropGroup == Sections.NoGroup) slot = j + 1;
                            else break;
                            continue;
                        }
                        if (tops[j] < 0 || BeforeSlot(j,yy,e.X)) break;
                        slot = j + 1;
                        dropY = tops[j] + CardH + Gap / 2;
                    }
                    dragTo = slot;
                }
                else
                {
                    int a = FirstOfSection(dragFrom), b = LastOfSection(dragFrom);
                    for (int i = a; i <= b; i++) if (BeforeSlot(i,yy,e.X)) { slot = i; break; }
                    dragTo = Math.Max(a, Math.Min(b + 1, slot));
                }

                Invalidate();
                return;
            }
            Item it; string part; int idx;
            HitTest(e.Location, out it, out part, out idx);
            if (it != hoverItem || part != hoverPart)
            {
                hoverAt=Environment.TickCount; hoverItem = it; hoverPart = part;
                Cursor = part != null && part != "body" ? Cursors.Hand : Cursors.Default;
                string tt = TipFor(it, part);
                if (tt != tipShown) { tipShown = tt; tip.SetToolTip(this, tt ?? ""); }
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!dragging) { hoverItem = null; hoverPart = null; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            int idx;
            HitTest(e.Location, out downItem, out downPart, out idx);
            downPos = e.Location;
            if (e.Button == MouseButtons.Right && downItem != null)
            {
                if (MenuClick != null) MenuClick(downItem, e.Location);
                downItem = null;
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if(headerFrom!=null)
            {
                string a=headerFrom,b=headerTo;
                headerFrom=headerTo=downPart=null;
                Cursor=Cursors.Default;
                if(b!=null && b!=a && MoveHeader!=null && ClientRectangle.Contains(e.Location)) MoveHeader(a,b);
                Invalidate(); return;
            }
            if (dragging)
            {
                int from = dragFrom, to = dragTo;
                if (Items.IndexOf(downItem) != from) from = -1;
                dragging = false; dragFrom = -1; dragTo = -1;
                Cursor = Cursors.Default;
                downItem = null;
                string target = dropGroup;
                dropGroup = null;
                if (!ClientRectangle.Contains(e.Location) || Filtered || from < 0 || from >= Items.Count) { Invalidate(); return; }
                if (target != null && target != Sec(from) && Transfer != null)
                    Transfer(Items[from], target, to);
                else if (from >= 0 && to >= 0 && to != from && to != from + 1 && Reorder != null)
                    Reorder(from, to > from ? to - 1 : to);
                Invalidate();
                return;
            }
            if (e.Button == MouseButtons.Left && downItem == null && downPart != null && (downPart.StartsWith("section:") || downPart.StartsWith("fold:") || downPart.StartsWith("start:")))
            {
                Item hi; string hp; int hix;
                HitTest(e.Location, out hi, out hp, out hix);
                if (hp == downPart)
                {
                    if (hp.StartsWith("fold:") && ToggleSection != null) ToggleSection(hp.Substring(5));
                    else if (hp.StartsWith("start:") && RunSection != null) RunSection(hp.Substring(6));
                    else if (SectionClick != null)
                    {
                        int top=heads.First(h=>h.Value==hp.Substring(8)).Key-scroll;
                        var menu=MenuColumn(ListRight,top+(HeaderH-Gap/2)/2,HeaderH-Gap/2);
                        SectionClick(hp.Substring(8),menu.Contains(e.Location) ? new Point(menu.Left,menu.Bottom) : e.Location);
                    }
                }
                downPart = null;
                return;
            }
            if (e.Button != MouseButtons.Left || downItem == null) { downItem = null; return; }
            Item it; string part; int idx;
            HitTest(e.Location, out it, out part, out idx);
            Item d = downItem; string dp = downPart;
            downItem = null;
            if (it != d || part != dp) return;
            if (part == "toggle" && ToggleClick != null) { switching=it; toggleAt=Environment.TickCount; ToggleClick(it); }
            else if (part == "run")
            {
                CardInfo rc = Describe != null ? Describe(it) : null;
                if (rc != null && rc.ActionDisabled) return;
                if (rc != null && rc.Running) { if (StopClick != null) StopClick(it); }
                else if (RunClick != null) RunClick(it);
            }
            else if (part == "body") { Selected = it; Invalidate(); }
            else if (part == "menu" && MenuClick != null)
            {
                var menu=GeoAt(idx,new CardInfo()).Menu;
                MenuClick(it,new Point(menu.Left,menu.Bottom));
            }
            else if (part == "link" && LinkClick != null) LinkClick(it);
            else if (part == "badge" && BadgeClick != null) BadgeClick(it);
            else if (part != null && part.StartsWith("chip:") && ChipClick != null) ChipClick(it, part.Substring(5));
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            Item it; string part; int idx;
            HitTest(e.Location, out it, out part, out idx);
            if (it != null && part == "body" && Activate != null) Activate(it);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            scroll = Math.Max(0, Math.Min(MaxScroll, scroll - Math.Sign(e.Delta) * S(64)));
            Invalidate();
        }

        protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) { headerFrom=headerTo=downPart=null; dragging = false; downItem = null; dropGroup = null; Cursor = Cursors.Default; Selected = null; Invalidate(); return; }
            if (Filtered || Selected == null || Closed(Sec(Items.IndexOf(Selected))) || (e.KeyCode != Keys.Up && e.KeyCode != Keys.Down)) return;
            int i = Items.IndexOf(Selected);
            if (i < 0) { Selected = null; return; }
            int to = e.KeyCode == Keys.Up ? i - 1 : i + 1;
            e.Handled = true;
            if (to < 0 || to >= Items.Count || Reorder == null) return;
            if (Sec(to) != Sec(i)) return;   // разделы не смешиваются: порядок разделов — это порядок «Запустить всё»
            Reorder(i, to);
            ScrollTo(Items.IndexOf(Selected));
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            scroll = Math.Max(0, Math.Min(MaxScroll, scroll));
        }

        int FirstOfSection(int i)
        {
            if (i < 0 || i >= Items.Count) return 0;
            string s = Sec(i);
            while (i > 0 && Sec(i - 1) == s) i--;
            return i;
        }

        int LastOfSection(int i)
        {
            if (i < 0 || i >= Items.Count) return Items.Count - 1;
            string s = Sec(i);
            while (i < Items.Count - 1 && Sec(i + 1) == s) i++;
            return i;
        }
    }

    // ---------------------------------------------------------------- простой список для выбора (Пуск, процессы)

    public class PickRow
    {
        public string Title, Sub, Value;
        public Image Image;
        public object Tag;
    }

    public class RowList : Control
    {
        List<PickRow> rows = new List<PickRow>();
        public int Selected = -1;
        int hover = -1, scroll;
        float sc = 1f;
        public event EventHandler Activate;

        int S(int v) { return (int)Math.Round(v * sc); }
        int RowH { get { return S(52); } }

        public RowList()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) sc = g.DpiX / 96f;
            TabStop = true;
        }

        public string Empty = "Ничего не найдено";

        public void SetRows(List<PickRow> r)
        {
            rows = r;
            Selected = rows.Count > 0 ? 0 : -1;
            scroll = 0;
            Invalidate();
        }

        public PickRow Current { get { return Selected >= 0 && Selected < rows.Count ? rows[Selected] : null; } }

        int MaxScroll { get { return Math.Max(0, rows.Count * RowH - Height); } }

        void Ensure(int i)
        {
            if (i < 0) return;
            if (i * RowH < scroll) scroll = i * RowH;
            else if ((i + 1) * RowH > scroll + Height) scroll = (i + 1) * RowH - Height;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Theme t = Theme.Current;
            Graphics g = e.Graphics;
            g.Clear(t.Surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            if (rows.Count == 0)
            {
                Gfx.Text(g, Empty, Fonts.Ui(10f), ClientRectangle, t.TextDim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                return;
            }
            int first = scroll / RowH;
            for (int i = first; i < rows.Count && i * RowH - scroll < Height; i++)
            {
                var r = new Rectangle(S(6), i * RowH - scroll + S(2), Width - S(14), RowH - S(4));
                if (i == Selected) Gfx.Fill(g, r, S(8), t.SurfaceAlt);
                else if (i == hover) Gfx.Fill(g, r, S(8), t.SurfaceHover);
                PickRow row = rows[i];
                var ir = new Rectangle(r.X + S(10), r.Y + (r.Height - S(28)) / 2, S(28), S(28));
                if (row.Image != null) g.DrawImage(row.Image, ir);
                int tx = ir.Right + S(12);
                bool hasSub = !string.IsNullOrEmpty(row.Sub);
                int th = TextRenderer.MeasureText("Ag", Fonts.Ui(10f)).Height;
                int sh = TextRenderer.MeasureText("Ag", Fonts.Ui(8.5f)).Height;
                int ty = hasSub ? r.Y + (r.Height - th - sh) / 2 : r.Y + (r.Height - th) / 2;
                Gfx.Text(g, row.Title, Fonts.Ui(10f), new Rectangle(tx, ty, r.Right - tx - S(8), th), t.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                if (hasSub)
                    Gfx.Text(g, row.Sub, Fonts.Ui(8.5f), new Rectangle(tx, ty + th, r.Right - tx - S(8), sh), t.TextDim, TextFormatFlags.PathEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }
            if (rows.Count * RowH > Height)
            {
                float h = Math.Max(S(30), Height * Height / (float)(rows.Count * RowH));
                float y = (Height - h) * (scroll / (float)Math.Max(1, MaxScroll));
                Gfx.Fill(g, new RectangleF(Width - S(6), y, S(4), h), S(2), t.SurfaceAlt);
            }
        }

        int At(Point p) { int i = (p.Y + scroll) / RowH; return i >= 0 && i < rows.Count ? i : -1; }

        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int h = At(e.Location); if (h != hover) { hover = h; Invalidate(); } }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); int i = At(e.Location); if (i >= 0) { Selected = i; Invalidate(); } }
        protected override void OnMouseDoubleClick(MouseEventArgs e) { base.OnMouseDoubleClick(e); if (At(e.Location) >= 0 && Activate != null) Activate(this, EventArgs.Empty); }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); scroll = Math.Max(0, Math.Min(MaxScroll, scroll - Math.Sign(e.Delta) * RowH * 2)); Invalidate(); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || k == Keys.Enter || base.IsInputKey(k); }

        public void Step(int d)
        {
            if (rows.Count == 0) return;
            Selected = Math.Max(0, Math.Min(rows.Count - 1, Selected + d));
            Ensure(Selected);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Down) { Step(1); e.Handled = true; }
            else if (e.KeyCode == Keys.Up) { Step(-1); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter && Activate != null) { Activate(this, EventArgs.Empty); e.Handled = true; }
            base.OnKeyDown(e);
        }
    }
}
