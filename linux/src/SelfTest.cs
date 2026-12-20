// Самопроверка без окна (для GitHub Actions на Ubuntu, Debian и Fedora) и снимки окон без экрана.
// Всё пишется во временные папки (XDG_CONFIG_HOME / XDG_DATA_HOME) — настоящий список человека не трогается.
//   STARTPACK_TEST_NET=1     — проверки с интернетом: связь, скачивание TG WS Proxy с проверкой SHA-256, выпуски GitHub
//   STARTPACK_TEST_ZAPRET=1  — полный цикл zapret: установка, служба, nfqws, правила nftables, смена стратегии, остановка
//                              (нужен sudo без пароля: STARTPACK_ELEVATE=sudo)

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Threading;

namespace StartPack.Linux;

public static class SelfTest
{
    static int failed, passed;
    static StreamWriter log;

    static void Ok(bool cond, string what, string detail = null)
    {
        string line = (cond ? "PASS  " : "FAIL  ") + what + (detail != null ? " — " + detail : "");
        if (cond) passed++; else failed++;
        Console.WriteLine(line);
        log.WriteLine(line);
        log.Flush();
    }

    static void Note(string s) { Console.WriteLine("      " + s); log.WriteLine("      " + s); log.Flush(); }

    static bool Env(string n) => Environment.GetEnvironmentVariable(n) == "1";

    public static int Run(string logFile)
    {
        // В домашней папке, как у людей (а не в /tmp): так видно, если службе или nfqws не хватает прав на путь в ~.
        string home = Environment.GetEnvironmentVariable("HOME");
        string baseDir = !string.IsNullOrEmpty(home) && Directory.Exists(home) ? Path.Combine(home, ".cache") : Path.GetTempPath();
        string root = Path.Combine(baseDir, "startpack-selftest-" + Guid.NewGuid().ToString("N")[..8]);
        Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", Path.Combine(root, "config"));
        Environment.SetEnvironmentVariable("XDG_DATA_HOME", Path.Combine(root, "data"));
        log = new StreamWriter(logFile) { AutoFlush = true };
        try { RunAsync().GetAwaiter().GetResult(); }
        catch (Exception ex) { Ok(false, "самопроверка упала", ex.ToString()); }
        Note("итог: прошло " + passed + ", не прошло " + failed);
        log.Dispose();
        try { Directory.Delete(root, true); } catch { }
        return failed == 0 ? 0 : 1;
    }

