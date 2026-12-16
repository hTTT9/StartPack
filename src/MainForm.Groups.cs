// Разделы списка: по типу (обход, программы, VPN), свои разделы или без разделов.
// Кнопка «Разделы» рядом с «Профиль», меню на заголовке раздела и «Раздел ▸» в меню карточки.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace StartPack
{
    public partial class MainForm
    {
        FlatBtn groupBtn;
        ToolTip groupTip;

        static string ModeTitle(string m)
        {
            return m == Sections.Custom ? "свои разделы" : m == Sections.None ? "без разделов" : "по типу: обход, программы, VPN";
        }

        void MarkGroupBtn()
        {
            if (groupBtn == null) return;
            if (groupTip != null) groupTip.SetToolTip(groupBtn, "Разделы списка — сейчас " + ModeTitle(Sections.Mode) + ".\nНажмите, чтобы выбрать: по типу, свои разделы или без разделов.");
        }

        // Кнопка «Разделы» на главном экране.
        void ShowGroupingMenu()
        {
            var m = Menus.New();
            m.ShowCheckMargin = true;
            foreach (string mode in new[] { Sections.ByKind, Sections.Custom, Sections.None })
            {
                string md = mode;
                var mi = new ToolStripMenuItem(mode == Sections.ByKind ? "По типу: обход, программы, VPN" : mode == Sections.Custom ? "Свои разделы" : "Без разделов")
                { Checked = Sections.Mode == mode, Padding = new Padding(2, 4, 2, 4) };
                mi.Click += delegate { SetGrouping(md); };
                m.Items.Add(mi);
            }
            m.Items.Add(new ToolStripSeparator());
            Menus.Add(m.Items, "Новый раздел…", Glyph.Add, delegate { NewGroup(null); });
            if (Sections.Mode == Sections.Custom)
                Menus.Add(m.Items, "Перетащите карточку на заголовок раздела", "", null).Enabled = false;
            lastMenu = m;
            m.Show(groupBtn, new Point(0, groupBtn.Height));
        }

        void SetGrouping(string mode)
        {
            if (mode == Sections.Custom && (cfg.Groups == null || cfg.Groups.Count == 0))
            {
                // первый раз — свои разделы начинаются с привычных: их можно переименовать, удалить, добавить новые
                cfg.Groups = Sections.Order.Length > 0 && Sections.Mode == Sections.ByKind ? Sections.Order.ToList() : Sections.Default.ToList();
                foreach (Item it in cfg.Items) if (string.IsNullOrEmpty(it.Group)) it.Group = Sections.TypeOf(it);
            }
            cfg.Grouping = mode == Sections.ByKind ? null : mode;
            ApplyGrouping("Разделы: " + ModeTitle(mode) + "." + (mode == Sections.None ? " Карточки можно расставить в любом порядке." :
                mode == Sections.Custom ? " Нажмите на заголовок раздела, чтобы переименовать, удалить или сдвинуть его; карточку в другой раздел — «⋯» → «Раздел»." : ""));
        }

        void ApplyGrouping(string status)
        {
            Sections.Configure(cfg);
            EnsureGroups();
            VpnCtl.SortLast(cfg);
            cfg.StoreProfile();
            SaveCfg();
            SyncCards();
            MarkGroupBtn();
            Journal.Write("список", "разделы: " + ModeTitle(Sections.Mode) + (Sections.Order.Length > 0 ? " (" + string.Join(" → ", Sections.Order) + ")" : ""));
            if (status != null) Status(status);
        }

        // Свои разделы: карточкам без раздела — раздел по типу, если такой есть.
        void EnsureGroups()
        {
            if (Sections.Mode != Sections.Custom || cfg.Groups == null) return;
            foreach (Item it in cfg.Items)
                if ((string.IsNullOrEmpty(it.Group) || !cfg.Groups.Contains(it.Group)) && cfg.Groups.Contains(Sections.TypeOf(it)))
                    it.Group = Sections.TypeOf(it);
        }

        // Новый раздел; item — карточка, которую сразу в него перенести.
        void NewGroup(Item item)
        {
            string name = InputForm.Ask(this, "Новый раздел", "Название раздела — например, «Игры», «Работа» или «Музыка».", "Игры");
            if (name != null) AddGroup(name, item);
        }

        bool AddGroup(string name, Item item)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0 || name == Sections.NoGroup) return false;
            if (Sections.Mode != Sections.Custom) SetGrouping(Sections.Custom);
            if (cfg.Groups == null) cfg.Groups = new List<string>();
            if (!cfg.Groups.Contains(name)) cfg.Groups.Add(name);
            if (item != null) item.Group = name;
            ApplyGrouping("Раздел «" + name + "» добавлен" + (item != null ? ", в нём «" + item.Name + "»." : ". Перенести в него карточку — «⋯» на карточке → «Раздел»."));
            return true;
        }

        void RenameGroup(string name)
        {
            string nn = InputForm.Ask(this, "Переименовать раздел", "Новое название раздела «" + name + "»:", name);
            if (nn != null) RenameGroupTo(name, nn);
        }

        bool RenameGroupTo(string name, string nn)
        {
            nn = (nn ?? "").Trim();
            if (nn.Length == 0 || nn == name || cfg.Groups == null || !cfg.Groups.Contains(name)) return false;
            if (cfg.Groups.Contains(nn) || nn == Sections.NoGroup) { Status("Раздел «" + nn + "» уже есть."); return false; }
            ChangeSectionKey(name, nn);
            cfg.Groups[cfg.Groups.IndexOf(name)] = nn;
            foreach (Item it in cfg.Items) if (it.Group == name) it.Group = nn;
            ApplyGrouping("Раздел «" + name + "» теперь называется «" + nn + "».");
            return true;
        }

        void DeleteGroup(string name)
        {
            var inside = cfg.Items.Where(i => i.Group == name).ToList();
            if (inside.Count > 0 && !Ask("Удалить раздел «" + name + "»?", "Карточки из него (" + string.Join(", ", inside.Select(i => i.Name)) + ") не удалятся — они вернутся в раздел по своему типу, а если такого нет — в «" + Sections.NoGroup + "» внизу списка.", "Удалить раздел", "Отмена"))
                return;
            RemoveGroup(name);
        }

        void RemoveGroup(string name)
        {
            if (cfg.Groups == null) return;
            ChangeSectionKey(name, null);
            cfg.Groups.Remove(name);
            foreach (Item it in cfg.Items) if (it.Group == name) it.Group = null;
            ApplyGrouping("Раздел «" + name + "» удалён.");
        }

        void MoveToGroup(Item it, string group)
        {
            it.Group = group;
            ApplyGrouping("«" + it.Name + "» теперь в разделе «" + group + "».");
            RevealCard(it);
        }

        // «Раздел ▸» в меню карточки (свои разделы).
        void AddGroupMenu(ToolStripItemCollection items, Item it)
        {
            if (Sections.Mode != Sections.Custom) return;
            ToolStripMenuItem sub = Menus.Add(items, "Раздел", Glyph.Folder, null);
            var dd = sub.DropDown as ToolStripDropDownMenu;
            if (dd != null) { dd.ShowCheckMargin = true; dd.ShowImageMargin = false; }
            foreach (string g in cfg.Groups ?? new List<string>())
            {
                string gg = g;
                var mi = new ToolStripMenuItem(g) { Checked = Sections.Of(it) == g, Padding = new Padding(2, 3, 2, 3) };
                mi.Click += delegate { MoveToGroup(it, gg); };
                sub.DropDownItems.Add(mi);
            }
            sub.DropDownItems.Add(new ToolStripSeparator());
            var nw = new ToolStripMenuItem("Новый раздел…") { Padding = new Padding(2, 3, 2, 3) };
            nw.Click += delegate { NewGroup(it); };
            sub.DropDownItems.Add(nw);
        }
    }
}
