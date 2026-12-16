// Окно «Что нового» / «Знакомство» / «Вышла новая версия»: карточки новинок, у каждой «Подробнее» —
// объяснение, шаги «как пользоваться» и кнопка «Попробовать». Всё в одном окне: список ⇄ подробности.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace StartPack
{
    public class WhatsNewForm : ThemedForm
    {
        public string ChosenAction;            // что сделать после закрытия (add-byedpi, check-net, help)
        readonly List<NewsItem> items;
        readonly FlowLayoutPanel list, detail;
        readonly int textW;
        readonly Panel bottom;
        readonly FlatBtn ok, later, link, act;
        NewsItem actItem;

        // primary — главная кнопка («Понятно» или «Обновить сейчас», тогда окно вернёт Yes); secondary — «Позже» (null — нет).
        public WhatsNewForm(string title, string subtitle, List<NewsItem> items, string primary, string secondary, string linkLabel, string linkUrl)
        {
            this.items = items;
            Text = title;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false; MinimizeBox = false; MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ClientSize = new Size(S(640), S(620));
            textW = S(520);

            // низ: ссылка слева, кнопки справа
            bottom = new Panel { Dock = DockStyle.Bottom, Height = S(68) };
            bottom.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Theme.Current.Border, Tag = "line" });
            ok = new FlatBtn(primary, BtnKind.Primary, null) { DialogResult = secondary != null ? DialogResult.Yes : DialogResult.OK };
            ok.Fit();
            bottom.Controls.Add(ok);
            act = new FlatBtn("Попробовать", BtnKind.Primary, null) { Visible = false };
            act.Click += delegate { if (actItem != null) Choose(actItem); };
            bottom.Controls.Add(act);
            if (secondary != null)
            {
                later = new FlatBtn(secondary, BtnKind.Secondary, null) { DialogResult = DialogResult.Cancel };
                later.Fit();
                bottom.Controls.Add(later);
            }
            if (linkLabel != null)
            {
                link = new FlatBtn(linkLabel, BtnKind.Ghost, Glyph.Web);
                link.Fit();
                link.Click += delegate { try { Core.ShellOpen(linkUrl); } catch { } };
                bottom.Controls.Add(link);
            }
            bottom.Resize += delegate { LayoutBottom(); };
            AcceptButton = ok;
            CancelButton = (IButtonControl)later ?? ok;

            list = Page();
            detail = Page();
            detail.Visible = false;

            // шапка списка
            if (secondary != null && title == "Вышел Старт-пак 3.9.4" &&
                !items.Any(x=>x.Title.IndexOf("очень важное обновление", StringComparison.OrdinalIgnoreCase)>=0 || x.Short.StartsWith("Очень важное обновление")))
            {
                Label important=Lbl("Очень важное обновление","title");
                important.ForeColor=Theme.Current.Accent;
                list.Controls.Add(important);
            }
            Label head = Lbl(title, "title");
            head.Font = Fonts.Semi(15f);
            head.Margin = new Padding(0, 0, 0, S(4));
            list.Controls.Add(head);
            if (!string.IsNullOrEmpty(subtitle))
            {
                Label sub = Lbl(subtitle, "dim");
                sub.Font = Fonts.Ui(10f);
                sub.MaximumSize = new Size(S(580), 0);
                sub.Margin = new Padding(0, 0, 0, S(16));
                list.Controls.Add(sub);
            }
            for (int i = 0; i < items.Count; i++) list.Controls.Add(Card(items[i], i));
            list.Controls.Add(EndSpacer());   // прокрутка в Windows не учитывает отступ снизу — иначе последняя карточка уходит под кнопки

            Controls.Add(list);
            Controls.Add(detail);
            Controls.Add(bottom);
            int h = list.Padding.Vertical + bottom.Height + S(8);
            foreach (Control c in list.Controls) h += c.GetPreferredSize(new Size(S(600), 0)).Height + c.Margin.Vertical;
            ClientSize = new Size(S(640), Math.Max(S(320), Math.Min(S(620), h)));
            list.HandleCreated += delegate { Win32.Scrollbars(list); };
            detail.HandleCreated += delegate { Win32.Scrollbars(detail); };
        }

        void LayoutBottom()
        {
            int y = S(14);
            int x = bottom.Width - S(24);
            // (до показа окна Visible у всех кнопок false — поэтому «Попробовать» по своему признаку)
            foreach (FlatBtn b in new[] { actItem != null ? act : null, ok, later })
            {
                if (b == null) continue;
                b.Location = new Point(x - b.Width, y);
                x = b.Left - S(10);
            }
            if (link != null) link.Location = new Point(S(16), y);
        }

        // для самопроверки: прокрутить список до конца и сказать, видна ли нижняя граница последней карточки
        public bool ScrollListToEnd()
        {
            list.AutoScrollPosition = new Point(0, list.DisplayRectangle.Height);
            Control last = list.Controls.Cast<Control>().LastOrDefault(c => c is TableLayoutPanel);
            return last != null && last.Bottom <= list.ClientSize.Height;
        }

        Control EndSpacer() { return new Panel { Height = S(14), Width = S(10), Margin = new Padding(0), BackColor = Color.Transparent }; }

        FlowLayoutPanel Page()
        {
            return new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
                Padding = new Padding(S(26), S(22), S(18), S(10))
            };
        }

        // Карточка новинки: значок, заголовок, одна-две строки, «Подробнее».
        Control Card(NewsItem it, int index)
        {
            var card = new RoundPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(S(14), S(12), S(16), S(12)), Margin = new Padding(0, 0, 0, S(10)) };
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(44)));
            card.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            card.MinimumSize = new Size(S(586), 0);
            var icon = new Label { Text = it.Glyph, Font = Fonts.Icons(15f), ForeColor = Theme.Current.Accent, AutoSize = true, Margin = new Padding(S(2), S(3), 0, 0), Tag = "accent", BackColor = Color.Transparent };
            card.Controls.Add(icon, 0, 0);
            int row = 0;
            if (it.Title.Length > 0)
            {
                Label t = Lbl(it.Title, "");
                t.Font = Fonts.Semi(11f);
                t.Margin = new Padding(0, 0, 0, S(3));
                card.Controls.Add(t, 1, row++);
            }
            Label s = Lbl(it.Short, it.Title.Length > 0 ? "dim" : "");
            s.Font = Fonts.Ui(10f);
            s.MaximumSize = new Size(textW, 0);
            s.Margin = new Padding(0);
            card.Controls.Add(s, 1, row++);
            if (it.HasMore || it.ActionLabel != null)
            {
                var more = new Label
                {
                    Text = (it.HasMore ? "Подробнее" : it.ActionLabel) + "  →", AutoSize = true, Font = Fonts.Semi(10f), ForeColor = Theme.Current.Accent,
                    BackColor = Color.Transparent, Cursor = Cursors.Hand, Margin = new Padding(0, S(8), 0, S(2)), Tag = "accent"
                };
                Font plain = more.Font, under = new Font(more.Font, FontStyle.Underline);
                more.MouseEnter += delegate { more.Font = under; };
                more.MouseLeave += delegate { more.Font = plain; };
                more.Click += delegate { if (it.HasMore) ShowDetail(index); else Choose(it); };
                card.Controls.Add(more, 1, row++);
            }
            card.SetRowSpan(icon, Math.Max(1, row));
            return card;
        }

        void Choose(NewsItem it)
        {
            ChosenAction = it.Action;
            DialogResult = DialogResult.OK;   // в окне «Вышла новая версия» это не «Обновить» (там — Yes)
            Close();
        }

        // Подробности: объяснение, шаги, «Попробовать».
        public void ShowDetail(int index)
        {
            NewsItem it = items[index];
            detail.SuspendLayout();
            detail.Controls.Clear();
            var back = new FlatBtn("Назад к списку", BtnKind.Ghost, "\uE72B") { Margin = new Padding(S(-10), 0, 0, S(10)) };
            back.Fit();
            back.Click += delegate { ShowList(); };
            detail.Controls.Add(back);

            var head = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Margin = new Padding(0, 0, 0, S(12)), BackColor = Color.Transparent };
            head.Controls.Add(new Label { Text = it.Glyph, Font = Fonts.Icons(18f), ForeColor = Theme.Current.Accent, AutoSize = true, Margin = new Padding(0, S(4), S(12), 0), Tag = "accent" }, 0, 0);
            Label t = Lbl(it.Title, "title");
            t.Font = Fonts.Semi(15f);
            t.MaximumSize = new Size(textW, 0);
            head.Controls.Add(t, 1, 0);
            detail.Controls.Add(head);

            string body = it.Details.Length > 0 ? it.Details : it.Short;
            Label d = Lbl(body, "");
            d.Font = Fonts.Ui(10.5f);
            d.MaximumSize = new Size(S(580), 0);
            d.Margin = new Padding(0, 0, 0, S(14));
            detail.Controls.Add(d);

            if (it.Steps.Length > 0)
            {
                Label how = Lbl("Как пользоваться", "section");
                how.Font = Fonts.Semi(10f);
                how.Margin = new Padding(0, S(4), 0, S(10));
                detail.Controls.Add(how);
                for (int i = 0; i < it.Steps.Length; i++)
                {
                    var r = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Margin = new Padding(0, 0, 0, S(10)), BackColor = Color.Transparent };
                    r.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(40)));
                    r.Controls.Add(new StepNumber(i + 1, S(26)) { Margin = new Padding(0, S(1), 0, 0) }, 0, 0);
                    Label st = Lbl(it.Steps[i], "");
                    st.Font = Fonts.Ui(10.5f);
                    st.MaximumSize = new Size(S(540), 0);
                    st.Margin = new Padding(0, S(3), 0, 0);
                    r.Controls.Add(st, 1, 0);
                    detail.Controls.Add(r);
                }
            }
            detail.Controls.Add(EndSpacer());
            detail.ResumeLayout();
            list.Visible = false;
            detail.Visible = true;
            detail.AutoScrollPosition = Point.Empty;
            // окно могло быть невысоким (короткий список) — подробностям нужно место
            if (ClientSize.Height < S(560))
            {
                Rectangle area = Screen.FromControl(this).WorkingArea;
                Height = Math.Min(area.Height, SizeFromClientSize(new Size(ClientSize.Width, S(620))).Height);
                if (Visible && Bottom > area.Bottom) Top = area.Bottom - Height;
            }
            actItem = it.ActionLabel != null ? it : null;
            act.Visible = actItem != null;
            if (actItem != null)
            {
                act.Text = it.ActionLabel;
                act.Fit();
                ok.Kind = BtnKind.Secondary;
                ok.Invalidate();
            }
            LayoutBottom();
        }

        void ShowList()
        {
            detail.Visible = false;
            list.Visible = true;
            actItem = null;
            act.Visible = false;
            ok.Kind = later != null ? BtnKind.Primary : BtnKind.Primary;
            ok.Invalidate();
            LayoutBottom();
        }

        // Карточка со скруглёнными углами (под ней — фон окна).
        class RoundPanel : TableLayoutPanel
        {
            public RoundPanel()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Theme.Current.Bg;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Theme.Current.Bg);
                float sc = g.DpiX / 96f;
                var r = new Rectangle(0, 0, Width - 1, Height - 1);
                Gfx.Fill(g, r, 10 * sc, Theme.Current.Surface);
                Gfx.Stroke(g, new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), 10 * sc, Theme.Current.Border, 1f);
            }
        }

        // Номер шага в цветном кружке.
        class StepNumber : Control
        {
            readonly int n;
            public StepNumber(int n, int size)
            {
                this.n = n;
                Size = new Size(size, size);
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var b = new SolidBrush(Theme.Current.Accent)) g.FillEllipse(b, 0, 0, Width - 1, Height - 1);
                TextRenderer.DrawText(g, n.ToString(), Fonts.Semi(9.5f), new Rectangle(0, 0, Width, Height), Theme.Current.OnAccent,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }
}