    static async Task RunAsync()
    {
        Note("Старт-пак для Linux " + App.Version + " — самопроверка");
        var os = Sys.Os();
        Note("система: " + os.Name + " (id " + os.Id + ", like " + os.IdLike + "), менеджер пакетов: " + (os.PackageManager ?? "-"));

        // ---- os-release
        string fake = Path.GetTempFileName();
        File.WriteAllText(fake, "NAME=\"RED OS\"\nID=redos\nID_LIKE=\"rhel centos fedora\"\nVERSION_ID=8\nPRETTY_NAME=\"RED OS 8\"\n");
        var red = Sys.Os(fake);
        Ok(red.IsFedoraLike && red.PackageManager == "dnf", "РЕД ОС распознаётся как dnf-система");
        File.WriteAllText(fake, "ID=ubuntu\nID_LIKE=debian\nPRETTY_NAME=\"Ubuntu 24.04\"\n");
        Ok(Sys.Os(fake).PackageManager == "apt", "Ubuntu распознаётся как apt-система");
        File.Delete(fake);

        // ---- настройки
        Config c = Store.Load();
        Ok(Store.FirstRun && c.Items.Count == Catalog.All.Count, "первый запуск — стандартный набор из " + Catalog.All.Count + " программ");
        Ok(c.Items.Where(i => i.IsVpn).All(i => !i.Enabled), "VPN в новом списке выключены");
        c.Items.Add(new Item { Name = "Тест", Command = "/bin/sleep", Args = "30", Process = "sleep" });
        Store.Save(c);
        Config back = Store.Load();
        Ok(back.Items.Count == c.Items.Count && back.Items.Last().Args == "30", "список сохраняется и читается обратно");

        Ok(c.Theme == "system" && c.View == "compact", "новый профиль следует системе, список компактный");
        var light = Avalonia.Platform.PlatformThemeVariant.Light;
        var dark = Avalonia.Platform.PlatformThemeVariant.Dark;
        Ok(!Pal.UseDark("system", null) && !Pal.UseDark("system", light) && Pal.UseDark("system", dark), "системная тема и светлый резерв");
        Ok(Pal.UseDark("dark", light) && !Pal.UseDark("light", dark), "явный выбор важнее системы");
        var cfg = new Config { Items = new() { new Item { Name = "Первая" }, new Item { Name = "Вторая" }, new Item { Name = "VPN", Kind = "warp" } } };
        cfg.ChooseProfile("Игры"); cfg.Items[1].Enabled = false;
        cfg.ChooseProfile("Все");
        Ok(cfg.Queue().Count == 3, "переключение профилей");
        cfg.ChooseProfile("Игры");
        cfg.Grouping = "custom"; cfg.Sections.Insert(0, "Игры");
        cfg.MoveItem(cfg.Items[2], "Игры"); cfg.Folded.Add("Игры");
        Ok(cfg.Queue().Select(i => i.Name).SequenceEqual(new[] { "VPN", "Первая" }) && cfg.Queue("Игры").Count == 1, "порядок запуска, разделы и сворачивание");
        Ok(Language.IsRussian("system", "", "ru_RU.UTF-8", "en") &&
            !Language.IsRussian("system", "C", "ru") && !Language.IsRussian("system") &&
            !Language.IsRussian("system", "en_US.UTF-8") && !Language.IsRussian("system", "de_DE") &&
            Language.IsRussian("ru", "C") && !Language.IsRussian("en", "ru"), "выбор языка");
        cfg.LanguageMode = "ru";
        cfg.Theme = "dark"; cfg.View = "tiles"; Store.Save(cfg);
        var saved = Store.Load();
        Ok(saved.LanguageMode == "ru" && Language.Label("Все") == "Все", "язык сохраняется");
        Language.Select("system");
        Ok(saved.Theme == "dark" && saved.View == "tiles" && saved.Profile == "Игры" && saved.Queue("Игры").Single().Name == "VPN", "оформление, профиль и перенос сохраняются");
        var now = DateTimeOffset.UtcNow;
        saved.OfferedTag = "linux-v1.2.0"; saved.RemindAfter = now.AddDays(3);
        Ok(!saved.OfferDue("linux-v1.2.0", now) && saved.OfferDue("linux-v1.3.0", now) && saved.OfferDue("linux-v1.2.0", now.AddDays(3)), "повторное напоминание и новая версия");
        Store.Save(back);

        // ---- стратегии
        Ok(Zapret.Pretty("general_alt2.bat") == "ALT2" && Zapret.Pretty("general_fake_tls_auto.bat") == "FAKE TLS AUTO" && Zapret.Pretty("general.bat") == "general",
            "названия стратегий: general_alt2.bat → ALT2");

        if (!OperatingSystem.IsLinux()) { Note("не Linux — проверки системы пропущены"); return; }

        // ---- процессы, запуск и остановка своей программы
        var e = new Engine(back);
        Item t = back.Items.Last();
        int r = await e.RunOne(t, false);
        Ok(r == 0 && e.IsRunning(t), "своя программа запускается и видна по процессу", "код " + r);
        bool stopped = await e.StopOne(t);
        Ok(stopped && !e.IsRunning(t), "кнопка «Остановить» закрывает программу");
        Ok(Sys.SplitArgs("-a \"b c\" d").SequenceEqual(new[] { "-a", "b c", "d" }), "параметры с кавычками разбираются правильно");

        // ---- автозапуск
        Sys.SetAutostart(true);
        string desktop = File.Exists(Sys.AutostartFile) ? File.ReadAllText(Sys.AutostartFile) : "";
        Ok(desktop.Contains("--autorun") && desktop.Contains("[Desktop Entry]"), "автозапуск: файл в ~/.config/autostart", Sys.AutostartFile);
        Sys.SetAutostart(false);
        Ok(!Sys.AutostartEnabled, "автозапуск выключается");

        // ---- поиск программ
        foreach (Known k in Catalog.All) Note("найдено: " + k.Name + " → " + (Catalog.Detect(k) ?? "не установлена"));
        Note("права администратора: " + (Sys.ElevatePrefix() is string[] p ? (p.Length == 0 ? "уже root" : string.Join(" ", p)) : "нет pkexec и sudo"));

        // ---- интернет
        if (Env("STARTPACK_TEST_NET"))
        {
            var targets = new List<NetTarget> { new() { Name = "YouTube", Url = "https://www.youtube.com/generate_204" }, new() { Name = "Discord", Url = "https://discord.com/api/v9/gateway" } };
            await Task.WhenAll(targets.Select(Net.Check));
            foreach (var x in targets) Note("связь " + x.Name + ": " + x.State + " " + x.Ms + " мс " + x.Error);
            Ok(targets.All(x => x.State == "ok"), "проверка связи отвечает");

            Item tg = back.Items.First(i => i.Kind == "tgws");
            string err = await e.Install(tg, s => Note("tgws: " + s));
            string bin = Path.Combine(Store.DataDir, "apps", "tg-ws-proxy");
            Ok(err == null && File.Exists(bin) && (File.GetUnixFileMode(bin) & UnixFileMode.UserExecute) != 0, "TG WS Proxy скачивается с GitHub, SHA-256 сходится, файл исполняемый", err);
            Ok(tg.Command == bin, "карточка TG WS Proxy после установки указывает на скачанный файл", tg.Command);

            var rel = await Net.LatestWithPrefix("hTTT9/StartPack", "linux-v");
            Note("выпуск Старт-пака для Linux на GitHub: " + (rel?.Tag ?? "пока нет"));
            Ok(Net.CompareVersions("linux-v1.0.1", "1.0.0") > 0 && Net.CompareVersions("1.0.0", "1.0") == 0, "сравнение версий");
        }

        // ---- zapret: полный цикл
        if (Env("STARTPACK_TEST_ZAPRET"))
        {
            Item z = back.Items.First(i => i.Kind == "zapret");
            string err = await e.Install(z, s => Note("zapret: " + s));
            Ok(err == null && Zapret.Installed, "zapret для Linux ставится (стратегии + nfqws)", err);
            var strategies = Zapret.Strategies();
            Note("стратегий: " + strategies.Count + " — " + string.Join(", ", strategies.Take(8).Select(Zapret.Pretty)));
            Ok(strategies.Contains("general_alt.bat"), "есть стратегия ALT (general_alt.bat)");
            if (err != null || !Zapret.Installed || strategies.Count == 0) { Note("zapret не установился — дальше проверять нечего"); return; }

            back.Zapret.Strategy = "general_alt.bat";
            int zr = await e.RunOne(z, false);
            Ok(zr == 0 && Zapret.Running(), "zapret запускается службой, nfqws работает", z.Message);
            if (!Zapret.Running()) await Journal();
            var nft = await Sys.RunElevated("nft", new[] { "list", "table", "inet", "zapretunix" }, 20000);
            Ok(nft.Code == 0 && nft.Output.Contains("queue"), "правила nftables на месте (таблица zapretunix)");
            string conf = File.Exists(Zapret.ConfFile) ? File.ReadAllText(Zapret.ConfFile) : "";
            Ok(conf.Contains("strategy=general_alt.bat"), "conf.env записан");

            // Пакеты идут через nfqws: если он их не отпускает, сайты перестают открываться. Проверяем, что интернет жив.
            foreach (string url in new[] { "https://discord.com", "https://www.youtube.com", "https://example.com" })
            {
                var c2 = await Sys.Run("curl", new[] { "-sS", "-o", "/dev/null", "-w", "%{http_code}", "--max-time", "20", url }, 30000);
                Ok(c2.Code == 0 && c2.Output.Trim().Length == 3 && c2.Output.Trim() != "000", "при включённом zapret открывается " + url, "код " + c2.Output.Trim());
            }
            await Journal();

            string alt2 = strategies.Contains("general_alt2.bat") ? "general_alt2.bat" : strategies.First(s => s != "general_alt.bat");
            await e.SwitchStrategy(z, alt2);
            Ok(Zapret.Running() && File.ReadAllText(Zapret.ConfFile).Contains("strategy=" + alt2), "смена стратегии перезапускает zapret", Zapret.Pretty(alt2));
            var ps = Sys.Find("nfqws").FirstOrDefault();
            Note("nfqws: " + (ps?.CmdLine ?? "-"));

            bool zs = await e.StopOne(z);
            var nft2 = await Sys.RunElevated("nft", new[] { "list", "table", "inet", "zapretunix" }, 20000);
            Ok(zs && !Zapret.Running(), "zapret останавливается", z.Message);
            Ok(nft2.Code != 0, "после остановки правила nftables убраны");

            var rm = await Sys.RunElevated("/usr/bin/env", new[] { "bash", Zapret.Script, "service", "remove" }, 60000, Zapret.Dir);
            Ok(rm.Code == 0 && !Zapret.ServiceInstalled, "служба zapret удаляется");
        }
    }

