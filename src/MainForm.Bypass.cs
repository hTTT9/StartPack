// Обход только для выбранных программ (ByeDPI): добавление, выбор программ, подбор набора тестом, запуск.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace StartPack
{
    public partial class MainForm
    {
        // Программы, которые Старт-пак в этот раз открыл через обход (у остальных запущенных прокси может не быть).
        readonly HashSet<Item> openedViaBypass = new HashSet<Item>();

        async Task<Item> DownloadByeDpiFresh(Item card = null)
        {
            Status("Скачиваю ByeDPI " + Bypass.Version + " с GitHub…");
            string tmpDir = Path.Combine(Path.GetTempPath(), "StartPack");
            Directory.CreateDirectory(tmpDir);
            string zip = Path.Combine(tmpDir, "byedpi-" + Bypass.Version + ".zip");
            await DownloadUi("ByeDPI " + Bypass.Version, Bypass.Url, zip, card);
            await Task.Run(() => Bypass.InstallFromZip(zip));
            try { File.Delete(zip); } catch { }
            Status("ByeDPI " + Bypass.Version + " скачан, контрольная сумма совпала.");
            Journal.Write("добавление", "скачан ByeDPI " + Bypass.Version + " в " + Bypass.Dir);
            return Bypass.Template();
        }

        // «Добавить → Обход только для браузера и Discord»
        async Task AddByeDpi()
        {
            Item bd = Bypass.Find(cfg);
            if (bd == null)
            {
                if (!Ask("Обход только для выбранных программ",
                    "Старт-пак поставит ByeDPI — маленький прокси на этом ПК (github.com/hufrea/byedpi, около 130 КБ). Через него пойдут только отмеченные вами браузеры и Discord, остальные программы — как обычно.\n\n" +
                    "Это замена zapret для тех, кому обход нужен не везде. Карточка появится под zapret выключенной: включите её переключатель, когда захотите перейти, — zapret выключится сам, вместе они не работают.\n\n" +
                    "Голосовые каналы Discord через прокси не идут — для них по-прежнему нужен zapret или VPN.",
                    Bypass.Installed ? "Добавить" : "Скачать и добавить", "Отмена")) return;
                if (!Bypass.Installed)
                {
                    try { bd = await DownloadByeDpiFresh(null); }
                    catch (OperationCanceledException) { Status("Загрузка ByeDPI отменена."); return; }
                    catch (Exception ex) { Dlg.Info(this, "Не получилось скачать ByeDPI", ex.Message); Journal.Write("добавление", "ByeDPI не скачан: " + ex.Message); return; }
                }
                else bd = Bypass.Template();
                bd.Normalize();
                int z = cfg.Items.FindLastIndex(i => Sections.Of(i) == Sections.Bypass);   // в конец раздела «Обход блокировок»
                cfg.Items.Insert(z >= 0 ? z + 1 : 0, bd);
                cfg.StoreProfile();
                SaveCfg();
                SyncCards();
                Journal.Write("список", "добавлен обход для выбранных программ (ByeDPI)");
            }
            ChooseBypassApps(bd);
            if (!bd.Enabled) Status("ByeDPI добавлен под zapret и пока выключен. Чтобы перейти на него, включите его переключатель — zapret выключится сам.");
        }

        // zapret и ByeDPI не работают вместе: включили одного в «Запустить всё» — второго выключить.
        void ExclusiveToggle(Item it)
        {
            if (!it.Enabled) return;
            bool z = it.UpdateKind == "zapret", b = it.Special == "byedpi";
            if (!z && !b) return;
            var other = cfg.Items.Where(x => x != it && x.Enabled && (z ? x.Special == "byedpi" : x.UpdateKind == "zapret")).ToList();
            foreach (Item o in other) o.Enabled = false;
            if (other.Count > 0)
            {
                Status((z ? "Обход снова делает zapret — ByeDPI выключен" : "Обход теперь делает ByeDPI — zapret выключен") + " из «Запустить всё»: вместе они не работают.");
                Journal.Write("обход", "в «Запустить всё»: " + (z ? "zapret вместо ByeDPI" : "ByeDPI вместо zapret"));
            }
        }

        // Режим «обход для выбранных программ»: ByeDPI работает или включён в «Запустить всё», а zapret не работает.
        bool ByeDpiMode(HashSet<string> run)
        {
            Item bd = Bypass.Find(cfg);
            return bd != null && !Core.ZapretRunning(run) && (Bypass.Running(run) || bd.Enabled);
        }

        // Окно с переключателями: какие программы открывать через обход. Найденные браузеры не из списка — можно добавить.
        void ChooseBypassApps(Item bd)
        {
            var have = cfg.Items.Where(i => Bypass.ProxyKind(i) != null).ToList();
            var found = Bypass.DetectBrowsers().Where(b => !cfg.Items.Any(i => ZapretCtl.SameDir(Core.Expand(i.Path), b.Value))).ToList();
            using (var f = new BypassAppsForm(have, found))
            {
                if (testLog != null) { SnapDialog(f, testLog + ".bypass-apps.png"); Log("через обход можно: " + string.Join(", ", have.Select(i => i.Name).Concat(found.Select(b => b.Key + " (не в списке)")))); return; }
                if (f.ShowDialog(this) != DialogResult.OK) return;
                foreach (var kv in f.Existing) kv.Key.ViaBypass = kv.Value;
                foreach (var b in f.AddNew)
                {
                    var it = new Item { Name = b.Key, Path = b.Value, ProcessName = Path.GetFileNameWithoutExtension(b.Value), ViaBypass = true };
                    it.Normalize();
                    cfg.Items.Add(it);
                }
                VpnCtl.SortLast(cfg);
                cfg.StoreProfile();
                SaveCfg();
                SyncCards();
                var on = cfg.Items.Where(i => i.ViaBypass).Select(i => i.Name).ToList();
                Journal.Write("обход", "через ByeDPI: " + (on.Count > 0 ? string.Join(", ", on) : "ничего"));
                Status(on.Count > 0 ? "Через обход: " + string.Join(", ", on) + ". Открывайте их из Старт-пака." : "Ни одна программа не идёт через обход.");
            }
        }

        // Меню на карточке ByeDPI: наборы приёмов.
        void FillBypassPresets(ToolStripItemCollection items, Item bd)
        {
            BypassPreset cur = Bypass.Current(bd);
            foreach (BypassPreset p in Bypass.Presets)
            {
                BypassPreset pp = p;
                var mi = new ToolStripMenuItem(p.Name) { Checked = p == cur, ToolTipText = p.About + "\n" + p.Args, Padding = new Padding(2, 3, 2, 3) };
                mi.Click += async delegate { await BypassSwitch(bd, pp); };
                items.Add(mi);
            }
            if (cur == null) items.Add(new ToolStripMenuItem("свои параметры") { Checked = true, Enabled = false });
            ToolStrip owner = items.Count > 0 ? items[0].Owner : null;
            if (owner != null) owner.ShowItemToolTips = true;
        }

        async Task BypassSwitch(Item bd, BypassPreset p)
        {
            bd.Args = Bypass.ArgsFor(p);
            SaveCfg();
            Journal.Write("обход", "набор ByeDPI → " + p.Name);
            if (Core.IsRunning(bd, Core.RunningNames()))
            {
                await StopItem(bd);
                await Task.Delay(400);
                await RunOne(bd, false);
                Status("ByeDPI перезапущен с набором «" + p.Name + "».");
            }
            else Status("Набор «" + p.Name + "» включится при следующем запуске.");
            RefreshState();
        }

        // Перед запуском: программа через обход — сначала ByeDPI; ByeDPI вместе с zapret — предупредить.
        // false — запуск отменён.
        async Task<bool> BeforeLaunch(Item it, bool inSequence)
        {
            var running = Core.RunningNames();
            it.LaunchViaProxy = false;
            // ByeDPI при работающем zapret: вместе они не работают
            if (it.Special == "byedpi" && Core.ZapretRunning(running))
            {
                Item z = ZapretItem();
                if (inSequence || z == null)
                {
                    SetMsg(it, "не запущен: сейчас работает zapret, а вместе они не работают", true);
                    return false;
                }
                if (!Ask("Перейти с zapret на ByeDPI?", "Сейчас обход делает zapret — для всего ПК. Вместе с ByeDPI они не работают. Остановить zapret и запустить ByeDPI? Windows спросит права администратора.", "Перейти на ByeDPI", "Отмена"))
                    return false;
                await ZapretStop(z);
                if (Core.ZapretRunning()) return false;
            }
            // zapret при работающем ByeDPI
            if (it.UpdateKind == "zapret" && Bypass.Running(running))
            {
                Item bd0 = Bypass.Find(cfg);
                if (inSequence || bd0 == null)
                {
                    SetMsg(it, "не запущен: сейчас работает ByeDPI, а вместе они не работают", true);
                    return false;
                }
                if (!Ask("Перейти с ByeDPI на zapret?", "Сейчас обход делает ByeDPI — для отмеченных программ. Вместе с zapret они не работают. Остановить ByeDPI и запустить zapret?\n\nБраузеры, открытые через ByeDPI, после этого нужно будет открыть заново.", "Перейти на zapret", "Отмена"))
                    return false;
                await StopItem(bd0);
                openedViaBypass.Clear();
            }
            if (!it.ViaBypass || Bypass.ProxyKind(it) == null) return true;
            // отметка «через обход» действует только в режиме ByeDPI; при zapret программа открывается как обычно
            if (!ByeDpiMode(running)) return true;
            it.LaunchViaProxy = true;
            Item bd = Bypass.Find(cfg);
            if (bd == null || !Core.PathExists(bd.Path))
            {
                SetMsg(it, "отмечена «через обход», но ByeDPI нет в списке — «Добавить» → «Обход только для браузера и Discord»", true);
                return false;
            }
            if (!Bypass.Running(running))
            {
                int r = await RunOne(bd, false);
                if (r != 0 || !await HappCtl.WaitFor(() => Bypass.Running(Core.RunningNames()), 5000) || !await Task.Run(() => Bypass.Listening(5000)))
                {
                    SetMsg(it, "ByeDPI не запустился — откройте без обхода или посмотрите карточку ByeDPI", true);
                    return false;
                }
            }
            // Уже открыта не нами (сама при входе в Windows, Edge в фоне): Chromium не возьмёт прокси у второго запуска.
            if (Core.IsRunning(it, running) && !openedViaBypass.Contains(it))
            {
                if (inSequence)
                {
                    // «Запустить всё»: Discord перезапускаем сами (он только что стартовал), браузер с вкладками — не трогаем
                    if (Bypass.ProxyKind(it) != "discord")
                    {
                        SetMsg(it, "открыта без обхода — закройте её и нажмите «Запустить»", true);
                        Journal.Write("обход", it.Name + ": уже открыта без обхода, не трогаю");
                        return false;
                    }
                    Journal.Write("обход", it.Name + ": открыта без обхода — перезапускаю через ByeDPI");
                }
                else if (!Ask("«" + it.Name + "» уже открыта", "Она открыта без обхода (или работает в фоне). Чтобы она пошла через ByeDPI, её нужно закрыть и открыть заново из Старт-пака — браузер обычно восстанавливает вкладки сам.", "Закрыть и открыть через обход", "Отмена"))
                    return false;
                await StopItem(it);
                await HappCtl.WaitFor(() => !Core.IsRunning(it, Core.RunningNames()), 8000);
            }
            openedViaBypass.Add(it);
            return true;
        }

        // ---------------------------------------------------------------- подбор набора тестом

        async Task BypassTest(Item bd)
        {
            if (!Bypass.Installed) { Dlg.Info(this, "ByeDPI не установлен", "Нажмите «Установить» на карточке."); return; }
            if (Bypass.Curl == null) { Dlg.Info(this, "Тест не запустится", "В Windows нет curl.exe — он есть в Windows 10 начиная с версии 1803."); return; }
            if (!Ask("Подобрать набор?", "Старт-пак по очереди запустит ByeDPI с каждым из " + Bypass.Presets.Count + " наборов и проверит через него YouTube и Discord. Это займёт около минуты.\n\nНа время теста zapret и VPN нужно выключить — иначе сайты откроются и без ByeDPI, и тест соврёт.", "Начать", "Отмена")) return;
            Item z = ZapretItem();
            if (Core.ZapretRunning())
            {
                if (z == null || !Ask("Остановить zapret на время теста?", "Пока работает zapret, YouTube и Discord открываются и без ByeDPI. Остановить zapret? Windows спросит права администратора.", "Остановить", "Отмена")) return;
                await ZapretStop(z);
                if (Core.ZapretRunning()) return;
            }
            List<Item> paused = await PauseVpnsForTest();
            if (paused == null) return;
            bd.Busy = true;
            var results = new List<BypassResult>();
            BypassResult direct = null;
            try
            {
                SetMsg(bd, "проверяю без обхода…", false);
                direct = await Task.Run(() =>
                {
                    var d = new BypassResult { Total = Bypass.Targets.Length };
                    foreach (string[] t in Bypass.Targets) { if (Bypass.Fetch(t[1], 0, 8) >= 0) d.Ok++; else d.Failed.Add(t[0]); }
                    return d;
                });
                for (int i = 0; i < Bypass.Presets.Count; i++)
                {
                    BypassPreset p = Bypass.Presets[i];
                    SetMsg(bd, "проверяю набор " + (i + 1) + " из " + Bypass.Presets.Count + "…", false);
                    int port = 10850 + i;
                    BypassResult r = await Task.Run(() => Bypass.Test(p, port));
                    results.Add(r);
                    Journal.Write("обход", "тест «" + p.Name + "»: открылось " + r.Ok + " из " + r.Total + (r.Ms >= 0 ? ", " + r.Ms + " мс" : "") + (r.Failed.Count > 0 ? ", нет: " + string.Join(", ", r.Failed) : ""));
                }
            }
            catch (Exception ex) { Status("Тест не удался: " + ex.Message); Journal.Write("обход", "тест не удался: " + ex.Message); }
            bd.Busy = false;
            SetMsg(bd, null, false);
            await ResumeVpns(paused);
            if (results.Count == 0) return;

            var lines = results.Select(r => r.Preset.Name + ": " + (r.Started ? r.Ok + " из " + r.Total + (r.Ms >= 0 ? ", " + r.Ms + " мс" : "") : "не запустился")).ToList();
            string head = direct != null && direct.Ok == direct.Total
                ? "Без обхода всё и так открывается: у вашего провайдера сейчас нет блокировок YouTube и Discord (или работает другой обход).\n\n"
                : direct != null ? "Без обхода открылось " + direct.Ok + " из " + direct.Total + ".\n\n" : "";
            BypassResult best = Bypass.Best(results);
            if (best == null)
            {
                Dlg.Info(this, "Ни один набор не помог", head + string.Join("\n", lines) + "\n\nПопробуйте zapret или VPN.");
                return;
            }
            if (best.Preset == Bypass.Current(bd))
            {
                Dlg.Info(this, "Набор уже лучший", head + string.Join("\n", lines) + "\n\nЛучший — «" + best.Preset.Name + "», он и так выбран.");
                return;
            }
            if (Ask("Лучший набор — «" + best.Preset.Name + "»", head + string.Join("\n", lines) + "\n\nПереключиться на него?", "Переключить", "Оставить"))
                await BypassSwitch(bd, best.Preset);
        }
    }

    // Какие программы открывать через обход.
    public class BypassAppsForm : ThemedForm
    {
        public readonly List<KeyValuePair<Item, bool>> Existing = new List<KeyValuePair<Item, bool>>();
        public readonly List<KeyValuePair<string, string>> AddNew = new List<KeyValuePair<string, string>>();

        public BypassAppsForm(List<Item> have, List<KeyValuePair<string, string>> found)
        {
            Text = "Обход для выбранных программ";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;

            var t = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Padding = new Padding(S(26), S(18), S(26), S(22)) };
            Controls.Add(t);
            Label head = Lbl("Какие программы — через обход", "title");
            head.Margin = new Padding(0, 0, 0, S(4));
            t.Controls.Add(head);
            Label sub = Lbl("Отмеченные Старт-пак будет открывать через ByeDPI. Остальные программы ходят в интернет как обычно.\nПодходят браузеры на Chromium (Chrome, Opera GX, Edge, Яндекс, Brave, Vivaldi) и Discord.", "dim");
            sub.MaximumSize = new Size(S(520), 0);
            sub.Margin = new Padding(0, 0, 0, S(14));
            t.Controls.Add(sub);

            var rows = new List<Action>();
            foreach (Item it in have)
            {
                Item item = it;
                string hint = Bypass.ProxyKind(it) == "discord" ? "Чат и видео — через обход. Голосовые каналы через прокси не идут." : "Откроется с прокси ByeDPI.";
                var tg = new Toggle(it.Name, hint, it.ViaBypass) { Margin = new Padding(0, S(4), 0, S(8)) };
                tg.Fit();
                t.Controls.Add(tg);
                rows.Add(() => Existing.Add(new KeyValuePair<Item, bool>(item, tg.Checked)));
            }
            foreach (var b in found)
            {
                var bb = b;
                var tg = new Toggle("Добавить «" + b.Key + "» в список", "Найдена на этом ПК: " + b.Value, false) { Margin = new Padding(0, S(4), 0, S(8)) };
                tg.Fit();
                t.Controls.Add(tg);
                rows.Add(() => { if (tg.Checked) AddNew.Add(bb); });
            }
            if (have.Count == 0 && found.Count == 0)
            {
                Label none = Lbl("Браузеров на Chromium и Discord не нашлось. Добавьте программу в список («Добавить» → «Программа…») и отметьте её здесь.", "");
                none.MaximumSize = new Size(S(520), 0);
                t.Controls.Add(none);
            }

            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, S(16), 0, 0) };
            var ok = new FlatBtn("Сохранить", BtnKind.Primary, null) { DialogResult = DialogResult.OK };
            ok.Fit();
            var cancel = new FlatBtn("Отмена", BtnKind.Secondary, null) { DialogResult = DialogResult.Cancel, Margin = new Padding(0, 3, S(10), 3) };
            cancel.Fit();
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);
            t.Controls.Add(buttons);
            AcceptButton = ok;
            CancelButton = cancel;
            ok.Click += delegate { Existing.Clear(); AddNew.Clear(); foreach (Action a in rows) a(); };
        }
    }
}
