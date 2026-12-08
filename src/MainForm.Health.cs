// Плашка «как дела» под заголовком: одна строка — всё ли работает, а если нет — что именно и что нажать.

using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace StartPack
{
    public partial class MainForm
    {
        // Под заголовком раздела: сколько в нём работает (для VPN — что подключено).
        string SectionNote(string section)
        {
            var run = running ?? Core.RunningNames();
            var items = cfg.Items.Where(i => Sections.Of(i) == section && Core.PathExists(i.Path)).ToList();
            if (items.Count == 0) return null;
            if (Sections.Mode == Sections.ByKind && section == Sections.Vpn)
            {
                var on = items.Where(v => VpnCtl.IsConnected(v, vpn)).Select(v => v.Name).ToList();
                return on.Count > 0 ? "подключён " + string.Join(", ", on) : "не подключены";
            }
            int up = items.Count(i => Core.IsRunning(i, run));
            return up == 0 ? "ничего не запущено" : "работает " + up + " из " + items.Count;
        }

        // Звёздочка на карточке zapret, ByeDPI, TG WS Proxy: страница проекта на GitHub — спасибо авторам.
        void OpenCredit(Item it)
        {
            Credits.Project p = Credits.For(it);
            if (p == null) return;
            try { Core.ShellOpen(p.Url); }
            catch (Exception ex) { Status("Не открылось: " + ex.Message + " — " + p.Url); return; }
            Journal.Write("спасибо", "открыта страница: " + p.Url);
            Status("Открыл страницу «" + p.Who + "» на GitHub. Звезда ⭐ там вверху справа — простой способ сказать авторам спасибо.");
        }

        void SetCompact(bool on)
        {
            if (cfg.Compact == on && cards.Compact == on) return;
            cfg.Compact = on;
            cards.Compact = on;
            cards.Invalidate();
            MarkCompactBtn();
            SaveCfg();
            Status(on ? "Компактный список — вернуть обычный можно той же кнопкой рядом с профилем." : "Обычный список.");
        }

        ToolTip compactTip;

        void MarkCompactBtn()
        {
            if (compactBtn == null) return;
            compactBtn.Icon = cfg.Compact ? "" : "";
            compactBtn.Invalidate();
            if (compactTip != null) compactTip.SetToolTip(compactBtn, cfg.Compact ? "Обычный список: карточки крупнее" : "Компактный список: карточки ниже — помещается больше программ");
        }

        // Звезда Старт-паку на GitHub.
        void StarProject()
        {
            try { Core.ShellOpen(SelfUpdate.Page); }
            catch (Exception ex) { Status("Не открылось: " + ex.Message + " — " + SelfUpdate.Page); return; }
            Journal.Write("спасибо", "открыта страница Старт-пака на GitHub");
            Status("Спасибо! На странице Старт-пака нажмите «Star» вверху справа — так проект увидит больше людей.");
        }

        // Щелчок по заголовку раздела: поднять, опустить, вернуть как было. Порядок разделов — это и порядок «Запустить всё».
        void ShowSectionMenu(string section, Point at)
        {
            var order = Sections.Order.ToList();
            int i = order.IndexOf(section);
            var m = Menus.New();
            ToolStripMenuItem up = Menus.Add(m.Items, "Поднять раздел «" + section + "» выше", Glyph.Up, delegate { MoveSection(section, -1); });
            up.Enabled = i > 0;
            ToolStripMenuItem down = Menus.Add(m.Items, "Опустить раздел «" + section + "» ниже", Glyph.Down, delegate { MoveSection(section, +1); });
            down.Enabled = i < order.Count - 1;
            m.Items.Add(new ToolStripSeparator());
            if (Sections.Mode == Sections.Custom)
            {
                if (section != Sections.NoGroup)
                {
                    Menus.Add(m.Items, "Переименовать раздел…", Glyph.Edit, delegate { RenameGroup(section); });
                    Menus.Add(m.Items, "Удалить раздел", Glyph.Delete, delegate { DeleteGroup(section); });
                }
                Menus.Add(m.Items, "Новый раздел…", Glyph.Add, delegate { NewGroup(null); });
            }
            else
            {
                ToolStripMenuItem reset = Menus.Add(m.Items, "Как было: обход → программы → VPN", Glyph.Reset, delegate { SetSectionOrder(Sections.Default.ToList()); });
                reset.Enabled = !order.SequenceEqual(Sections.Default);
                Menus.Add(m.Items, "Свои разделы…", Glyph.Folder, delegate { SetGrouping(Sections.Custom); });
            }
            Menus.Add(m.Items, "Без разделов", "", delegate { SetGrouping(Sections.None); });
            lastMenu = m;
            m.Show(cards, at);
        }

        void MoveSection(string section, int dir)
        {
            var order = Sections.Order.ToList();
            int i = order.IndexOf(section), j = i + dir;
            if (i < 0 || j < 0 || j >= order.Count) return;
            order[i] = order[j];
            order[j] = section;
            SetSectionOrder(order);
        }

        void SetSectionOrder(System.Collections.Generic.List<string> order)
        {
            if (Sections.Mode == Sections.Custom) cfg.Groups = order.Where(g => g != Sections.NoGroup).ToList();
            else cfg.SectionOrder = order.SequenceEqual(Sections.Default) ? null : order;
            Sections.Configure(cfg);
            VpnCtl.SortLast(cfg);
            cfg.StoreProfile();
            SaveCfg();
            SyncCards();
            Journal.Write("список", "порядок разделов: " + string.Join(" → ", Sections.Order));
            Status("Порядок разделов: " + string.Join(" → ", Sections.Order) + ". «Запустить всё» идёт в том же порядке" +
                (Sections.Order[0] != Sections.Bypass ? " — обход блокировок лучше запускать первым, иначе программы стартуют без него." : "."));
        }

        void UpdateHealth()
        {
            if (health == null) return;
            Theme t = Theme.Current;
            var run = running ?? Core.RunningNames();
            // что должно работать: включённые в «Запустить всё», установленные, с процессом; VPN подключают по желанию
            var should = cfg.Items.Where(i => i.Enabled && Core.PathExists(i.Path) && Core.ProcNames(i).Length > 0 && !VpnCtl.IsVpn(i)).ToList();
            // пока подключён VPN, zapret на паузе нарочно (вместе они ломают Discord и YouTube) — это не «не запущен»
            var vpnOn = cfg.Items.Where(v => VpnCtl.IsVpn(v) && VpnCtl.IsConnected(v, vpn)).Select(v => v.Name).ToList();
            string note = "";
            if (vpnOn.Count > 0 && cfg.ZapretPauseForVpn && should.RemoveAll(i => i.UpdateKind == "zapret" && !Core.IsRunning(i, run)) > 0)
                note = " · zapret на паузе, пока подключён " + string.Join(", ", vpnOn);
            int up = should.Count(i => Core.IsRunning(i, run));
            var fails = netTargets.Where(x => x.State == "fail").ToList();
            var errs = cfg.Items.Where(i => i.MessageIsError && !string.IsNullOrEmpty(i.Message) && !i.Busy).ToList();

            if (runningAll)
            {
                healthAction = null;
                health.Set("Запускаю всё по очереди…", t.Blue, false, null);
            }
            else if (netChecking)
            {
                healthAction = null;
                health.Set("Проверяю связь…", t.Blue, false, null);
            }
            else if (fails.Count > 0)
            {
                NetTarget first = fails[0];
                healthAction = async () => await ExplainNet(first);
                health.Set("Не открывается: " + string.Join(", ", fails.Select(x => x.Name)) + " — нажмите, подскажу почему", t.Red, true,
                    "Старт-пак проверит, в чём дело, и предложит исправить одной кнопкой");
            }
            else if (errs.Count > 0)
            {
                Item e = errs[0];
                healthAction = () => { int i = cfg.Items.IndexOf(e); cards.Selected = e; cards.ScrollTo(i); cards.Focus(); };
                health.Set(e.Name + ": " + e.Message, t.Amber, true, "Показать карточку");
            }
            else if (should.Count > 0 && up == should.Count)
            {
                healthAction = null;
                bool netOk = netTargets.Count > 0 && netTargets.All(x => x.State == "ok");
                health.Set("Всё работает" + (netOk ? " — связь в порядке" : "") + note, t.Green, false, null);
            }
            else if (up > 0)
            {
                healthAction = null;
                health.Set("Работает " + up + " из " + should.Count + " — «Запустить всё» откроет остальное" + note, t.TextFaint, false,
                    "Не запущены: " + string.Join(", ", should.Where(i => !Core.IsRunning(i, run)).Select(i => i.Name)));
            }
            else
            {
                healthAction = null;
                health.Set(cfg.Items.Count == 0 ? "Список пуст — добавьте программы кнопкой «Добавить» внизу" : "Нажмите «Запустить всё», чтобы начать", t.TextFaint, false, null);
            }
        }
    }
}
