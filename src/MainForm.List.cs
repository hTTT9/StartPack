using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace StartPack
{
    public partial class MainForm
    {
        FlatBtn searchButton, runningButton;
        TextBox search;
        TextField searchField;
        bool searchOpen, onlyRunning;

        void ApplyLook()
        {
            Theme.BackgroundRgb = cfg.BackgroundRgb; Theme.AccentRgb = cfg.AccentRgb;
            Theme.Motion = !cfg.ReduceMotion;
            Theme.Apply(cfg.Theme);
            cards.Style(cfg);
            MarkCompactBtn();
            LayoutBar();
            ApplyTheme();
            ApplyQuickPanel();
        }

        void ShowViewMenu()
        {
            var m = Menus.New();
            m.ShowCheckMargin = true;
            foreach (string view in new[] { "Список", "Компактный", "Плитки" })
            {
                string v = view;
                Menus.Add(m.Items, v, null, delegate {
                    cfg.Compact = v == "Компактный";
                    cfg.Tiles = v == "Плитки";
                    ApplyLook(); SaveCfg();
                }).Checked = v == (cfg.Tiles ? "Плитки" : cfg.Compact ? "Компактный" : "Список");
            }
            m.Items.Add(new ToolStripSeparator());
            Menus.Add(m.Items, "Показывать связь", null, delegate {
                cfg.HideNetwork = !cfg.HideNetwork; LayoutBar(); SaveCfg();
            }).Checked = !cfg.HideNetwork;
            Menus.Add(m.Items, "Персонализация…", Glyph.Settings, delegate { OpenSettings(true); });
            lastMenu = m;
            m.Show(compactBtn, new Point(0, compactBtn.Height));
        }

        void BuildSearch()
        {
            searchButton = new FlatBtn("", BtnKind.Ghost, Glyph.Search) { Size = new Size(S(36), S(36)) };
            searchButton.Click += delegate { SetSearch(!searchOpen); };
            new ToolTip().SetToolTip(searchButton, "Найти программу или показать запущенные · Ctrl+F");
            searchField = new TextField("", S(200)) { Visible = false };
            search = searchField.Box;
            search.AccessibleName = "Поиск программ";
            search.TextChanged += delegate { FilterCards(true); };
            runningButton = new FlatBtn("Только запущенные", BtnKind.Secondary, Glyph.Process) { Compact = true, Visible = false };
            runningButton.Fit();
            runningButton.Click += delegate
            {
                onlyRunning = !onlyRunning;
                runningButton.Kind = onlyRunning ? BtnKind.Primary : BtnKind.Secondary;
                runningButton.Icon = onlyRunning ? Glyph.Check : Glyph.Process;
                runningButton.Invalidate();
                FilterCards(true);
            };
            bar.Controls.AddRange(new Control[] { searchButton, searchField, runningButton });
        }

        void LayoutSearch(int left)
        {
            runningButton.Location = new Point(bar.Width - S(24) - runningButton.Width, btnProfile.Top);
            searchField.SetBounds(left + S(8), btnProfile.Top + (btnProfile.Height - searchField.Height) / 2,
                Math.Max(S(40), runningButton.Left - left - S(16)), searchField.Height);
        }

        void SetSearch(bool open)
        {
            searchOpen = open;
            netBar.Visible = !open;
            searchField.Visible = runningButton.Visible = open;
            searchButton.Icon = open ? "\uE711" : Glyph.Search;
            searchButton.Invalidate();
            if (open) toast.Visible = false;
            LayoutBar();
            if (open) { search.Focus(); search.SelectAll(); }
            else
            {
                if (onlyRunning) { onlyRunning = false; runningButton.Kind = BtnKind.Secondary; runningButton.Icon = Glyph.Process; }
                search.Clear();
                FilterCards(true);
                cards.Focus();
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            if (key == (Keys.Control | Keys.F)) { SetSearch(true); return true; }
            if (searchOpen && key == Keys.Escape) { SetSearch(false); return true; }
            return base.ProcessCmdKey(ref msg, key);
        }

        void FilterCards(bool reset = false)
        {
            string q = search.Text.Trim();
            cards.Filtered = q.Length != 0 || onlyRunning;
            var visible = cfg.Items.Where(x => (!onlyRunning || Core.IsRunning(x, running)) &&
                (x.Name ?? "").IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
            if (!cards.Items.SequenceEqual(visible)) cards.Items = visible;
            PlaceStandardButton();
            cards.RefreshList(reset);
        }

        void RevealCard(Item it)
        {
            if (cards.Filtered && !cards.Items.Contains(it)) SetSearch(false);
            cards.Selected = it;
            cards.ScrollTo(cards.Items.IndexOf(it));
        }

        List<Item> LaunchQueue(string section)
        {
            return section == null ? cfg.Items.ToList() : cfg.Items.Where(x => x.Enabled && Sections.Of(x) == section).ToList();
        }

        string SectionKey(string name) { return Sections.Mode + ":" + name; }

        void ChangeSectionKey(string oldName, string newName)
        {
            string a = SectionKey(oldName), b = SectionKey(newName);
            if (cfg.FoldedSections != null && cfg.FoldedSections.Remove(a) && newName != null) cfg.FoldedSections.Add(b);
            if (cfg.SectionIcons != null && cfg.SectionIcons.ContainsKey(a))
            {
                if (newName != null) cfg.SectionIcons[b] = cfg.SectionIcons[a];
                cfg.SectionIcons.Remove(a);
            }
            if (cfg.SectionColors != null && cfg.SectionColors.ContainsKey(a))
            {
                if (newName != null) cfg.SectionColors[b] = cfg.SectionColors[a];
                cfg.SectionColors.Remove(a);
            }
        }

        void SetupSections()
        {
            cards.SectionGlyph = s => cfg.SectionIcons != null && cfg.SectionIcons.ContainsKey(SectionKey(s))
                ? cfg.SectionIcons[SectionKey(s)] : Sections.Glyph(s);
            cards.SectionColor = s => cfg.SectionColors != null && cfg.SectionColors.ContainsKey(SectionKey(s))
                ? Color.FromArgb(cfg.SectionColors[SectionKey(s)]) : Theme.Current.Accent;
            cards.Folded = s => cfg.FoldedSections != null && cfg.FoldedSections.Contains(SectionKey(s));
            cards.MoveHeader = (a,b) => {
                var order = Sections.Order.ToList();
                int to = order.IndexOf(b);
                if (to < 0 || !order.Remove(a)) return;
                order.Insert(to,a);
                cards.Transition();
                SetSectionOrder(order);
            };
            cards.ToggleSection = ToggleSection;
            cards.RunSection = async s => await RunAllCore(s);
            cards.Transfer = delegate(Item it, string section, int slot)
            {
                if (Sections.Mode != Sections.Custom || !cfg.Groups.Contains(section) || !cfg.Items.Contains(it)) return;
                cards.Transition();
                int from = cfg.Items.IndexOf(it);
                cfg.Items.RemoveAt(from);
                cfg.Items.Insert(Math.Max(0, Math.Min(cfg.Items.Count, slot > from ? slot - 1 : slot)), it);
                if (cfg.FoldedSections != null) cfg.FoldedSections.Remove(SectionKey(section));
                MoveToGroup(it, section);
            };
        }

        void ToggleSection(string section)
        {
            cards.Transition();
            if (cfg.FoldedSections == null) cfg.FoldedSections = new List<string>();
            string k = SectionKey(section);
            if (!cfg.FoldedSections.Remove(k)) cfg.FoldedSections.Add(k);
            SaveCfg();
            cards.RefreshList(false);
        }

        void SectionActions(ContextMenuStrip m, string section)
        {
            string k = SectionKey(section);
            Menus.Add(m.Items, "Запустить включённые программы", Glyph.Play, async delegate { await RunAllCore(section); })
                .Enabled = !runningAll && LaunchQueue(section).Count > 0;
            if (!cards.Filtered)
                Menus.Add(m.Items, cards.Folded(section) ? "Развернуть" : "Свернуть", Glyph.Folder, delegate { ToggleSection(section); });
            var icons = Menus.Add(m.Items, "Значок", cards.SectionGlyph(section), null);
            foreach (var pair in new Dictionary<string, string> { {"Папка", Glyph.Folder}, {"Работа", Glyph.App}, {"Игры", "\uE7FC"},
                {"Интернет", Glyph.Globe}, {"Избранное", Glyph.Star}, {"Защита", Glyph.Shield}, {"Личное", Glyph.Heart} })
            {
                var choice = pair;
                Menus.Add(icons.DropDownItems, choice.Key, choice.Value, delegate
                {
                    if (cfg.SectionIcons == null) cfg.SectionIcons = new Dictionary<string, string>();
                    cfg.SectionIcons[k] = choice.Value;
                    SaveCfg(); cards.Invalidate();
                });
            }
            var colors = Menus.Add(m.Items, "Цвет", "", null);
            foreach (var pair in new Dictionary<string, Color> { {"Мята", Color.MediumSeaGreen}, {"Синий", Color.DodgerBlue},
                {"Фиолетовый", Color.MediumPurple}, {"Золотой", Color.Goldenrod}, {"Розовый", Color.HotPink}, {"Коралловый", Color.Coral} })
            {
                var choice = pair;
                var mi = Menus.Add(colors.DropDownItems, choice.Key, "", delegate { SetSectionColor(k, choice.Value); });
                mi.Image = Glyph.Image(Glyph.App, choice.Value, S(16));
            }
            Menus.Add(colors.DropDownItems, "Другой цвет…", Glyph.Edit, delegate
            {
                using (var d = new ColorDialog { Color = cards.SectionColor(section), FullOpen = true })
                    if (d.ShowDialog(this) == DialogResult.OK) SetSectionColor(k, d.Color);
            });
            Menus.Add(m.Items, "Сбросить цвет и значок", Glyph.Reset, delegate
            {
                if (cfg.SectionIcons != null) cfg.SectionIcons.Remove(k);
                if (cfg.SectionColors != null) cfg.SectionColors.Remove(k);
                SaveCfg(); cards.Invalidate();
            });
            m.Items.Add(new ToolStripSeparator());
        }

        void SetSectionColor(string key, Color color)
        {
            if (cfg.SectionColors == null) cfg.SectionColors = new Dictionary<string, int>();
            cfg.SectionColors[key] = color.ToArgb();
            SaveCfg(); cards.Invalidate();
        }
    }
}