    // Последние строки журнала службы — чтобы по логу GitHub было видно, что говорил nfqws.
    static async Task Journal()
    {
        if (Sys.Which("journalctl") == null) return;
        var j = await Sys.RunElevated("journalctl", new[] { "-u", "zapret_discord_youtube", "-n", "25", "--no-pager", "-o", "cat" }, 20000);
        foreach (string l in j.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries)) Note("журнал: " + l);
    }
}

// Снимки окон без экрана (Avalonia Headless + Skia) — те же, что увидит человек.
public static class Shots
{
    public static int Run(string dir)
    {
        Directory.CreateDirectory(dir);
        string root = Path.Combine(Path.GetTempPath(), "startpack-shots-" + Guid.NewGuid().ToString("N")[..8]);
        Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", Path.Combine(root, "config"));
        Environment.SetEnvironmentVariable("XDG_DATA_HOME", Path.Combine(root, "data"));

        App.Capturing = true;
        AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).WithInterFont().SetupWithoutStarting();

        foreach (string theme in new[] { "dark", "light" })
        {
            App.Cfg = new Config
            {
                Theme = theme,
                NetCheck = false,
                CheckUpdates = false,
                Items = Catalog.All.Select(k => Catalog.Make(k, k.Kind is "zapret" or "happ" ? null : Environment.ProcessPath)).ToList()
            };
            Pal.Apply(Application.Current!, theme);
            var e = new Engine(App.Cfg);
            foreach(var app in App.Cfg.Items.Where(i=>i.Kind is "telegram" or "discord" or "tgws")){
                var name=app.Process.Split(',')[0].Trim();
                e.Procs.Add(new ProcInfo(70000+e.Procs.Count,name,name,name));
            }
            foreach (var t in e.Net) { t.State = "ok"; t.Ms = t.Name switch { "YouTube" => 51, "Discord" => 43, "Spotify" => 72, _ => -1 }; }
            foreach (var mode in new[] { "compact", "list", "tiles" })
            {
                App.Cfg.View = mode;
                var w = new MainWindow(e) { Width = 1040, Height = mode == "tiles" ? 940 : 860 };
                w.Show();
                Save(w, Path.Combine(dir, (mode == "compact" ? "main" : mode) + "-" + theme + ".png"));
                if (mode == "compact")
                {
                    var choices = Dialogs.Settings(w, e);
                    var settings = w.OwnedWindows.Single();
                    Save(settings, Path.Combine(dir, "settings-" + theme + ".png"));
                    settings.Close();
                    Dispatcher.UIThread.RunJobs();
                    var panelTask=Dialogs.PanelSettings(w,e);
                    var panelSettings=w.OwnedWindows.Single();
                    Save(panelSettings,Path.Combine(dir,"panel-"+theme+".png"));
                    panelSettings.Close();
                    Dispatcher.UIThread.RunJobs();
                }
                w.Width = 700; w.Height = 520;
                Save(w, Path.Combine(dir, "small-" + mode + "-" + theme + ".png"));
                w.Close();
            }
        }
        CheckInput("compact");
        CheckInput("tiles");
        Console.WriteLine("снимки: " + dir);
        try { Directory.Delete(root, true); } catch { }
        return 0;
    }

    static void CheckInput(string mode)
    {
        var c = new Config { View = mode, Grouping = "custom", Items = Catalog.StandardSet() };
        var w = new MainWindow(new Engine(c)) { Width = 1040, Height = 960 };
        w.Show();
        void Frame() { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
        Frame();
        Point At(string text)
        {
            var control = w.GetVisualDescendants().OfType<TextBlock>().Last(t => t.Text?.StartsWith(text) == true);
            return control.TranslatePoint(new Point(8, 8), w).Value;
        }
        var overlay = w.GetVisualDescendants().OfType<ToggleSwitch>().Single(x => x.Name == "OverlaySwitch");
        overlay.IsChecked = true; Frame();
        if (!c.Overlay) throw new Exception("Оверлей");
        overlay.IsChecked = false; Frame();
        if (c.Overlay) throw new Exception("Закрытие оверлея");
        var a = At("Spotify"); var b = At("VPN    ");
        w.MouseMove(a); w.MouseDown(a, MouseButton.Left); w.MouseMove(b, RawInputModifiers.LeftMouseButton); w.MouseUp(b, MouseButton.Left);
        Frame();
        if (c.Items.Single(i => i.Kind == "spotify").Section != "VPN") throw new Exception("Перенос мышью не сработал");
        w.KeyPressQwerty(PhysicalKey.F, RawInputModifiers.Control);
        Frame();
        var search = w.GetVisualDescendants().OfType<TextBox>().First();
        if (!search.IsVisible) throw new Exception("Ctrl+F");
        search.Text = "Spotify"; Frame();
        if (w.GetVisualDescendants().OfType<TextBlock>().Any(x => x.Text == "Discord" && x.Tag is Item)) throw new Exception("Поиск");
        w.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None); Frame();
        if (search.IsVisible || !w.GetVisualDescendants().OfType<TextBlock>().Any(x => x.Text == "Discord" && x.Tag is Item)) throw new Exception("Esc");
        w.Height = 520; Frame();
        var scroll = w.GetVisualDescendants().OfType<ScrollViewer>().First(x => x.Extent.Height > x.Viewport.Height);
        scroll.ScrollToEnd(); Frame();
        if (scroll.Offset.Y <= 0) throw new Exception("Прокрутка");
        c.Background="#472B39";c.ActiveColor="#268FFE";c.IdleColor="#982299";c.Accent="#8181FF";
        c.Panel.Enabled=true;c.Panel.Transparency=100;c.Panel.Order=new[]{4,4,0,-1};c.Panel.Visible=new(){4,2};
        c.Panel.Hidden.Add(c.Items[0].Id);c.NormalizeLayout();c.Panel.Move(0,1);
        if(c.Panel.Order.Length!=6||c.Panel.Order[1]!=4||!c.Panel.Hidden.Contains(c.Items[0].Id))throw new Exception("Порядок кнопок");
        w.ApplyLook();Frame();
        if(!ReferenceEquals(w.Background,Pal.Bg))throw new Exception("Цвет фона");
        c.Panel.Enabled=false;w.UpdatePanel();Frame();
        Console.WriteLine("PASS  Мини-панель, прозрачность, порядок кнопок и цвета");
        w.Close();
        Console.WriteLine("PASS  Прокрутка");
        Console.WriteLine("PASS  Перенос мышью, Ctrl+F, поиск, Esc");
    }

    static void Save(Window w, string file)
    {
        for (int i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
        using var frame = w.CaptureRenderedFrame() ?? throw new Exception("Не получен кадр " + file);
        if (w is MainWindow && Environment.GetEnvironmentVariable("STARTPACK_EXPECT_TITLE") is string expected && w.Title != expected)
            throw new Exception($"Expected {expected}, got {w.Title}");
        frame.Save(file);
        if (w is MainWindow && !file.Contains("tiles"))
        {
            var widths = w.GetVisualDescendants().OfType<Border>().Where(b => b.Tag is Item).Select(b => b.Bounds.Width).ToList();
            if (widths.Count != 7 || widths.Max() - widths.Min() > 1) throw new Exception(file + " Ширина карточек " + string.Join(",", widths));
        }
        foreach (var b in w.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible))
        {
            var x = b.TranslatePoint(default, w)?.X;
            if (x < 0 || x + b.Bounds.Width > w.Bounds.Width + 1) throw new Exception("Кнопка за краем: " + file + " " + x);
        }
    }
}
