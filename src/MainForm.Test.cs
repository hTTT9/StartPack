// Самопроверка (/test <лог>) — только для разработки. Окна снимаются на втором мониторе.
// Ничего не меняет в Happ и не просит прав администратора.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace StartPack
{
    public partial class MainForm
    {
        [DllImport("user32.dll")]
        static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        static bool Env(string name) { return Environment.GetEnvironmentVariable(name) == "1"; }

        void TestListTools(Item app)
        {
            Action<bool, string> check = (ok, text) => Log((ok ? "ок  " : "ОШИБКА ") + text);
            var original = cfg.Items.ToList();
            var oldSize = ClientSize;
            bool compact = cards.Compact;
            var oldIcons = cfg.SectionIcons;
            var oldColors = cfg.SectionColors;
            var oldFolded = cfg.FoldedSections;
            cfg.SectionIcons = new Dictionary<string, string>();
            cfg.SectionColors = new Dictionary<string, int>();
            cfg.FoldedSections = new List<string>();
            cards.Compact = false;
            cards.RefreshList(true);
            Action<string, int, int> mouse = (method, x, y) =>
                typeof(CardList).GetMethod(method, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .Invoke(cards, new object[] { new MouseEventArgs(MouseButtons.Left, 1, x, y, 0) });
            Action<int, int> click = (x, y) => { mouse("OnMouseDown", x, y); mouse("OnMouseUp", x, y); };
            string key = SectionKey("Игры");
            ShowSectionMenu("Игры", new Point(S(60), S(20)));
            var sub = lastMenu.Items.OfType<ToolStripMenuItem>().First(x => x.Text == "Значок");
            sub.DropDownItems.OfType<ToolStripMenuItem>().First(x => x.Text == "Игры").PerformClick();
            lastMenu.Close();
            SetSectionColor(key, Color.MediumPurple);
            click(S(14), S(14));
            check(cards.Folded("Игры") && cards.SectionCount == 4, "сворачивание по стрелке сохраняет заголовок");
            string file = System.IO.Path.GetTempFileName();
            try
            {
                Core.ExportTo(cfg, file);
                Config read = Core.FromFile(file);
                check(read.FoldedSections.Contains(key) && read.SectionColors[key] == Color.MediumPurple.ToArgb()
                    && read.SectionIcons[key] == "\uE7FC", "цвет, значок и сворачивание после загрузки");
            }
            finally { Sections.Configure(cfg); System.IO.File.Delete(file); }
            Snap(this, testLog + ".folded.png");
            SetSearch(true);
            search.Text = app.Name.ToUpperInvariant();
            check(cards.Items.Contains(app) && cards.Items.All(x => x.Name.ToUpperInvariant().Contains(search.Text)), "поиск внутри свёрнутого раздела");
            search.Text = "zz_no_such_card_394";
            check(cards.Items.Count == 0, "поиск без совпадений");
            search.Clear();
            runningButton.PerformClick();
            check(onlyRunning && cards.Items.SequenceEqual(cfg.Items.Where(x => Core.IsRunning(x, running))), "фильтр запущенных программ");
            ClientSize = new Size(S(800), S(500));
            Application.DoEvents();
            Snap(this, testLog + ".running-small.png");
            check(searchField.Left >= searchButton.Right && searchField.Right <= runningButton.Left, "поиск помещается при ширине 800");
            SetSearch(false);
            check(starBtn.Visible && starBtn.Right < ovToggle.Left && searchButton.Right < btnPing.Left, "панели не перекрываются при ширине 800");
            Snap(this, testLog + ".small.png");
            ClientSize = oldSize;
            Application.DoEvents();
            check(cards.Folded("Игры") && cfg.Items.SequenceEqual(original), "выход из поиска сохраняет порядок и сворачивание");
            click(S(14), S(14));
            var run = cards.RunSection;
            string requested = null;
            cards.RunSection = s => requested = s;
            var play=cards.SectionPlay(0);
            click(play.Left+play.Width/2, S(14));
            cards.RunSection = run;
            bool enabled = app.Enabled;
            app.Enabled = true;
            check(requested == "Игры" && LaunchQueue(requested).SequenceEqual(new[] { app }), "кнопка запуска выбирает только свой раздел");
            app.Enabled = false;
            check(LaunchQueue(requested).Count == 0, "запуск раздела пропускает выключенные программы");
            app.Enabled = enabled;
            AddGroup("Пустой", null);
            SetSectionOrder(new List<string> { "Игры", "Пустой", Sections.Bypass, Sections.Apps, Sections.Vpn });
            ToggleSection("Пустой");
            cards.RefreshList(true);
            mouse("OnMouseDown", S(165), S(68));
            mouse("OnMouseMove", S(165), S(134));
            mouse("OnMouseUp", S(165), S(134));
            check(app.Group == "Пустой" && !cards.Folded("Пустой") && cfg.Items.Count == original.Count,
                "перенос на свёрнутый пустой раздел без смены индекса");
            mouse("OnMouseDown", S(165), S(99));
            mouse("OnMouseMove", S(165), S(22));
            mouse("OnMouseUp", S(165), S(22));
            check(app.Group == "Игры" && cfg.Items.SequenceEqual(original), "обратное перетаскивание на заголовок");
            mouse("OnMouseDown", S(95), S(16));
            mouse("OnMouseMove", S(95), S(134));
            mouse("OnMouseUp", S(95), S(134));
            check(cfg.Groups[0]=="Пустой" && cfg.Groups[1]=="Игры", "перетаскивание заголовка раздела");
            RemoveGroup("Пустой");
            cards.Tiles=true;
            cards.RefreshList(true);
            mouse("OnMouseDown",S(120),S(74));
            mouse("OnMouseMove",S(120),S(229));
            mouse("OnMouseUp",S(120),S(229));
            check(app.Group==Sections.Bypass,"перенос плитки в другой раздел");
            mouse("OnMouseDown",S(120),S(104));
            mouse("OnMouseMove",S(120),S(24));
            mouse("OnMouseUp",S(120),S(24));
            check(app.Group=="Игры" && cfg.Items.SequenceEqual(original),"перенос плитки обратно");
            cards.Tiles=false;
            cards.RefreshList(true);
            cards.Compact = compact;
            Snap(this, testLog + ".styled.png");
            cfg.SectionIcons = oldIcons;
            cfg.SectionColors = oldColors;
            cfg.FoldedSections = oldFolded;
            cards.RefreshList(true);
        }

        void TestAppearance()
        {
            Log((new Config().Compact ? "ок  " : "ОШИБКА ") + "новый список компактный");
            var sample = new Config { Items = cfg.Items.ToList(), Theme = cfg.Theme, Version=cfg.Version };
            sample.EnsureProfiles();
            bool frozen = Core.Frozen;
            Core.Frozen = true;
            string file = System.IO.Path.GetTempFileName();
            try
            {
                using (var f = new SettingsForm(sample,null,null))
                {
                    f.SelectTab(1);
                    f.Opacity = .01;
                    f.Show(this);
                    Application.DoEvents();
                    var controls = new List<Control>();
                    Action<Control> visit = null;
                    visit = x => { if (!x.Visible) return; controls.Add(x); foreach(Control child in x.Controls) visit(child); };
                    visit(f);
                    foreach (string title in new[]{"Плитки","Выше","Крупный","Круглые","Выкл"})
                        controls.OfType<FlatBtn>().Single(x=>x.Text==title && (title!="Выкл" || x.Parent.AccessibleName=="Анимации")).PerformClick();
                    controls.OfType<Button>().ElementAt(2).PerformClick();
                    Core.ExportTo(sample,file);
                    Config read = Core.FromFile(file);
                    bool ok = read.Tiles && !read.Compact && read.CardSize==1 && read.CardText==2 &&
                        read.Corners==2 && read.ReduceMotion && read.AccentRgb!=0 && !Theme.Motion;
                    Log((ok?"ок  ":"ОШИБКА ")+"оформление: выбор, предпросмотр и чтение настроек с диска");
                    Snap(f,testLog+".appearance.png");
                    controls.OfType<FlatBtn>().Single(x=>x.Text=="Вернуть стандартное оформление").PerformClick();
                    Log((sample.Compact && !sample.Tiles && sample.AccentRgb==0 && Theme.Motion && sample.CardSize==0 && sample.CardText==0 && sample.Corners==0 ?
                        "ок  ":"ОШИБКА ")+"сброс оформления");
                }
            }
            finally
            {
                Core.Frozen=frozen;
                Sections.Configure(cfg);
                ApplyLook();
                System.IO.File.Delete(file);
            }
        }

        async Task RunTest()
        {
            int previousLines = System.IO.File.Exists(testLog) ? System.IO.File.ReadLines(testLog).Count() : 0;
            Log("=== тест " + Core.Version + ": тема " + Theme.Mode + ", элементов " + cfg.Items.Count + ", профиль «" + cfg.ActiveProfile + "», профилей " + cfg.Profiles.Count + ", окно на экране " + Screen.FromControl(this).DeviceName);
            foreach (Item it in cfg.Items)
                Log("  " + it.Name + " | " + it.Path + " | процесс " + it.ProcessName + " | тип " + (it.Special.Length > 0 ? it.Special : "-") +
                    " | сторож " + it.Watch + " | ждать " + it.WaitReady + " | в профиле " + it.Enabled + " | свой автозапуск " + (AutoStartCtl.FindEntry(it) ?? "-"));
            Log("починка путей при загрузке: " + (Core.LastRepairs.Count > 0 ? string.Join(", ", Core.LastRepairs) : "не понадобилась"));
            foreach (Item it in cfg.Items) Log("  после починки: " + it.Name + " → " + it.Path + (Core.PathExists(it.Path) ? "" : "  [НЕ НАЙДЕН]") + (it.Special == "spotify" ? " | hostsfix " + it.HostsFixDir : ""));
            RefreshVpn();
            Log("VPN: Happ подключён " + vpn.Happ + ", INCY подключён " + vpn.Incy + ", Koala открыта " + vpn.KoalaRunning + ", сервер Happ " + (happServerName ?? "-"));
            Log("zapret и VPN: zapret работает = " + Core.ZapretRunning() + ", VPN подключён = " + AnyVpnConnected() +
                " (" + string.Join(", ", cfg.Items.Where(x => VpnCtl.IsVpn(x) && VpnCtl.IsConnected(x, vpn)).Select(x => x.Name)) + "), не держать вместе = " + cfg.ZapretPauseForVpn +
                ", «Запустить всё» пропустит zapret = " + (cfg.ZapretPauseForVpn && cfg.Items.Any(v => v.Enabled && VpnCtl.IsVpn(v) && v.HappAutoConnect && Core.PathExists(v.Path))));
            HappPreset cap = HappCtl.Capture();
            if (cap != null)
            {
                string det;
                Log("Happ: запомнился «" + cap.Name + "», совпадает с реестром: " + HappCtl.RoundTripOk(cap, out det));
            }
            Log("трей: " + (tray != null ? "значок есть, состояние " + trayState + ", подсказка «" + tray.Text + "»" : "нет"));
            foreach (Item z in cfg.Items.Where(i => i.UpdateKind == "zapret"))
                Log("zapret: стратегия " + ZapretCtl.Pretty(ZapretCtl.Current(z)) + ", всего стратегий " + ZapretCtl.Strategies(z).Count + ", тест есть: " + System.IO.File.Exists(ZapretCtl.TestScript(z) ?? "") +
                    ", YouTube WS: " + (ZapretCtl.YoutubeWs(z) == null ? "нет в этой версии" : ZapretCtl.YoutubeWs(z).Current + " (по умолчанию " + ZapretCtl.YoutubeWs(z).Default + ", режимы " + string.Join("/", ZapretCtl.YoutubeWs(z).Modes) + ")"));
            Log("уборка нашла: " + string.Join(" | ", Cleanup.Scan(cfg).Select(c => c.Title + " — " + c.Hint)));
            var swz = Stopwatch.StartNew();
            Detect.ForgetZapret();
            var allZ = Detect.ZapretAll();
            Log("zapret на ПК (" + swz.ElapsedMilliseconds + " мс): " + string.Join(" | ", allZ.Select(z => z.Root + " = " + z.Version)));
            Log("самый новый: " + (Detect.Zapret() ?? "-"));
            Log("службы zapret: " + string.Join(" | ", ZapretCtl.Services().Select(s => s.Name + " → " + s.Root)));
            foreach (Item z in cfg.Items.Where(i => i.UpdateKind == "zapret"))
                Log("zapret в списке: " + ZapretCtl.Dir(z) + ", чужие службы: " + ZapretCtl.Describe(ZapretCtl.Foreign(ZapretCtl.Dir(z))));
            Log("установлен: " + Setup.IsInstalled + ", из временной папки: " + Setup.FromTemp + ", установленная версия: " + (Setup.InstalledVersion() ?? "-"));

            if (Env("STARTPACK_TEST_UI37"))
            {
                await CheckNet(true);
                Log("связь: " + string.Join(", ", NetSummary()));
                // перенос карточки стрелкой: вторая карточка — вверх
                if (cfg.Items.Count >= 2)
                {
                    string before = string.Join(" / ", cfg.Items.Select(i => i.Name));
                    cards.Focus();
                    cards.Selected = cfg.Items[1];
                    PostMessage(cards.Handle, 0x100 /* WM_KEYDOWN */, (IntPtr)Keys.Up, IntPtr.Zero);
                    for (int k = 0; k < 5; k++) { Application.DoEvents(); Thread.Sleep(50); }
                    Log("стрелка вверх: было «" + before + "», стало «" + string.Join(" / ", cfg.Items.Select(i => i.Name)) + "»");
                    PostMessage(cards.Handle, 0x100, (IntPtr)Keys.Down, IntPtr.Zero);
                    for (int k = 0; k < 5; k++) { Application.DoEvents(); Thread.Sleep(50); }
                    Log("стрелка вниз: вернулось = " + (string.Join(" / ", cfg.Items.Select(i => i.Name)) == before));
                    Snap(this, testLog + ".selected.png");
                    cards.Selected = null;
                }
                // подсказка «Запуск с Windows»
                MaybeShowAutostartTip(true);
                SnapScreen(testLog + ".tip.png");
                Log("подсказка: показана = " + (autoTip != null) + ", подсветка = " + autoToggle.Glow + ", кнопка пинга видна = " + btnPing.Visible);
                HideAutostartTip();
                Log("подсказка после «Не сейчас»: есть = " + (autoTip != null) + ", отмечена показанной = " + cfg.TipAutostartShown);

                // ■ «Остановить»: тихий ping как тестовая программа
                var psi = new ProcessStartInfo("ping.exe", "-n 120 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false };
                Process pp = Process.Start(psi);
                var dummy = new Item { Name = "Тест-пинг", Path = @"C:\Windows\System32\PING.EXE", ProcessName = "PING" };
                cfg.Items.Insert(0, dummy);
                RefreshState();
                Log("тест-пинг: работает = " + Describe(dummy).Running + ", подсказка кнопки = «" + (Describe(dummy).Running ? "Остановить" : "Запустить") + "»");
                Snap(this, testLog + ".stop.png");
                await StopItem(dummy);
                Log("тест-пинг после ■: процесс закрыт = " + pp.HasExited + ", статус «" + Describe(dummy).Status + "»");
                cfg.Items.Remove(dummy);
                SyncCards();

                // оверлей: обычный и крупный «все программы» без состояния
                cfg.Overlay = true;
                Screen scr = Screen.AllScreens.FirstOrDefault(x => !x.Primary) ?? Screen.PrimaryScreen;
                cfg.OverlayX = scr.WorkingArea.Right - S(420); cfg.OverlayY = scr.WorkingArea.Top + S(40);
                cfg.OverlayClickThrough = false;
                ApplyOverlay();
                Snap(overlay, testLog + ".overlay.png");
                Log("оверлей: " + overlay.Width + "×" + overlay.Height);
                cfg.OverlayScale = 120; cfg.OverlayShow = "all"; cfg.OverlayStatus = false; cfg.OverlayOpacity = 100;
                ApplyOverlay();
                Snap(overlay, testLog + ".overlay-big.png");
                Log("оверлей крупный, все программы: " + overlay.Width + "×" + overlay.Height);
                cfg.OverlayScale = 85; cfg.OverlayShow = "running"; cfg.OverlayStatus = true; cfg.OverlayButtons = false; cfg.OverlayMs = false;
                ApplyOverlay();
                Snap(overlay, testLog + ".overlay-small.png");
                Log("оверлей мелкий, только запущенные, без кнопок: " + overlay.Width + "×" + overlay.Height);
                cfg.Overlay = false;
                ApplyOverlay();
                using (var f = new OverlaySettingsForm(cfg, null)) SnapDialog(f, testLog + ".overlay-settings.png");

                // экспорт → импорт
                string exp = System.IO.Path.Combine(Core.AppDir, "export-test.json");
                Core.ExportTo(cfg, exp);
                Config back = Core.FromFile(exp);
                Log("экспорт/импорт: программ " + cfg.Items.Count + " → " + back.Items.Count + ", совпадают имена = " +
                    cfg.Items.Select(i => i.Name).SequenceEqual(back.Items.Select(i => i.Name)) + ", тема " + back.Theme + ", оверлей-размер " + back.OverlayScale);
                string junk = System.IO.Path.Combine(Core.AppDir, "junk.json");
                System.IO.File.WriteAllText(junk, "{\"a\": 1}");
                try { Core.FromFile(junk); Log("импорт мусора: принят?!"); } catch (Exception ex) { Log("импорт мусора: отказ — " + ex.Message); }
                HandleSettingsRequest("import", exp);
                Log("после импорта: программ " + cfg.Items.Count + ", .bak есть = " + System.IO.File.Exists(Core.ConfigPath + ".bak"));
                cfg.Theme = "light"; cfg.Hotkey = false;
                HandleSettingsRequest("reset", null);
                Log("после сброса настроек: тема " + cfg.Theme + ", горячая клавиша " + cfg.Hotkey + ", программ " + cfg.Items.Count);
                HandleSettingsRequest("resetall", null);
                Log("после сброса всего: программ " + cfg.Items.Count + " (" + string.Join(", ", cfg.Items.Select(i => i.Name + (i.Enabled ? "" : " [выкл]"))) + ")");
                Snap(this, testLog + ".after-reset.png");
            }

            if (Env("STARTPACK_TEST_DEMO"))
            {
                // чистый список для снимка в README: VPN — как «не установлены», без названий серверов
                demo = true;
                cfg.Items.Clear();
                AddStandardSet();
                foreach (Item v in cfg.Items.Where(VpnCtl.IsVpn)) { v.Path = ""; v.ProcessName = "startpack-demo-none"; }
                RefreshState();
                happServerName = null; happGuid = null;
                await CheckUpdates(false);
                Status("Нажмите «Запустить всё» или запускайте программы по одной.");
                SyncCards();
                RefreshState();
                SnapFrame(this, testLog + ".demo.png");
            }

            if (Env("STARTPACK_TEST_SELFUPDATE"))
            {
                SelfUpdate.Info si = null;
                try { si = await SelfUpdate.Check(); } catch (Exception ex) { Log("самообновление: ошибка проверки — " + ex.Message); }
                Log("самообновление: " + (si == null ? "выпусков нет (" + SelfUpdate.LastError + ")" : "выпуск " + si.Version + ", новее = " + si.Newer + ", exe " + si.ExeUrl + ", sha256 " + (si.Sha256 ?? "-") + ", заметки «" + si.Notes + "»"));
                RefreshState();
                Log("кнопка «Обновить» вверху: видна = " + btnUpdate.Visible + ", «" + btnUpdate.Text + "»");
                Snap(this, testLog + ".selfupdate.png");
                await RunSelfUpdate();
                using (var f = new SettingsForm(cfg, null, null)) SnapDialog(f, testLog + ".settings-update.png");
                // проверка файла: правильная сумма и версия — можно ставить
                string me = Application.ExecutablePath;
                string hash;
                using (var fs = System.IO.File.OpenRead(me)) using (var h = System.Security.Cryptography.SHA256.Create())
                    hash = BitConverter.ToString(h.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
                Log("проверка своего exe как выпуска " + Core.Version + ": " + (SelfUpdate.Verify(me, new SelfUpdate.Info { Version = Core.Version, Sha256 = hash }) ?? "годится"));
                Log("с неверной суммой: " + SelfUpdate.Verify(me, new SelfUpdate.Info { Version = Core.Version, Sha256 = new string('0', 64) }));
                Log("с чужой версией: " + SelfUpdate.Verify(me, new SelfUpdate.Info { Version = "9.9", Sha256 = hash }));
            }

            if (Env("STARTPACK_TEST_KINDS"))
            {
                // «испорченные» карточки: тип и обновления не от той программы
                string happ = Detect.Happ() ?? @"C:\Program Files\Happ\Happ.exe";
                var c = new Config();
                c.Items.Add(new Item { Name = "Happ как Koala", Path = happ, ProcessName = "Happ", Special = "koala", UpdateKind = "zapret", Repo = "Flowseal/zapret-discord-youtube" });
                c.Items.Add(new Item { Name = "Блокнот с обновлениями zapret", Path = @"C:\Windows\notepad.exe", ProcessName = "notepad", Special = "happ", UpdateKind = "zapret", Repo = "Flowseal/zapret-discord-youtube" });
                c.Items.Add(new Item { Name = "Своя с GitHub", Path = @"C:\Windows\notepad.exe", ProcessName = "notepad", UpdateKind = "github-exe", Repo = "someone/tool", Asset = "tool.exe" });
                Item z = cfg.Items.FirstOrDefault(i => i.UpdateKind == "zapret");
                if (z != null) c.Items.Add(new Item { Name = "zapret без обновлений", Path = z.Path, ProcessName = "", Special = "incy" });
                string warp = Detect.Warp();
                if (warp != null) c.Items.Add(new Item { Name = "WARP без типа", Path = warp, ProcessName = "x" });
                // zapret 2.0 (ядро zapret2, bin\winws2.exe): карточка со сброшенным типом и старым процессом winws
                string z2 = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "startpack-test-zapret-discord-youtube-2.0.0");
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(z2, "bin"));
                System.IO.File.WriteAllText(System.IO.Path.Combine(z2, "service.bat"), "@echo off\r\nset \"LOCAL_VERSION=2.0.0\"\r\n");
                System.IO.File.WriteAllText(System.IO.Path.Combine(z2, "general (ALT).bat"), "@echo off\r\n");
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(z2, "bin", "winws2.exe"), new byte[0]);
                c.Items.Add(new Item { Name = "zapret 2.0 со сброшенным типом", Path = System.IO.Path.Combine(z2, "general (ALT).bat"), ProcessName = "winws" });
                Log("zapret 2.0: папка узнаётся = " + Core.IsZapretDir(z2) + ", тип по файлу = " + (Core.KindFromPath(System.IO.Path.Combine(z2, "general (ALT).bat")) ?? "-") +
                    ", версия = " + Core.ZapretVersion(z2) + ", zapret работает сейчас = " + Core.ZapretRunning());
                foreach (Item i in c.Items) i.Normalize();
                Core.Repair(c);
                foreach (Item i in c.Items)
                    Log("тип: «" + i.Name + "» → особый «" + i.Special + "», обновления «" + i.UpdateKind + "», репозиторий «" + i.Repo + "», процесс «" + i.ProcessName + "»");
                // окно «Изменить» для Happ: тип и обновления заблокированы
                Item hi = c.Items[0];
                using (var f = new ItemForm(hi, "Изменить: Happ")) SnapDialog(f, testLog + ".edit-kind-happ.png");
                using (var f = new ItemForm(c.Items[1], "Изменить: своя")) SnapDialog(f, testLog + ".edit-kind-own.png");

                // INCY
                string incy = Detect.Incy();
                Log("INCY найден: " + (incy ?? "нет") + ", настройки: " + (IncyCtl.PrefsFile(null) ?? "нет") + ", подключён сейчас: " + IncyCtl.Connected(null, Core.RunningNames(), false));
                string pf = IncyCtl.PrefsFile(null);
                if (pf != null)
                {
                    string copy = System.IO.Path.Combine(Core.AppDir, "incy-prefs-copy.json");
                    System.IO.File.Copy(pf, copy, true);
                    bool changed = IncyCtl.PresetFile(copy, true);
                    bool again = IncyCtl.PresetFile(copy, true);
                    Log("INCY автоподключение (на копии настроек): включено = " + changed + ", повторно ничего не меняет = " + !again +
                        ", в файле теперь: " + System.Text.RegularExpressions.Regex.Match(System.IO.File.ReadAllText(copy), "\"autoConnect\"\\s*:\\s*\\w+").Value);
                }
            }

            if (Env("STARTPACK_TEST_DIAG"))
            {
                // «Почему не работает?»: ситуации и ожидаемое действие
                var zi = Templates.ZapretAt(@"C:\zapret\general (ALT).bat");
                zi.Strategies.Add(new StrategyStat { Bat = "general (ALT5).bat", YtOk = true, DcOk = true, Score = 100, YtMs = 60, DcMs = 70 });
                var happ = new Item { Name = "Happ", Special = "happ" };
                var tg = new Item { Name = "TG WS Proxy", Repo = "Flowseal/tg-ws-proxy" };
                Func<Item> OnBd = () => { Item b = Bypass.Template(); b.Enabled = true; return b; };
                var cases = new List<Tuple<string, DiagState, string>>
                {
                    Tuple.Create("нет интернета", new DiagState { Target = "YouTube", Internet = false, Zapret = zi }, "recheck"),
                    Tuple.Create("через VPN не открывается вообще ничего", new DiagState { Target = "YouTube", Internet = false, Zapret = zi, VpnOn = new List<Item> { happ } }, "vpn-disconnect"),
                    Tuple.Create("zapret и VPN вместе", new DiagState { Target = "Discord", Zapret = zi, ZapretRunning = true, VpnOn = new List<Item> { happ } }, "stop-zapret"),
                    Tuple.Create("через VPN не открывается", new DiagState { Target = "YouTube", Zapret = zi, VpnOn = new List<Item> { happ } }, "vpn-disconnect"),
                    Tuple.Create("zapret нет в списке", new DiagState { Target = "YouTube" }, "add-zapret"),
                    Tuple.Create("папка zapret пропала", new DiagState { Target = "YouTube", Zapret = zi, ZapretFound = false }, "install-zapret"),
                    Tuple.Create("zapret не запущен", new DiagState { Target = "Discord", Zapret = zi }, "start-zapret"),
                    Tuple.Create("старый драйвер", new DiagState { Target = "YouTube", Zapret = zi, ZapretRunning = true, ForeignDrivers = 1 }, "takeover"),
                    Tuple.Create("стратегия, есть замер лучше", new DiagState { Target = "YouTube", Zapret = zi, ZapretRunning = true, Strategy = "general (ALT).bat", BetterStrategy = "general (ALT5).bat" }, "switch"),
                    Tuple.Create("стратегия, замеров нет", new DiagState { Target = "YouTube", Zapret = zi, ZapretRunning = true, Strategy = "general (ALT).bat" }, "test"),
                    Tuple.Create("Spotify без VPN", new DiagState { Target = "Spotify", Zapret = zi, VpnAll = new List<Item> { happ } }, "vpn-connect"),
                    Tuple.Create("Spotify через VPN", new DiagState { Target = "Spotify", VpnOn = new List<Item> { happ }, VpnAll = new List<Item> { happ } }, "recheck"),
                    Tuple.Create("Spotify через hosts", new DiagState { Target = "Spotify", Spotify = new Item { Name = "Spotify", Special = "spotify" }, SpotifyHostsIps = new List<string> { "185.4.64.180" }, VpnOn = new List<Item> { happ } }, "fixhosts"),
                    Tuple.Create("ByeDPI закрыт", new DiagState { Target = "YouTube", ByeDpi = OnBd() }, "start-item"),
                    Tuple.Create("ByeDPI есть, но выключен — основной обход zapret", new DiagState { Target = "YouTube", Zapret = zi, ByeDpi = Bypass.Template() }, "start-zapret"),
                    Tuple.Create("ByeDPI без программ", new DiagState { Target = "YouTube", ByeDpi = OnBd(), ByeDpiRunning = true }, "bypass-apps"),
                    Tuple.Create("набор ByeDPI не пробивает", new DiagState { Target = "Discord", ByeDpi = OnBd(), ByeDpiRunning = true, ViaBypassApps = 2, Zapret = zi }, "bypass-test"),
                    Tuple.Create("Telegram: прокси закрыт", new DiagState { Target = "Telegram", TgProxy = tg }, "start-item"),
                    Tuple.Create("Telegram: прокси без сервера", new DiagState { Target = "Telegram", TgProxy = tg, TgProxyRunning = true }, "restart-item"),
                };
                int bad = 0;
                foreach (var c in cases)
                {
                    DiagFix f = Diagnosis.For(c.Item2);
                    bool ok = f.Action == c.Item3;
                    if (!ok) bad++;
                    Log((ok ? "ок  " : "ОШИБКА ") + "подсказка «" + c.Item1 + "» → " + f.Title + " | " + (f.Action ?? "-") + (ok ? "" : " (ждали " + c.Item3 + ")") + " | кнопка «" + (f.Label ?? "Понятно") + "»");
                }
                string better = Diagnosis.BetterStrategy(zi, "YouTube", new List<string> { "general (ALT).bat", "general (ALT5).bat" });
                Log((better == "general (ALT5).bat" ? "ок  " : "ОШИБКА ") + "лучшая стратегия по замерам: " + (better ?? "-"));
                Log("подсказки: ошибок " + bad);
                // снимки окна подсказки
                foreach (int k in new[] { 2, 8, 10, 12 })
                {
                    DiagFix f = Diagnosis.For(cases[k].Item2);
                    using (var m = new MsgForm(f.Title, f.Text + "\n\nПроверка связи: нет ответа (тайм-аут).", f.Label ?? "Понятно", f.Label != null ? "Закрыть" : null))
                        SnapDialog(m, testLog + ".diag-" + k + ".png");
                }
                // настоящее состояние ПК: подсказка для каждой красной таблетки
                await CheckNet(true);
                Log("связь: " + string.Join(", ", NetSummary()));
                foreach (NetTarget t in netTargets.Where(x => x.State == "fail").ToList()) await ExplainNet(t);
                Snap(this, testLog + ".diag-main.png");
            }

            if (Env("STARTPACK_TEST_UI2"))
            {
                // разделы, плашка состояния, всплывающая полоска, компактный вид, вкладки настроек — в обеих темах
                Log("порядок по разделам: " + string.Join(" | ", cfg.Items.Select(i => Sections.Of(i) + ": " + i.Name)));
                bool ordered = cfg.Items.Select(Sections.Rank).SequenceEqual(cfg.Items.Select(Sections.Rank).OrderBy(r => r));
                Log((ordered ? "ок  " : "ОШИБКА ") + "карточки идут по разделам: обход → программы → VPN");
                UpdateHealth();
                Log("плашка состояния: «" + health.Text + "»");
                // внутри раздела порядок человека: Happ можно поставить выше WARP, и он там останется
                {
                    Core.Frozen = true;
                    var before = cfg.Items.ToList();
                    Item warp = cfg.Items.FirstOrDefault(x => x.Special == "warp"), happ = cfg.Items.FirstOrDefault(x => x.Special == "happ");
                    if (warp != null && happ != null)
                    {
                        int wi = cfg.Items.IndexOf(warp), hi = cfg.Items.IndexOf(happ);
                        Item a = cfg.Items[Math.Max(wi, hi)];
                        cfg.Items.RemoveAt(Math.Max(wi, hi));
                        cfg.Items.Insert(Math.Min(wi, hi), a);
                        SyncCards();
                        string file = System.IO.Path.GetTempFileName();
                        try
                        {
                            Core.ExportTo(cfg, file);
                            Config loaded = Core.FromFile(file);
                            VpnCtl.SortLast(loaded);
                            bool same = loaded.Items.Select(i => i.Name).SequenceEqual(cfg.Items.Select(i => i.Name));
                            Log((same ? "ок  " : "ОШИБКА ") + "порядок карточек после чтения настроек с диска");
                        }
                        finally { Sections.Configure(cfg); System.IO.File.Delete(file); }
                        bool kept = cfg.Items.IndexOf(a) == Math.Min(wi, hi);
                        Log((kept ? "ок  " : "ОШИБКА ") + "в разделе VPN «" + a.Name + "» переставлен выше и остался там после раскладки по разделам");
                    }
                    // порядок разделов: VPN выше программ
                    SetSectionOrder(new List<string> { Sections.Bypass, Sections.Vpn, Sections.Apps });
                    string got = string.Join(" → ", cfg.Items.Select(Sections.Of).Distinct());
                    Log((got == Sections.Bypass + " → " + Sections.Vpn + " → " + Sections.Apps ? "ок  " : "ОШИБКА ") + "разделы переставлены: " + got);
                    Snap(this, testLog + ".sections-swapped.png");
                    SetSectionOrder(Sections.Default.ToList());
                    cfg.Items = before;
                    SyncCards();
                    Core.Frozen = false;
                    Log((cfg.SectionOrder == null ? "ок  " : "ОШИБКА ") + "порядок разделов вернулся «как было»");
                }
                // разделы: без разделов и свои разделы (создать, перенести карточку, переименовать, удалить)
                {
                    Core.Frozen = true;
                    var before = cfg.Items.ToList();
                    var keepGroups = cfg.Items.Select(x => x.Group).ToList();
                    string keepMode = cfg.Grouping;
                    List<string> keepList = cfg.Groups == null ? null : cfg.Groups.ToList();
                    ShowGroupingMenu();
                    Application.DoEvents();
                    using (var shot = new Bitmap(lastMenu.Width, lastMenu.Height))
                    {
                        lastMenu.DrawToBitmap(shot, lastMenu.ClientRectangle);
                        shot.Save(testLog + ".groups-menu.png", ImageFormat.Png);
                    }
                    lastMenu.Items[2].PerformClick();
                    lastMenu.Close();
                    Log((cards.SectionCount == 0 ? "ок  " : "ОШИБКА ") + "без разделов: заголовков нет (" + cards.SectionCount + ")");
                    Snap(this, testLog + ".groups-none.png");
                    cfg.Groups = null;
                    foreach (Item x in cfg.Items) x.Group = null;
                    ShowGroupingMenu();
                    lastMenu.Items[1].PerformClick();
                    lastMenu.Close();
                    Log((cfg.Groups != null && cfg.Groups.SequenceEqual(Sections.Default) ? "ок  " : "ОШИБКА ") + "свои разделы начинаются с привычных: " + string.Join(", ", cfg.Groups ?? new List<string>()));
                    Item app = cfg.Items.FirstOrDefault(x => Sections.TypeOf(x) == Sections.Apps);
                    if (app != null)
                    {
                        AddGroup("Игры", app);
                        Log((Sections.Of(app) == "Игры" && Sections.Order.Contains("Игры") ? "ок  " : "ОШИБКА ") + "новый раздел «Игры», в нём «" + app.Name + "»");
                        SetSectionOrder(new List<string> { "Игры", Sections.Bypass, Sections.Apps, Sections.Vpn });
                        Log((cfg.Items[0] == app ? "ок  " : "ОШИБКА ") + "раздел «Игры» поднят наверх: первая карточка «" + cfg.Items[0].Name + "»");
                        TestListTools(app);
                        Snap(this, testLog + ".groups-custom.png");
                        RenameGroupTo("Игры", "Мои игры");
                        Log((app.Group == "Мои игры" && !cfg.Groups.Contains("Игры") ? "ок  " : "ОШИБКА ") + "раздел переименован: " + string.Join(", ", cfg.Groups));
                        RemoveGroup("Мои игры");
                        Log((Sections.Of(app) == Sections.Apps && cfg.Items.Contains(app) && !cfg.Groups.Contains("Мои игры") ? "ок  " : "ОШИБКА ") + "раздел удалён, карточка вернулась в «" + Sections.Of(app) + "»");
                        bool ordered2 = cfg.Items.Select(Sections.Rank).SequenceEqual(cfg.Items.Select(Sections.Rank).OrderBy(r => r));
                        Log((ordered2 ? "ок  " : "ОШИБКА ") + "свои разделы: карточки идут по разделам: " + string.Join(" | ", cfg.Items.Select(i => Sections.Of(i) + ": " + i.Name)));
                    }
                    cfg.Grouping = keepMode;
                    cfg.Groups = keepList;
                    cfg.Items = before;
                    for (int k = 0; k < before.Count; k++) before[k].Group = keepGroups[k];
                    Sections.Configure(cfg);
                    SyncCards();
                    MarkGroupBtn();
                    Core.Frozen = false;
                    Log((Sections.Mode == Sections.ByKind && cards.SectionCount == 3 ? "ок  " : "ОШИБКА ") + "разделы вернулись «по типу» (" + cards.SectionCount + ")");
                }
                TestAppearance();
                string startTheme = Theme.Current.Dark ? "dark" : "light";
                foreach (string th in new[] { startTheme, startTheme == "dark" ? "light" : "dark" })
                {
                    Theme.Apply(th);
                    ApplyTheme();
                    cards.Compact = false;
                    Status("Так выглядит сообщение о том, что только что произошло: оно само исчезнет через несколько секунд.");
                    await Task.Delay(300);
                    Snap(this, testLog + ".ui-" + th + ".png");
                    // снимок окна рисует полоску под карточками (особенность снимка «в память») — её отдельно
                    Log((toast.Visible ? "ок  " : "ОШИБКА ") + "всплывающая полоска показана: " + toast.Width + "×" + toast.Height + " у нижнего края, на " + (body.ClientSize.Height - toast.Bottom) + " пикс. выше края");
                    using (var tb = new Bitmap(toast.Width, toast.Height))
                    {
                        toast.DrawToBitmap(tb, new Rectangle(0, 0, toast.Width, toast.Height));
                        tb.Save(testLog + ".toast-" + th + ".png", ImageFormat.Png);
                    }
                    cards.Compact = true;
                    cards.Invalidate();
                    toast.Visible = false;
                    await Task.Delay(200);
                    Snap(this, testLog + ".ui-compact-" + th + ".png");
                    var initialSize=ClientSize;
                    ClientSize=new Size(S(1760),initialSize.Height);
                    Application.DoEvents();
                    Snap(this,testLog+".wide-"+th+".png");
                    ClientSize=initialSize;
                    Application.DoEvents();
                    cards.Compact = false;
                    cards.Tiles = true;
                    cards.RefreshList(true);
                    await Task.Delay(180);
                    Snap(this,testLog+".tiles-"+th+".png");
                    cards.Style(cfg);
                    cards.Invalidate();
                    int tabs;
                    using (var probe = new SettingsForm(cfg, null, null)) tabs = probe.TabCount;
                    for (int k = 0; k < tabs; k++)
                        using (var f = new SettingsForm(cfg, null, null))   // окно после снимка закрывается — каждая вкладка в своём
                        {
                            f.SelectTab(k);
                            SnapDialog(f, testLog + ".settings-" + k + "-" + th + ".png");
                        }
                }
                Theme.Apply(cfg.Theme);
                ApplyTheme();
                Log("снимки нового интерфейса готовы");
            }

            if (Env("STARTPACK_TEST_NEWS"))
            {
                // «Что нового», знакомство, «Вышла новая версия» — в обеих темах
                Log((WhatsNew.Since("3.9.3").Select(x=>x.Version).SequenceEqual(new[]{"3.9.7","3.9.5","3.9.4"}) &&
                    WhatsNew.Since("3.9.4").Select(x=>x.Version).SequenceEqual(new[]{"3.9.7","3.9.5"}) &&
                    WhatsNew.Since("3.9.5").Select(x=>x.Version).SequenceEqual(new[]{"3.9.7"}) &&
                    WhatsNew.Since(Core.Version).Count == 0 && WhatsNew.Current.Version == Core.Version ? "ок  " : "ОШИБКА ") +
                    "«Что нового» после обновления с 3.9.3: выпусков " + WhatsNew.Since("3.9.3").Count + ", новинок " + WhatsNew.Since("3.9.3").Sum(r => r.Items.Count));
                string notes = "- Первая новинка с **жирным** словом.\n- Вторая новинка, [ссылка](https://example.com).\n\nКак установить: скачайте архив.";
                var parsed = WhatsNew.FromNotes(notes);
                Log((parsed.Count == 2 && parsed[0].Short == "Первая новинка с жирным словом." && parsed[1].Short == "Вторая новинка, ссылка." ? "ок  " : "ОШИБКА ") +
                    "строки выпуска с GitHub: " + string.Join(" | ", parsed.Select(x => x.Short)));
                DateTime now = DateTime.Now;
                string at = now.AddDays(-1).ToString("o", System.Globalization.CultureInfo.InvariantCulture), old = now.AddDays(-3.1).ToString("o", System.Globalization.CultureInfo.InvariantCulture);
                bool due = OfferDue(null, null, "3.9.5", now) && !OfferDue("3.9.5", at, "3.9.5", now) && OfferDue("3.9.5", old, "3.9.5", now) && OfferDue("3.9.5", at, "3.9.6", now);
                Log((due ? "ок  " : "ОШИБКА ") + "окно обновления: сразу, не чаще раза в 3 дня, о новой версии — сразу");
                var rt = WhatsNew.FromJson(WhatsNew.ToJson(), Core.Version);
                Log((rt.Count == WhatsNew.Current.Items.Count && rt[0].Title == "Подбор стратегии zapret" && rt.Select(x=>x.Title).SequenceEqual(WhatsNew.Current.Items.Select(x=>x.Title)) && rt[0].Details==WhatsNew.Current.Items[0].Details && rt.All(x => x.Title.IndexOf("очень важное обновление", StringComparison.OrdinalIgnoreCase)<0) && rt.All(x => x.Action == null) && rt[0].Steps.Length == WhatsNew.Current.Items[0].Steps.Length ? "ок  " : "ОШИБКА ") +
                    "whatsnew.json: новинок " + rt.Count + ", с шагами и «Подробнее», без кнопок новой версии");
                string startTheme = Theme.Current.Dark ? "dark" : "light";
                foreach (string th in new[] { startTheme, startTheme == "dark" ? "light" : "dark" })
                {
                    Theme.Apply(th);
                    ApplyTheme();
                    List<NewsItem> items = WhatsNew.Current.Items;
                    string sub = "Старт-пак обновлён до " + Core.Version + " — список программ и настройки на месте. Нажмите «Подробнее», чтобы узнать, как пользоваться новым.";
                    using (var f = new WhatsNewForm("Что нового в " + Core.Version, sub, items, "Понятно", null, "Все изменения на GitHub", SelfUpdate.ReleasesPage))
                        SnapDialog(f, testLog + ".news-" + th + ".png");
                    using (var f = new WhatsNewForm("Что нового в " + Core.Version, sub, items, "Понятно", null, "Все изменения на GitHub", SelfUpdate.ReleasesPage))
                    {
                        f.StartPosition = FormStartPosition.Manual;
                        f.Location = new Point(Left + S(40), Top + S(30));
                        f.Opacity = 0.01;
                        f.Show(this);
                        Application.DoEvents();
                        bool fits = f.ScrollListToEnd();
                        using (var help = new HelpForm())
                        {
                            help.Opacity = 0.01;
                            help.Show(this);
                            Application.DoEvents();
                            var flow = help.Controls.OfType<FlowLayoutPanel>().Single();
                            var last = flow.Controls.OfType<TableLayoutPanel>().Last();
                            flow.AutoScrollPosition = new Point(0, flow.VerticalScroll.Maximum);
                            Application.DoEvents();
                            bool visible = last.Top >= 0 && last.Bottom <= flow.ClientSize.Height && !flow.HorizontalScroll.Visible;
                            Log((visible ? "ок  " : "ОШИБКА ") + "«Возможности»: последний раздел виден целиком, " + th);
                            Snap(help, testLog + ".help-bottom-" + th + ".png");
                        }
                        Application.DoEvents();
                        Log((fits ? "ок  " : "ОШИБКА ") + "«Что нового» прокручено до конца: последняя карточка видна целиком");
                        Snap(f, testLog + ".news-bottom-" + th + ".png");
                        f.Close();
                    }
                    using (var f = new WhatsNewForm("Что нового в " + Core.Version, sub, items, "Понятно", null, "Все изменения на GitHub", SelfUpdate.ReleasesPage))
                    {
                        f.ShowDetail(0);
                        SnapDialog(f, testLog + ".news-detail-" + th + ".png");
                    }
                    using (var f = new WhatsNewForm("Добро пожаловать в Старт-пак", "Старт-пак запускает нужные программы одной кнопкой и следит, чтобы YouTube, Discord, Telegram и Spotify работали. Пять вещей, которые стоит знать:",
                        WhatsNew.Welcome, "Начать", null, null, null))
                        SnapDialog(f, testLog + ".welcome-" + th + ".png");
                    using (var f = new WhatsNewForm("Вышел Старт-пак " + Core.Version, "У вас 3.9.5. Обновление займёт несколько секунд: Старт-пак скачает новую версию с GitHub, проверит её и перезапустится. Список программ и настройки сохранятся.",
                        WhatsNew.FromNotes(notes), "Обновить сейчас", "Позже", "Подробнее на GitHub", SelfUpdate.ReleasesPage))
                        SnapDialog(f, testLog + ".update-offer-" + th + ".png");
                    using (var f = new WhatsNewForm("Вышел Старт-пак " + Core.Version, "У вас 3.9.5. Вот что изменится — «Подробнее» расскажет о каждой новинке. Обновление займёт несколько секунд: Старт-пак скачает новую версию с GitHub, проверит её и перезапустится. Список программ и настройки сохранятся.",
                        rt, "Обновить сейчас", "Позже", "Подробнее на GitHub", SelfUpdate.ReleasesPage))
                        SnapDialog(f, testLog + ".update-offer-rich-" + th + ".png");
                }
                Theme.Apply(cfg.Theme);
                ApplyTheme();
                Log("окна «Что нового» сняты в двух темах");
            }

            if (Env("STARTPACK_TEST_BYEDPI"))
            {
                // обход для выбранных программ: установка, подходящие программы, параметры запуска, работа прокси
                string tmpZip = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "startpack-test-byedpi.zip");
                System.IO.File.WriteAllText(tmpZip, "не архив");
                bool rejected = false;
                try { Bypass.InstallFromZip(tmpZip); } catch (Exception ex) { rejected = ex.Message.Contains("контрольная сумма"); }
                Log((rejected ? "ок  " : "ОШИБКА ") + "подменённый архив ByeDPI не ставится");
                try
                {
                    using (var wc = Core.NewClient()) await wc.DownloadFileTaskAsync(Bypass.Url, tmpZip);
                    Bypass.InstallFromZip(tmpZip);
                    Log((Bypass.Installed ? "ок  " : "ОШИБКА ") + "ByeDPI " + Bypass.Version + " поставлен: " + Bypass.Exe + " (" + new System.IO.FileInfo(Bypass.Exe).Length / 1024 + " КБ)");
                }
                catch (Exception ex) { Log("ОШИБКА ByeDPI не скачался: " + ex.Message); }
                try { System.IO.File.Delete(tmpZip); } catch { }

                var kinds = new[]
                {
                    Tuple.Create(@"C:\Program Files\Google\Chrome\Application\chrome.exe", "chromium"),
                    Tuple.Create(@"C:\Users\u\AppData\Local\Programs\Opera GX\launcher.exe", "chromium"),
                    Tuple.Create(@"C:\Users\u\AppData\Local\Yandex\YandexBrowser\Application\browser.exe", "chromium"),
                    Tuple.Create(@"C:\Games\Other\browser.exe", (string)null),
                    Tuple.Create(@"C:\Users\u\AppData\Local\Discord\Update.exe", "discord"),
                    Tuple.Create(@"C:\Windows\notepad.exe", (string)null),
                };
                foreach (var k in kinds)
                {
                    string got = Bypass.ProxyKind(new Item { Path = k.Item1, Special = "" });
                    Log((got == k.Item2 ? "ок  " : "ОШИБКА ") + "через обход можно: " + System.IO.Path.GetFileName(k.Item1) + " → " + (got ?? "нет"));
                }
                var chrome = new Item { Name = "Chrome", Path = kinds[0].Item1, Args = "--profile-directory=Default", Special = "", ViaBypass = true, LaunchViaProxy = true };
                var disc = new Item { Name = "Discord", Path = kinds[4].Item1, Args = "--processStart Discord.exe", Special = "", ViaBypass = true, LaunchViaProxy = true };
                string ca = Bypass.WithProxy(chrome, chrome.Args), da = Bypass.WithProxy(disc, disc.Args);
                Log((ca == "--profile-directory=Default --proxy-server=\"socks5://127.0.0.1:10801\"" ? "ок  " : "ОШИБКА ") + "Chrome запускается с: " + ca);
                Log((da == "--processStart Discord.exe --process-start-args \"--proxy-server=socks5://127.0.0.1:10801\"" ? "ок  " : "ОШИБКА ") + "Discord запускается с: " + da);
                chrome.LaunchViaProxy = false;
                Log((Bypass.WithProxy(chrome, chrome.Args) == chrome.Args ? "ок  " : "ОШИБКА ") + "при zapret (не в режиме ByeDPI) — без прокси, даже с отметкой «через обход»");
                chrome.ViaBypass = false; chrome.LaunchViaProxy = true;
                Log((Bypass.WithProxy(chrome, chrome.Args) == chrome.Args ? "ок  " : "ОШИБКА ") + "без отметки — без прокси");
                Log((!Bypass.Template().Enabled ? "ок  " : "ОШИБКА ") + "ByeDPI добавляется выключенным: основной обход — zapret");
                // zapret и ByeDPI не включаются в «Запустить всё» вместе
                Core.Frozen = true;
                var zt = Templates.ZapretAt(@"C:\zapret\general (ALT).bat"); zt.Enabled = true;
                var bt = Bypass.Template(); bt.Enabled = false;
                cfg.Items.Add(zt); cfg.Items.Add(bt);
                var realZ = cfg.Items.Where(x => x != zt && x != bt && (x.UpdateKind == "zapret" || x.Special == "byedpi")).ToList();
                var realOn = realZ.ToDictionary(x => x, x => x.Enabled);
                bt.Enabled = true; ExclusiveToggle(bt);
                bool a1 = !zt.Enabled && bt.Enabled;
                zt.Enabled = true; ExclusiveToggle(zt);
                bool a2 = zt.Enabled && !bt.Enabled;
                cfg.Items.Remove(zt); cfg.Items.Remove(bt);
                foreach (var kv in realOn) kv.Key.Enabled = kv.Value;
                Core.Frozen = false;
                Log((a1 && a2 ? "ок  " : "ОШИБКА ") + "включили ByeDPI — zapret выключился, и наоборот");
                Item bdt = Bypass.Template();
                Log((Bypass.Current(bdt) == Bypass.Presets[0] && bdt.Args.StartsWith("-i 127.0.0.1 ") ? "ок  " : "ОШИБКА ") + "ByeDPI слушает только этот ПК: " + bdt.Args);
                Log((Core.KindFromPath(Bypass.Exe) == "byedpi" ? "ок  " : "ОШИБКА ") + "ciadpi.exe узнаётся как ByeDPI");

                if (Bypass.Installed && Bypass.Curl != null)
                {
                    var probe = new[] { new[] { "example.com", "https://example.com/" } };
                    for (int i = 0; i < Bypass.Presets.Count; i++)
                    {
                        BypassPreset p = Bypass.Presets[i];
                        int port = 10870 + i;
                        BypassResult r = await Task.Run(() => Bypass.Test(p, port, probe));
                        Log((r.Started ? "ок  " : "ОШИБКА ") + "набор «" + p.Name + "»: запустился " + r.Started + ", через прокси открылось " + r.Ok + " из " + r.Total + (r.Ms >= 0 ? " (" + r.Ms + " мс)" : ""));
                    }
                    Log((!Bypass.Running(Core.RunningNames()) ? "ок  " : "ОШИБКА ") + "после проверки ByeDPI не остался работать");

                    // браузер с параметром Старт-пака действительно ходит через ByeDPI: со своим временным профилем, без окна
                    var brs = Bypass.DetectBrowsers();
                    if (brs.Count > 0 && !Core.RunningNames().Contains("ciadpi"))
                    {
                        var b = brs[0];
                        var bi = new Item { Name = b.Key, Path = b.Value, Special = "", ViaBypass = true, LaunchViaProxy = true };
                        Func<bool, Task<string>> dump = blank => Task.Run(() =>
                        {
                            string prof = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "startpack-test-browser-" + Guid.NewGuid().ToString("N").Substring(0, 6));
                            string args = "--headless=new --disable-gpu --no-first-run --no-default-browser-check --user-data-dir=\"" + prof + "\" --dump-dom ";
                            var psi = new ProcessStartInfo(b.Value, blank ? args + "about:blank" : Bypass.WithProxy(bi, args + "https://example.com/"))
                            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                            string o = "";
                            using (Process pr = Process.Start(psi))
                            {
                                pr.BeginErrorReadLine();
                                var read = pr.StandardOutput.ReadToEndAsync();
                                if (!pr.WaitForExit(45000)) { try { pr.Kill(); } catch { } }
                                else if (pr.ExitCode != 0) Log(b.Key + ": код завершения 0x" + pr.ExitCode.ToString("X8"));
                                try { o = read.Wait(3000) ? read.Result : ""; } catch { }
                            }
                            Thread.Sleep(800);
                            try { System.IO.Directory.Delete(prof, true); } catch { }
                            return o;
                        });
                        // Другой браузер допустим только при сбое запуска без сети и без прокси.
                        for (int n = 0; n < brs.Count; n++)
                        {
                            b = brs[n];
                            bi.Name = b.Key;
                            bi.Path = b.Value;
                            if ((await dump(true)).Contains("<html")) break;
                            Log(b.Key + ": не открыл даже about:blank без прокси, проверка в нём недоступна");
                            if (n + 1 == brs.Count) throw new InvalidOperationException("Нет доступного браузера для проверки");
                        }
                        var bd = new ProcessStartInfo(Bypass.TestExe, Bypass.ArgsFor(Bypass.Presets[1]))
                        { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Bypass.Dir, RedirectStandardOutput = true, RedirectStandardError = true };
                        string withProxy;
                        using (Process bp = Process.Start(bd))
                        {
                            await Task.Delay(700);
                            Log("ByeDPI для проверки браузера работает: " + !bp.HasExited);
                            withProxy = await dump(false);
                            try { bp.Kill(); bp.WaitForExit(5000); } catch { }
                        }
                        await Task.Delay(500);
                        string without = await dump(false);
                        Log((withProxy.Contains("Example Domain") ? "ок  " : "ОШИБКА ") + b.Key + " через ByeDPI открывает страницу");
                        Log((!without.Contains("Example Domain") ? "ок  " : "ОШИБКА ") + b.Key + " без ByeDPI не открывает — значит, трафик действительно идёт через прокси");
                    }
                    else Log("браузер для проверки не найден или ByeDPI уже работает — пропускаю");

                    // запуск карточки так же, как кнопкой «Запустить»: без окна, прокси работает, «Остановить» закрывает
                    if (!Bypass.Running(Core.RunningNames()))
                    {
                        Item card = Bypass.Template();
                        card.Normalize();
                        Core.Launch(card);
                        bool up = await HappCtl.WaitFor(() => Bypass.Running(Core.RunningNames()), 5000) && await Task.Run(() => Bypass.Listening(5000));
                        int ms = up ? await Task.Run(() => Bypass.Fetch("https://example.com/", Bypass.Port, 15)) : -1;
                        bool windowless = Process.GetProcessesByName("ciadpi").All(x => { bool w = x.MainWindowHandle == IntPtr.Zero; x.Dispose(); return w; });
                        Log((up && ms >= 0 ? "ок  " : "ОШИБКА ") + "карточка ByeDPI запускается и пропускает трафик на порту " + Bypass.Port + (ms >= 0 ? " (" + ms + " мс)" : ""));
                        Log((windowless ? "ок  " : "ОШИБКА ") + "ByeDPI работает без окна");
                        if (netTargets.Any(x => x.Name == "YouTube") && !Core.ZapretRunning())
                        {
                            await CheckNet(true);
                            NetTarget yt = netTargets.First(x => x.Name == "YouTube");
                            Log((yt.ViaSocks == Bypass.Port ? "ок  " : "ОШИБКА ") + "связь с YouTube проверяется через ByeDPI: " + yt.State + (yt.State == "ok" ? " " + yt.Ms + " мс" : " (" + yt.Error + ")"));
                        }
                        foreach (Item own in cfg.Items.Where(x => x.Special == "byedpi")) MarkExpected(own, true);   // остановка ожидаема — сторож не поднимет
                        foreach (Process x in Process.GetProcessesByName("ciadpi")) { try { x.Kill(); x.WaitForExit(3000); } catch { } x.Dispose(); }
                        Log((!Bypass.Running(Core.RunningNames()) ? "ок  " : "ОШИБКА ") + "остановка закрывает ByeDPI");
                    }
                }

                // карточки: ByeDPI и браузер через обход; окно выбора программ
                Item bdCard = Bypass.Template();
                bdCard.Normalize();
                var br = Bypass.DetectBrowsers().FirstOrDefault();
                Item brCard = new Item { Name = br.Key ?? "Google Chrome", Path = br.Value ?? kinds[0].Item1, ProcessName = "chrome", ViaBypass = true };
                brCard.Normalize();
                // временные карточки — только для снимка: ничего не сохранять (иначе сторож потом сам запустит ByeDPI)
                Core.Frozen = true;
                cfg.Items.Insert(0, brCard);
                cfg.Items.Insert(0, bdCard);
                SyncCards();
                Snap(this, testLog + ".bypass-cards.png");
                Log("карточка ByeDPI: " + string.Join(" | ", Describe(bdCard).Chips.Select(c => c.Value)) + "; браузер: " + Describe(brCard).Detail);
                ChooseBypassApps(bdCard);
                cfg.Items.Remove(bdCard);
                cfg.Items.Remove(brCard);
                SyncCards();
                Core.Frozen = false;
            }

            if (Env("STARTPACK_TEST_QUALITY"))
            {
                Item z = cfg.Items.FirstOrDefault(i => i.UpdateKind == "zapret");
                if (z != null)
                {
                    // результаты теста zapret — в его формате (как пишет utils\test zapret.ps1)
                    var lines = new[]
                    {
                        "Config: general (ALT).bat (Type: standard)",
                        "  Discord Main : HTTP:OK TLS1.2:OK TLS1.3:OK | Ping: 43 ms",
                        "  Discord Gateway : HTTP:OK TLS1.2:OK TLS1.3:OK | Ping: 45 ms",
                        "  YouTube Web : HTTP:OK TLS1.2:OK TLS1.3:OK | Ping: 51 ms",
                        "  YouTube Image : HTTP:OK TLS1.2:OK TLS1.3:OK | Ping: 49 ms",
                        "",
                        "Config: general (ALT2).bat (Type: standard)",
                        "  Discord Main : HTTP:OK TLS1.2:OK TLS1.3:OK | Ping: 88 ms",
                        "  YouTube Web : HTTP:OK TLS1.2:OK TLS1.3:OK | Ping: 120 ms",
                        "",
                        "Config: general (ALT3).bat (Type: standard)",
                        "  Discord Main : HTTP:OK TLS1.2:ERROR TLS1.3:OK | Ping: 60 ms",
                        "  YouTube Web : HTTP:ERROR TLS1.2:SSL TLS1.3:ERROR | Ping: Timeout",
                        "",
                        "Config: general (FAKE TLS AUTO).bat (Type: standard)",
                        "  Discord Main : HTTP:ERROR TLS1.2:ERROR TLS1.3:ERROR | Ping: Timeout",
                        "  YouTube Web : HTTP:ERROR TLS1.2:ERROR TLS1.3:ERROR | Ping: Timeout",
                        "",
                        "=== ANALYTICS ===",
                        "general (ALT).bat : HTTP OK:  12, ERR:   0, UNSUP:   0, Ping OK:   4, Fail:   0"
                    };
                    var stats = StrategyQuality.ParseTest(lines, DateTime.Now.AddMinutes(-30));
                    foreach (StrategyStat s in stats)
                    {
                        StrategyQuality.Put(z, s);
                        Log("замер: " + s.Bat + " — YouTube " + (s.YtOk ? s.YtMs + " мс" : "нет") + ", Discord " + (s.DcOk ? s.DcMs + " мс" : "нет") + ", успешно " + s.Score + "% → " + StrategyQuality.Label(StrategyQuality.Of(z, s.Bat)));
                    }
                    Log("не проверялась: general.bat → " + StrategyQuality.Label(StrategyQuality.Of(z, "general.bat")));
                    Log("подсказка ALT: " + StrategyQuality.Tip(z, "general (ALT).bat").Replace("\n", " | "));
                    // меню стратегий
                    var m = Menus.New();
                    m.ShowImageMargin = true; m.ShowCheckMargin = true;
                    FillStrategies(m.Items, z);
                    ThemeSubmenus(m.Items);
                    lastMenu = m;
                    m.Show(cards, new Point(S(300), S(20)));
                    SnapScreen(testLog + ".strategies.png");
                    Log("меню: " + string.Join(" / ", m.Items.Cast<ToolStripItem>().Take(6).Select(x => x.Text + " [" + ((ToolStripMenuItem)x).ShortcutKeyDisplayString + "]")));
                    m.Close();
                }
            }

            if (Env("STARTPACK_TEST_RECYCLE"))
            {
                // только тестовая папка рядом с exe
                string d = System.IO.Path.Combine(Core.AppDir, "recycle-test");
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(d, "sub"));
                System.IO.File.WriteAllText(System.IO.Path.Combine(d, "sub", "a.txt"), "x");
                using (var fs = new System.IO.FileStream(System.IO.Path.Combine(d, "sub", "a.txt"), System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.None))
                {
                    try { Cleanup.Recycle(d); Log("корзина: занятая папка убралась?! есть = " + System.IO.Directory.Exists(d)); }
                    catch (Exception ex) { Log("корзина, файл занят: " + ex.GetType().Name + ": " + ex.Message + "; папка на месте = " + System.IO.Directory.Exists(d)); }
                }
                try { Cleanup.Recycle(d); Log("корзина, файл свободен: убрана = " + !System.IO.Directory.Exists(d)); }
                catch (Exception ex) { Log("корзина, файл свободен: ошибка " + ex.Message); }
                foreach (var z in Detect.ZapretAll().Skip(1))
                    Log("кто держит " + z.Root + ": " + (Cleanup.Holders(z.Root) ?? "никто"));
                foreach (Item z in cfg.Items.Where(i => i.UpdateKind == "zapret"))
                    Log("команда снятия: " + ZapretCtl.ResetCmd(ZapretCtl.Foreign(ZapretCtl.Dir(z))));
            }

            if (Env("STARTPACK_TEST_STANDARD"))
            {
                cfg.Items.Clear();
                SyncCards();
                Snap(this, testLog + ".empty.png");
                AddStandardSet();
                Log("стандартный набор: " + lblStatus.Text);
                foreach (Item it in cfg.Items)
                    Log("  " + it.Name + " | " + (it.Path.Length > 0 ? it.Path : "(нет)") + " | включён " + it.Enabled + " | статус «" + Describe(it).Status + "» | кнопки " + string.Join(", ", Describe(it).Chips.Select(c => c.Value)));
                Snap(this, testLog + ".standard.png");
                AddStandardSet();
                Log("повторно: " + lblStatus.Text);
            }

            // Ctrl+Alt+S: можно ли занять (в самопроверке сразу отпускаем)
            bool hk = RegisterHotKey(Handle, HotkeyId + 1, 0x2 | 0x1 | 0x4000, (uint)Keys.S);
            if (hk) UnregisterHotKey(Handle, HotkeyId + 1);
            Log("Ctrl+Alt+S свободна для Старт-пака: " + hk);

            if (!Env("STARTPACK_TEST_NOCHECK"))
            {
                await CheckUpdates(true);
                await CheckNet(true);
                Log("связь: " + string.Join(", ", NetSummary()));
                await CheckAllHosts();
            }
            RefreshState();
            Snap(this, testLog + ".main.png");


            if (Env("STARTPACK_TEST_RUN"))
            {
                await RunAllCore();
                Log("запуск всего: " + lblStatus.Text);
                foreach (Item it in cfg.Items) Log("  " + it.Name + " → " + Describe(it).Status);
                Snap(this, testLog + ".run.png");

                // сторож: закрыть программу со сторожем и подождать, пока он её поднимет
                Item w = cfg.Items.FirstOrDefault(i => i.Watch && i.Enabled && !i.Admin && Core.IsRunning(i, Core.RunningNames()));
                if (w != null)
                {
                    foreach (string n in Core.ProcNames(w))
                        foreach (Process p in Process.GetProcessesByName(n)) { try { p.Kill(); p.WaitForExit(3000); } catch { } }
                    Log("сторож: закрыл «" + w.Name + "», жду…");
                    bool back = await HappCtl.WaitFor(() => Core.IsRunning(w, Core.RunningNames()), 12000);
                    Log("сторож: «" + w.Name + "» снова работает = " + back);
                }

                // горячая клавиша: такое же сообщение, как при нажатии Ctrl+Alt+S
                PostMessage(Handle, WM_HOTKEY, (IntPtr)HotkeyId, IntPtr.Zero);
                await Task.Delay(400);
                Log("горячая клавиша → «Запустить всё» начат: " + runningAll);
                await HappCtl.WaitFor(() => !runningAll, 30000);
                Log("после горячей клавиши: " + lblStatus.Text);
            }

            // подписи установленных программ — так же проверяются скачанные установщики
            foreach (AppSource a in Installers.All.Where(x => x.Publisher != null))
            {
                string path = Installers.SafeDetect(a);
                if (path == null) { Log("подпись " + a.Name + ": не установлена"); continue; }
                string exe = Core.Expand(path);
                if (exe.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) exe = Core.ResolveLnk(exe);
                if (Core.IsShell(exe)) { Log("подпись " + a.Name + ": приложение из Store — пропуск"); continue; }
                string why = Installers.CheckSigned(exe, a.Publisher);
                if (a.Id == "warp")
                {
                    bool exact = why == null && Installers.SignerName(exe) == "Cloudflare, Inc."
                        && Installers.CheckSigned(exe, "Cloudflare") != null
                        && Installers.CheckSigned(exe, "Cloudflare Inc.") != null;
                    Log((exact ? "ок  " : "ОШИБКА ") + "WARP: полное имя с запятой принято, сокращённое и изменённое отклонены");
                }
                Log("подпись " + a.Name + " (" + System.IO.Path.GetFileName(exe) + "): издатель «" + Installers.SignerName(exe) + "», " + (why == null ? "проверку прошёл" : "НЕ прошёл: " + why));
            }
            string fake = System.IO.Path.Combine(Core.AppDir, "StartPack.exe");
            Log("подпись неподписанного файла (StartPack.exe) как «Discord Inc.»: " + (Installers.CheckSigned(fake, "Discord Inc.") ?? "прошёл — ОШИБКА"));
            string wrongPub = Installers.Get("spotify") != null ? Installers.SafeDetect(Installers.Get("spotify")) : null;
            if (wrongPub != null && !Core.IsShell(wrongPub)) Log("подпись Spotify.exe как «Discord Inc.»: " + (Installers.CheckSigned(Core.Expand(wrongPub), "Discord Inc.") ?? "прошёл — ОШИБКА"));
            Log("установлены: " + string.Join(", ", Installers.All.Select(a => a.Name + "=" + (Installers.SafeDetect(a) != null ? "да" : "нет"))));

            if (Env("STARTPACK_TEST_HASH"))
            {
                string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "StartPack", "hash-test");
                System.IO.Directory.CreateDirectory(dir);
                // 1) совпадение: маленький файл из релиза Koala против отпечатка GitHub
                var small = new AppSource { Name = "Koala (latest.yml)", FileName = "latest.yml", Sha256From = "github:coolcoala/koala-clash" };
                string f1 = System.IO.Path.Combine(dir, "latest.yml");
                await Downloader.Get("https://github.com/coolcoala/koala-clash/releases/latest/download/latest.yml", f1, null, System.Threading.CancellationToken.None);
                Log("контрольная сумма (GitHub, настоящий файл): " + (Installers.CheckSha256(f1, small) ?? "совпала — OK"));
                // 2) подмена: поддельный «установщик INCY» против SHA256SUMS
                AppSource incy = Installers.Get("incy");
                string f2 = System.IO.Path.Combine(dir, incy.FileName);
                System.IO.File.WriteAllText(f2, "это не установщик");
                Log("контрольная сумма (SHA256SUMS, поддельный файл): " + (Installers.CheckSha256(f2, incy) ?? "совпала — ОШИБКА"));
                Log("проверка Koala без подписи идёт по сумме: " + (Installers.Get("koala").Publisher == null && Installers.Get("koala").Sha256From != null));
                foreach (string x in new[] { f1, f2 }) try { System.IO.File.Delete(x); } catch { }
            }

            if (Env("STARTPACK_TEST_KOALA"))
            {
                Item k = cfg.Items.FirstOrDefault(i => i.Special == "koala");
                try
                {
                    KoalaState st = KoalaCtl.GetState(3000);
                    Log("Koala: режим " + st.Mode + ", TUN " + st.Tun + ", группа «" + st.Group + "», серверов " + st.Servers.Count + ", сейчас №" + st.NowIndex + " «" + st.Now + "»");
                    Log("  первые строки: " + string.Join(" | ", st.Servers.Take(3)));
                    string orig = st.Now;
                    k.VpnServer = 2;
                    await KoalaApplyServer(k, false);
                    KoalaState st2 = KoalaCtl.GetState(3000);
                    Log("  после выбора строки №2: сейчас №" + st2.NowIndex + " «" + st2.Now + "» — " + (st.Servers.Count > 1 && st2.Now == st.Servers[1] ? "OK" : "ОШИБКА"));
                    KoalaCtl.Select(st.Group, orig, 3000);
                    KoalaState st3 = KoalaCtl.GetState(3000);
                    Log("  вернул исходный сервер: " + (st3.Now == orig ? "OK" : "ОШИБКА") + ", TUN по-прежнему " + st3.Tun);
                    k.VpnServer = 2;
                    running = Core.RunningNames();
                    RefreshVpn();
                    await Task.Delay(2500);
                    CardInfo ci = Describe(k);
                    Log("  карточка Koala: «" + ci.Status + "», " + ci.Detail + " | кнопки: " + string.Join(", ", ci.Chips.Select(c => c.Value)));
                    Snap(this, testLog + ".koala-card.png");
                    ShowKoalaServers(k);
                    SnapScreen(testLog + ".koala-menu.png");
                    lastMenu.Close();
                }
                catch (Exception ex) { Log("Koala: ОШИБКА " + ex.Message); }
            }

            if (Env("STARTPACK_TEST_OVERLAY"))
            {
                cfg.Overlay = true;
                ApplyOverlay();
                await Task.Delay(1500);
                if (overlay != null)
                {
                    Snap(overlay, testLog + ".overlay.png");
                    cfg.OverlayOpacity = 60;
                    ApplyOverlay();
                    Log("оверлей: показан, " + overlay.Size.Width + "×" + overlay.Size.Height + ", прозрачность " + (int)(overlay.Opacity * 100) + "%");
                }
                cfg.Overlay = false;
                ApplyOverlay();
                Log("оверлей после скрытия: " + (overlay == null ? "закрыт" : "ОШИБКА — остался"));
            }

            if (Env("STARTPACK_TEST_DLUI"))
            {
                Item tg = cfg.Items.FirstOrDefault(i => Installers.KindOf(i) == "tgws");
                if (tg != null)
                {
                    Task<Item> t1 = InstallApp("tgws", tg, true);   // загрузка с прогрессом на карточке
                    await HappCtl.WaitFor(() => tg.Progress > 8, 60000);
                    Snap(this, testLog + ".dl-card.png");
                    Log("карточка во время загрузки: «" + tg.Message + "», кнопки: " + string.Join(", ", Describe(tg).Chips.Select(c => c.Value)));
                    CancelDownload(tg);
                    try { await t1; } catch (Exception ex) { Log("  исключение: " + ex.Message); }
                    Log("после отмены: статус «" + lblStatus.Text + "», карточка занята = " + tg.Busy + ", кнопки: " + string.Join(", ", Describe(tg).Chips.Select(c => c.Value)));
                }
                string tmp2 = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "StartPack", "dlui-test.exe");
                Task t2 = DownloadUi("TG WS Proxy (проверка окна)", "https://github.com/Flowseal/tg-ws-proxy/releases/latest/download/TgWsProxy_windows.exe", tmp2, null);
                await Task.Delay(2500);
                DownloadForm df = Application.OpenForms.OfType<DownloadForm>().FirstOrDefault();
                if (df != null) { Snap(df, testLog + ".dl-window.png"); df.Cts.Cancel(); }
                try { await t2; } catch (Exception ex) { Log("окно загрузки: " + ex.GetType().Name + " после «Отменить», окно закрыто = " + (Application.OpenForms.OfType<DownloadForm>().FirstOrDefault() == null)); }
                foreach (string x in new[] { tmp2, tmp2 + ".part", tmp2 + ".part.etag" }) try { System.IO.File.Delete(x); } catch { }
            }

            if (Env("STARTPACK_TEST_INSTALLDL"))
            {
                // настоящий установщик Spotify (~1 МБ): скачать и проверить подпись, НЕ запуская
                AppSource sp = Installers.Get("spotify");
                string tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "StartPack", "installers-test");
                System.IO.Directory.CreateDirectory(tmp);
                string file = System.IO.Path.Combine(tmp, sp.FileName);
                using (var wc = Core.NewClient()) await wc.DownloadFileTaskAsync(new Uri(sp.Url), file);
                Log("скачан установщик Spotify: " + new System.IO.FileInfo(file).Length + " байт, издатель «" + Installers.SignerName(file) + "»");
                Log("  проверка как «Spotify AB»: " + (Installers.CheckSigned(file, "Spotify AB") ?? "прошёл"));
                Log("  проверка как «Discord Inc.»: " + (Installers.CheckSigned(file, "Discord Inc.") ?? "прошёл — ОШИБКА"));
                System.IO.File.Delete(file);
            }

            if (Env("STARTPACK_TEST_AUTOSTART"))
            {
                foreach (Item it in cfg.Items)
                {
                    string e = AutoStartCtl.FindEntry(it);
                    if (e == null || e != "StartPackTest") continue;
                    bool before = AutoStartCtl.IsEnabled(e);
                    AutoStartCtl.SetEnabled(e, false);
                    bool off = AutoStartCtl.IsEnabled(e);
                    AutoStartCtl.SetEnabled(e, true);
                    bool on = AutoStartCtl.IsEnabled(e);
                    Log("свой автозапуск «" + it.Name + "» (запись " + e + "): было " + before + ", после выключения " + off + ", после включения " + on);
                }
            }

            if (Env("STARTPACK_TEST_CLEANUP"))
            {
                var before = Cleanup.Scan(cfg);
                Log("уборка до: " + string.Join(" | ", before.Select(c => c.Title + " — " + c.Hint)));
                using (var f = new CleanupForm(cfg, true, x => MarkExpected(x, true)))
                {
                    await f.Apply();
                    Log("уборка: изменения в списке = " + f.Changed);
                }
                foreach (Item it in cfg.Items.Where(i => i.Repo.Length > 0 && i.UpdateKind == "github-exe"))
                    Log("уборка: TG WS Proxy теперь " + it.Path + ", файл есть = " + System.IO.File.Exists(it.Path) + ", версия " + Core.GetLocalVersion(it));
                Log("уборка после: " + string.Join(" | ", Cleanup.Scan(cfg).Select(c => c.Title)));
            }

            if (Env("STARTPACK_TEST_DIALOGS"))
            {
                foreach (Item it in cfg.Items.Where(i => i.Special.Length > 0 || i.UpdateKind.Length > 0).GroupBy(i => i.Special + i.UpdateKind).Select(g => g.First()))
                    using (var f = new ItemForm(it, "Изменить: " + it.Name)) SnapDialog(f, testLog + ".edit-" + (it.Special.Length > 0 ? it.Special : it.UpdateKind) + ".png");
                Item dsc = cfg.Items.FirstOrDefault(i => AutoStartCtl.FindEntry(i) != null && i.Special.Length == 0 && i.UpdateKind.Length == 0);
                if (dsc != null) using (var f = new ItemForm(dsc, "Изменить: " + dsc.Name)) SnapDialog(f, testLog + ".edit-autostart.png");
                using (var f = new SettingsForm(cfg, null, null)) SnapDialog(f, testLog + ".settings.png");
                using (var f = new HelpForm()) SnapDialog(f, testLog + ".help.png");
                using (var f = new SetupForm()) SnapDialog(f, testLog + ".setup.png");
                foreach (Item v in cfg.Items.Where(VpnCtl.IsVpn).ToList())
                {
                    ShowVpnServers(v, new Point(S(40), S(40)));
                    SnapScreen(testLog + ".server-" + v.Special + ".png");
                    Log("меню сервера " + v.Name + ": " + string.Join(" / ", lastMenu.Items.Cast<ToolStripItem>().Select(x => x.Text)));
                    lastMenu.Close();
                }
                using (var f = new DonateForm(cfg)) SnapDialog(f, testLog + ".donate.png");
                using (var f = new InstallsForm(cfg)) SnapDialog(f, testLog + ".installs.png");
                foreach (DonateAddr d in cfg.Donate)
                {
                    Log("поблагодарить: " + d.Title + ", " + d.Network + ", адрес " + d.Address + ", контрольная сумма верна: " + TonAddress.LooksValid(d.Address));
                    using (Bitmap q = Qr.Render(d.Address, 400)) q.Save(testLog + ".qr.png", ImageFormat.Png);
                }
                using (var f = new SettingsForm(cfg, null, null)) SnapDialog(f, testLog + ".settings2.png");
                using (var f = new JournalForm(() => Journal.Report(cfg, Core.RunningNames(), NetSummary()))) SnapDialog(f, testLog + ".journal.png");
                using (var f = new CleanupForm(cfg, true)) SnapDialog(f, testLog + ".cleanup.png");
                using (var f = new InputForm("Новый профиль", "Название профиля — например, «Игры» или «Работа».", "Игры")) SnapDialog(f, testLog + ".input.png");
                using (var f = PickerForm.Running()) SnapDialog(f, testLog + ".running.png");

                Item z = cfg.Items.FirstOrDefault(i => i.UpdateKind == "zapret");
                if (z != null)
                {
                    ShowItemMenu(z, new Point(cards.Width - S(320), S(40)));
                    SnapScreen(testLog + ".menu-zapret.png");
                    lastMenu.Close();
                }
                ShowProfileMenu();
                SnapScreen(testLog + ".menu-profile.png");
                lastMenu.Close();
                ShowMoreMenu();
                SnapScreen(testLog + ".menu-more.png");
                lastMenu.Close();
                if (tray != null)
                {
                    var tm = Menus.New();
                    BuildTrayMenu(tm);
                    tm.Show(this, new Point(Width - S(320), S(120)));
                    lastMenu = tm;
                    SnapScreen(testLog + ".menu-tray.png");
                    tm.Close();
                }
                using (var bmp = new Bitmap(64, 64))
                {
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.Clear(Color.FromArgb(32, 32, 32));
                        if (tray != null && tray.Icon != null) g.DrawIcon(tray.Icon, new Rectangle(0, 0, 64, 64));
                    }
                    bmp.Save(testLog + ".tray-icon.png", ImageFormat.Png);
                }

                Theme.Apply(Theme.Current.Dark ? "light" : "dark");
                ApplyTheme();
                Snap(this, testLog + ".other-theme.png");
                Theme.Apply(cfg.Theme);
                ApplyTheme();
            }
            if (Env("STARTPACK_TEST_SIGNAL"))
            {
                var show = new EventWaitHandle(false, EventResetMode.AutoReset);
                var run = new EventWaitHandle(false, EventResetMode.AutoReset);
                ListenSignals(show, run);
                Hide();
                Log("окно спрятано в трей: видно = " + Visible);
                show.Set();
                await Task.Delay(1500);
                Log("сигнал «показать окно» от второго запуска: окно видно = " + Visible);
            }
            int errs = 0;
            try { errs = System.IO.File.ReadLines(testLog).Skip(previousLines).Count(l => l.Contains("ОШИБКА")); } catch { }
            Log("=== итог: ошибок " + errs);
            Log("=== конец теста");
            exiting = true;
            Close();
        }

        void SnapScreen(string file)
        {
            for (int i = 0; i < 6; i++) { Application.DoEvents(); Thread.Sleep(120); }
            Rectangle r = Bounds;
            if (lastMenu != null && lastMenu.Visible)
            {
                r = Rectangle.Union(r, lastMenu.Bounds);
                foreach (ToolStripItem ti in lastMenu.Items)
                {
                    var mi = ti as ToolStripMenuItem;
                    if (mi != null && mi.DropDown.Visible) r = Rectangle.Union(r, mi.DropDown.Bounds);
                }
            }
            using (var b = new Bitmap(r.Width, r.Height))
            {
                using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
                b.Save(file, ImageFormat.Png);
            }
        }

        // Окна снимаются отрисовкой «в память»: почти прозрачное окно не мешает тому, кто работает за ПК,
        // и чужие окна поверх не попадают в снимок.
        void SnapDialog(Form f, string file)
        {
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(Left + S(40), Top + S(30));
            f.Opacity = 0.01;
            f.Show(this);
            Snap(f, file);
            f.Close();
        }

        [DllImport("user32.dll")]
        static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr hwnd, out RECT r);
        [DllImport("dwmapi.dll")]
        static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out RECT r, int size);
        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        // Снимок окна так, как его показывает Windows 11: настоящая рамка и скруглённые углы (для README).
        void SnapFrame(Form f, string file)
        {
            try
            {
                for (int i = 0; i < 5; i++) { Application.DoEvents(); Thread.Sleep(100); }
                RECT wr, fr;
                GetWindowRect(f.Handle, out wr);
                if (DwmGetWindowAttribute(f.Handle, 9 /* DWMWA_EXTENDED_FRAME_BOUNDS */, out fr, Marshal.SizeOf(typeof(RECT))) != 0) fr = wr;
                using (var full = new Bitmap(wr.Right - wr.Left, wr.Bottom - wr.Top, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(full))
                    {
                        IntPtr hdc = g.GetHdc();
                        PrintWindow(f.Handle, hdc, 2 /* PW_RENDERFULLCONTENT */);
                        g.ReleaseHdc(hdc);
                    }
                    var crop = new Rectangle(fr.Left - wr.Left, fr.Top - wr.Top, fr.Right - fr.Left, fr.Bottom - fr.Top);
                    using (var outBmp = new Bitmap(crop.Width, crop.Height, PixelFormat.Format32bppArgb))
                    {
                        using (Graphics g = Graphics.FromImage(outBmp))
                        {
                            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                            g.Clear(Color.Transparent);
                            using (var path = Gfx.Round(new RectangleF(0, 0, crop.Width, crop.Height), S(8)))
                            using (var tb = new TextureBrush(full, crop))
                                g.FillPath(tb, path);
                        }
                        outBmp.Save(file, ImageFormat.Png);
                    }
                }
            }
            catch (Exception ex) { Log("снимок с рамкой не удался: " + ex.Message); Snap(f, file); }
        }

        void Snap(Form f, string file)
        {
            try
            {
                for (int i = 0; i < 5; i++) { Application.DoEvents(); Thread.Sleep(100); }
                using (var b = new Bitmap(f.Width, f.Height))
                {
                    f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height));
                    b.Save(file, ImageFormat.Png);
                }
            }
            catch (Exception ex) { Log("снимок не удался: " + ex.Message); }
        }
    }
}
