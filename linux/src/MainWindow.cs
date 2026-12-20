// Главное окно: шапка («Запустить всё»), строка связи, карточки программ, низ («Добавить», «Запуск с системой»).

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace StartPack.Linux;

public partial class MainWindow : Window
{
    readonly Engine e;
    StackPanel cards, netRow;
    TextBlock status, count;
    Button btnRunAll, btnUpdate;
    ToggleSwitch autoToggle;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(3) };
    bool runningAll;

    public MainWindow(Engine engine)
    {
        e = engine;
        Title = Language.Text("Старт-пак", "StartPack");
        Width = 1040; Height = 820; MinWidth = 700; MinHeight = 520;
        Background = Pal.Bg;
        try { Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://startpack/assets/app-256.png"))); } catch { }

        BuildWindow();
        e.Changed += Changed;
        e.Status += Message;
        timer.Tick += (_, _) => Tick();
        Opened += async (_, _) => await Startup();
        Closed += (_, _) =>
        {
            timer.Stop();
            panel?.Close();
            overlay?.Close();
            e.Changed -= Changed;
            e.Status -= Message;
            if (Application.Current.PlatformSettings is { } settings) settings.ColorValuesChanged -= SystemChanged;
        };
        if (Application.Current.PlatformSettings is { } platform) platform.ColorValuesChanged += SystemChanged;
        SizeChanged += (_, _) => ResizeLayout();
        KeyDown += Shortcut;
        if (!App.Capturing) e.Refresh();
        Rebuild();
    }

    void Changed() => Dispatcher.UIThread.Post(Rebuild);
    void Message(string text) => Dispatcher.UIThread.Post(() => Say(text));

    void BuildWindow()
    {
        Background = Pal.Bg;
        cards = new StackPanel { Spacing = 6 };
        netRow = Row(6);
        messageUntil = default;
        // ---------- шапка
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(24, 22, 24, 10) };
        Image logo = new() { Width = 52, Height = 52, Margin = new Thickness(0, 0, 16, 0) };
        try { logo.Source = new Bitmap(AssetLoader.Open(new Uri("avares://startpack/assets/app-256.png"))); } catch { }
        header.Children.Add(logo);
        var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 4 };
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        titleRow.Children.Add(Ui.Text(Language.Text("Старт-пак", "StartPack"), 24, weight: FontWeight.SemiBold));
        titleRow.Children.Add(new Border
        {
            Background = Pal.SurfaceAlt,
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 2),
            VerticalAlignment = VerticalAlignment.Center,
            Child = Ui.Text(Language.Text("Linux · бета", "Linux · beta"), 12, Pal.TextDim)
        });
        titles.Children.Add(titleRow);
        status = Ui.Text("", 13, Pal.TextDim);
        titles.Children.Add(new Border
        {
            Background = Pal.SurfaceAlt,
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(10, 3),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = status
        });
        Grid.SetColumn(titles, 1);
        header.Children.Add(titles);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        btnUpdate = Ui.Btn(Language.Text("Обновить", "Update"), Kind.Secondary, "↓", 14.5);
        btnUpdate.IsVisible = false;
        btnUpdate.Click += async (_, _) => await DoUpdate();
        btnRunAll = Ui.Btn(Language.Text("Запустить всё", "Launch all"), Kind.Primary, "▶", 15);
        btnRunAll.IsEnabled = !runningAll;
        btnRunAll.Padding = new Thickness(20, 11);
        btnRunAll.Click += async (_, _) => await RunAll();
        var help = IconButton("⋯", Language.Text("Возможности, обновления и справка", "Features, updates and help"));
        help.Padding = new Thickness(16, 11);
        var more = new MenuFlyout();
        Option(more, Language.Text("Возможности", "Features"), async () => await Dialogs.Help(this));
        Option(more, Language.Text("Что нового в ", "What’s new in ") + App.Version, async () => await News());
        Option(more, Language.Text("Проверить обновления", "Check for updates"), async () =>
        {
            await e.CheckUpdate();
            if (e.Update != null) await DoUpdate();
            else Say(Language.Text("Новых выпусков не найдено. Подробности — в журнале.", "No new releases found. See the log for details."));
        });
        Option(more, Language.Text("Открыть журнал", "Open log"), () => Sys.Open(Log.FilePath));
        help.Flyout = more;
        var settings = Ui.Btn("", Kind.Ghost, "⚙", 18);
        settings.Padding = new Thickness(10, 8);
        ToolTip.SetTip(settings, Language.Text("Настройки", "Settings"));
        settings.Click += async (_, _) => { await Dialogs.Settings(this, e); ApplyLook(); };
        actions.Children.Add(btnUpdate);
        actions.Children.Add(btnRunAll);
        actions.Children.Add(help);
        actions.Children.Add(settings);
        Grid.SetColumn(actions, 2);
        header.Children.Add(actions);

        // ---------- строка связи
        var bar = Toolbar();
        // ---------- карточки
        scroll = new ScrollViewer { Content = cards, Margin = new Thickness(24, 0, 16, 0), Padding = new Thickness(0, 0, 8, 0) };

        // ---------- низ
        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(24, 12, 24, 18) };
        var add = Ui.Btn(Language.Text("Добавить", "Add"), Kind.Secondary, "+", 14.5);
        add.Padding = new Thickness(16, 10);
        add.Click += async (_, _) => { await Dialogs.Add(this, e); Rebuild(); };
        var left = Row(8);
        left.Children.Add(add);
        var star = Ui.Btn(Language.Text("Звезда на GitHub", "Star on GitHub"), Kind.Secondary, "☆");
        star.Click += (_, _) => Sys.Open("https://github.com/" + Engine.ProjectRepo);
        ToolTip.SetTip(star, Language.Text("Поддержать Старт-пак звездой на GitHub", "Support StartPack with a star on GitHub"));
        left.Children.Add(star);
        footer.Children.Add(left);
        count = Ui.Text("", 12.5, Pal.TextDim);
        count.HorizontalAlignment = HorizontalAlignment.Center;
        Grid.SetColumn(count, 1);
        footer.Children.Add(count);
        var switches = Row(10);
        var overlayToggle = new ToggleSwitch { IsChecked = C.Overlay, OnContent = "", OffContent = "", MinWidth = 0, Width = 40 };
        overlayToggle.IsCheckedChanged += (_, _) => { C.Overlay = overlayToggle.IsChecked == true; e.Save(); UpdateOverlay(); };
        switches.Children.Add(overlayToggle); switches.Children.Add(Ui.Text(Language.Text("Оверлей", "Overlay"), 14));
        ToolTip.SetTip(overlayToggle, Language.Text("Состояние программ и связи поверх окон", "Keep app and network status above other windows"));
        overlayControl = overlayToggle;
        overlayToggle.Name = "OverlaySwitch";
        var autoRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        autoToggle = new ToggleSwitch { Width = 40, IsChecked = Sys.AutostartEnabled, OnContent = "", OffContent = "", MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
        autoToggle.IsCheckedChanged += (_, _) =>
        {
            try { Sys.SetAutostart(autoToggle.IsChecked == true); } catch (Exception ex) { Say(Language.Text("Не получилось: ", "Failed: ") + ex.Message); }
            if (autoToggle.IsChecked != Sys.AutostartEnabled) { autoToggle.IsChecked = Sys.AutostartEnabled; return; }
            Say(Sys.AutostartEnabled ? Language.Text("Готово: после входа в систему всё из «Запустить всё» запустится само.", "Enabled apps will now start at login.") : Language.Text("Запуск с системой выключен.", "Start at login disabled."));
        };
        autoRow.Children.Add(autoToggle);
        autoRow.Children.Add(Ui.Text(Language.Text("Запуск с системой", "Start at login"), 14));
        ToolTip.SetTip(autoRow, Language.Text("После входа в систему Старт-пак сам запустит всё из «Запустить всё»", "Automatically launch enabled apps at login"));
        switches.Children.Add(autoRow);
        Put(footer, switches, 2);

        var root = new DockPanel();
        DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);
        DockPanel.SetDock(bar, Dock.Top); root.Children.Add(bar);
        DockPanel.SetDock(footer, Dock.Bottom); root.Children.Add(footer);
        root.Children.Add(scroll);
        Content = root;

        Rebuild();
        ResizeLayout();
    }

    DateTime messageUntil;
    public void Say(string s)
    {
        messageUntil = DateTime.UtcNow.AddSeconds(8);
        status.Text = s;
        ToolTip.SetTip(status, s);
    }

    Task News() => Ui.Info(this, Language.Text("Что нового в ", "What’s new in ") + App.Version,
        Language.Text("Старт-пак учитывает язык системы. В настройках можно выбрать русский или английский.\n\n", "StartPack now follows your system language. Choose English or Russian in Settings.\n\n") +
        Language.Text("Профили запоминают выбранные программы. Перетаскивайте карточки между своими разделами, ищите программы по Ctrl+F и включайте оверлей.\n\n", "Use profiles to save app selections. Drag cards between custom sections, press Ctrl+F to search and turn on the overlay.\n\n") +
        Language.Text("В AppImage добавлена поддержка AppImageUpdate.", "AppImageUpdate is supported."));

    async Task Startup()
    {
        if (App.Capturing) return;
        UpdatePanel();
        UpdateOverlay();
        timer.Start();
        if (App.Updated) await News();
        else if (Store.FirstRun)
        {
            var missing = e.Cfg.Items.Where(i => !Catalog.Exists(i)).Select(i => i.Name).ToList();
            if (missing.Count > 0) Say(Language.Text("Не установлены: ", "Missing apps: ") + string.Join(", ", missing) + Language.Text(" — кнопка «Установить» на карточке.", " — select Install on the card."));
        }
        if (e.Cfg.NetCheck) _ = e.CheckNet();
        if (e.Cfg.CheckUpdates)
        {
            await e.CheckUpdate();
            if (IsVisible && IsActive && e.Update is { } update && C.OfferDue(update.Tag, DateTimeOffset.UtcNow))
            {
                C.OfferedTag = update.Tag;
                C.RemindAfter = DateTimeOffset.UtcNow.AddDays(3);
                e.Save();
                await DoUpdate();
            }
        }
    }

    void Tick()
    {
        if (File.Exists(SingleInstance.ShowRequest)) { try { File.Delete(SingleInstance.ShowRequest); } catch { } Activate(); }
        if (dragging || e.Cfg.Items.Any(i => i.Busy)) return;
        var previous = currentState;
        e.Refresh(false);
        if (!previous.SequenceEqual(Snapshot())) Rebuild();
        else if (DateTime.UtcNow > messageUntil) SaySummary();
        if (e.ConflictToWarn()) _ = WarnConflict();
    }

    async Task WarnConflict()
    {
        string v = string.Join(", ", e.Cfg.Items.Where(x => x.IsVpn && Vpn.Connected(x, e.Procs)).Select(x => x.Name));
        if (await Ui.Ask(this, Language.Text("zapret и VPN включены вместе", "Both zapret and VPN are active"),
            Language.Text("Подключён ", "Connected to ") + v + Language.Text(", и работает zapret. Вместе они ломают Discord и YouTube: Discord может падать или бесконечно переподключаться.\n\nОстановить zapret, пока подключён VPN? Когда VPN отключится, zapret запустится снова.", " while zapret is running. This can cause Discord to crash or reconnect repeatedly and disrupt YouTube.\n\nPause zapret until the VPN disconnects?"),
            Language.Text("Остановить zapret", "Stop zapret"), Language.Text("Оставить как есть", "Keep both")))
            await e.StopZapretForVpn();
    }

    async Task RunAll(string group = null)
    {
        if (runningAll) return;
        runningAll = true;
        btnRunAll.IsEnabled = false;
        Rebuild();
        try { await e.RunAll(group); }
        finally { runningAll = false; btnRunAll.IsEnabled = true; Rebuild(); }
    }

    bool updating;
    async Task DoUpdate()
    {
        if (e.Update == null || updating) return;
        updating = true;
        btnUpdate.IsEnabled = false;
        try { await ConfirmUpdate(); }
        finally { updating = false; btnUpdate.IsEnabled = true; }
    }

    async Task ConfirmUpdate()
    {
        string v = e.Update.Tag.Replace("linux-v", "");
        var sections = (e.Update.Notes ?? "").Split("### English", 2);
        var notes = sections.Length == 2 ? Language.Text(sections[0], sections[1]) : sections[0];
        var lines = notes.Split('\n').TakeWhile(l => !l.StartsWith("## Как установить"))
            .Where(l => l.StartsWith("- ")).Select(l => "• " + l[2..].Trim()).Take(4);
        var news = string.Join("\n", lines);
        if (news.Length > 360) news = news[..357] + "…";
        if (news.Length > 0) news += "\n\n";
        if (!Engine.IsAppImage)
        {
            if (await Ui.Ask(this, Language.Text("Вышла версия ", "New version ") + v, news + Language.Text("Скачайте новый DEB или RPM на странице выпуска. Ваши настройки сохранятся.", "Download the new DEB or RPM package from the release page. Your settings will be preserved."), Language.Text("Открыть выпуск", "Open release"), Language.Text("Позже", "Later")))
                Sys.Open(e.Update.Page);
            return;
        }
        if (!await Ui.Ask(this, Language.Text("Обновить Старт-пак до ", "Update StartPack to ") + v + "?", news + Language.Text("Новая версия скачается с GitHub, проверится по контрольной сумме и откроется. Список программ и настройки сохранятся.", "StartPack will download the release from GitHub, verify its checksum and open it. Your apps and settings will be preserved."), Language.Text("Обновить сейчас", "Update now"), Language.Text("Позже", "Later"))) return;
        try
        {
            string r = await e.ApplyUpdate(s => Say(s));
            if (r == null) Close(); else if (r != "page") Say(r);
        }
        catch (Exception ex) { await Ui.Info(this, Language.Text("Не получилось обновить", "Update failed"), ex.Message); }
    }

    // ---------------------------------------------------------------- перерисовка

    (bool exists, bool run, bool connected)[] currentState = Array.Empty<(bool, bool, bool)>();
    (bool, bool, bool)[] Snapshot() => C.Items.Select(i => (Catalog.Exists(i), e.IsRunning(i), i.IsVpn && Vpn.Connected(i, e.Procs))).ToArray();

    void Rebuild()
    {
        if (dragging) return;
        currentState = Snapshot();
        targets.Clear();
        btnUpdate.IsVisible = e.Update != null;
        if (DateTime.UtcNow > messageUntil) SaySummary();
        RefreshMenus();
        UpdateOverlay();
        int on = e.Cfg.Items.Count(i => i.Enabled);
        count.Text = e.Cfg.Items.Count + Language.Text(" в списке · ", " apps · ") + on + Language.Text(" в «Запустить всё»", " enabled");

        netRow.Children.Clear();
        foreach (NetTarget t in e.Net)
        {
            IBrush c = t.State == "ok" ? Pal.Green : t.State == "fail" ? Pal.Red : t.State == "checking" ? Pal.Blue : Pal.TextFaint;
            string label = t.State switch
            {
                "ok" => t.Ms >= 0 ? t.Ms + Language.Text(" мс", " ms") : Language.Text("работает", "running"),
                "fail" => Language.Text("нет связи", "offline"),
                "checking" => "…",
                _ => ""
            };
            var row = Row(5);
            row.Children.Add(Ui.Dot(c));
            row.Children.Add(Ui.Text(t.Name, 13, t.State == "fail" ? Pal.Red : Pal.Text, FontWeight.SemiBold));
            if (label.Length > 0) row.Children.Add(Ui.Text(label, 13, t.State == "fail" ? Pal.Red : Pal.TextDim));
            var pill = new Border
            {
                Background = Pal.Surface,
                BorderBrush = Pal.Border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(15),
                Padding = new Thickness(9, 6),
                MinWidth = 0,
                Child = row
            };
            ToolTip.SetTip(pill, t.State == "fail" ? t.Name + ": " + t.Error : t.Name == "Telegram" ? Language.Text("Telegram через TG WS Proxy", "Telegram via TG WS Proxy") : t.Name);
            pill.PointerPressed += async (_, args) =>
            {
                if (!args.GetCurrentPoint(pill).Properties.IsLeftButtonPressed || e.NetChecking) return;
                if (t.State != "fail" || await Ui.Ask(this, t.Name + Language.Text(" · нет связи", " · offline"), t.Error ?? Language.Text("Сервис не ответил.", "No response."), Language.Text("Проверить ещё раз", "Retry"), Language.Text("Закрыть", "Close")))
                    await e.CheckNet();
            };
            netRow.Children.Add(pill);
        }

        cards.Children.Clear();
        if (e.Cfg.Items.Count == 0)
        {
            var empty = new StackPanel { Spacing = 14, Margin = new Thickness(0, 80, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
            empty.Children.Add(Ui.Text(Language.Text("Список пуст.", "No apps yet."), 15, Pal.TextDim));
            var std = Ui.Btn(Language.Text("Стандартный набор", "Standard set"), Kind.Primary, "★");
            std.HorizontalAlignment = HorizontalAlignment.Center;
            std.Click += (_, _) => { Dialogs.AddStandard(e); Rebuild(); };
            empty.Children.Add(std);
            cards.Children.Add(empty);
            return;
        }
        DrawGroups();
    }

    Control Card(Item it)
    {
        bool exists = Catalog.Exists(it);
        bool run = exists && e.IsRunning(it);
        bool conn = it.IsVpn && Vpn.Connected(it, e.Procs);

        // состояние
        IBrush dot; string st;
        if (it.Busy && it.Message != null) { dot = Pal.Blue; st = it.Message; }
        else if (!exists) { dot = Pal.TextFaint; st = Language.Text("не установлена", "not installed"); }
        else if (it.Message != null && it.MessageIsError) { dot = Pal.Red; st = it.Message; }
        else if (it.IsVpn) { dot = conn ? Pal.Green : run ? Pal.Amber : Pal.TextFaint; st = conn ? Language.Text("подключено", "connected") : run ? Language.Text("открыт, не подключён", "open, offline") : it.Message ?? Language.Text("не запущен", "stopped"); }
        else if (run) { dot = Pal.Green; st = it.Kind == "zapret" ? Language.Text("работает", "running") : Language.Text("работает", "running"); }
        else { dot = Pal.TextFaint; st = it.Message ?? (it.Kind == "zapret" ? Language.Text("не запущен", "stopped") : Language.Text("не запущена", "stopped")); }

        string custom=run?C.ActiveColor:C.IdleColor;
        bool colored=Pal.Custom(custom) && !it.Busy && dot!=Pal.Red && dot!=Pal.Amber;
        var cardFill=colored?Ui.Mix(Pal.Surface,Pal.Brush(custom),.09):run?Ui.Mix(Pal.Surface,Pal.Green,.065):Pal.Surface;
        if(colored)dot=Pal.Readable(Pal.Brush(custom),cardFill);
        var detail = new List<string>();
        if (it.Kind == "zapret" && exists) detail.Add(Language.Text("стратегия ", "strategy ") + Zapret.Pretty(e.Cfg.Zapret.Strategy));
        if (it.IsVpn) detail.Add(it.AutoConnect && it.Kind == "warp" ? Language.Text("автоподключение", "auto-connect") : it.Kind == "happ" ? Language.Text("подключение — в окне Happ", "connect in Happ") : Language.Text("без автоподключения", "auto-connect off"));
        if (it.Command.StartsWith("flatpak:")) detail.Add("Flatpak");

        bool tiles = e.Cfg.View == "tiles", compact = e.Cfg.View == "compact";
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions(tiles ? "44,*,40" : narrow ? "46,*,0,Auto,132,62,40" : "46,*,132,172,132,62,40") };
        var toggle = new ToggleSwitch { IsChecked = it.Enabled, OnContent = "", OffContent = "", MinWidth = 0, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(toggle, it.Enabled ? Language.Text("Участвует в «Запустить всё» — нажмите, чтобы исключить", "Included in Launch all — click to exclude") : Language.Text("Не участвует в «Запустить всё» — нажмите, чтобы включить", "Excluded from Launch all — click to include"));
        toggle.IsCheckedChanged += (_, _) => { it.Enabled = toggle.IsChecked == true; SaveLayout(); };
        toggle.Margin = new Thickness(0); toggle.Width = 40;
        toggle.HorizontalAlignment = HorizontalAlignment.Center;
        var tile = Ui.Tile(it.Kind, it.Name, compact ? 32 : 38);
        tile.HorizontalAlignment = HorizontalAlignment.Left;
        tile.Opacity = it.Enabled ? 1 : .65;
        Put(g, tile, 0);
        var name = Ui.Text(it.Name, (compact ? 14 : 15) + e.Cfg.TextSize,
            it.Enabled ? Pal.Text : Pal.TextDim, FontWeight.SemiBold);
        ToolTip.SetTip(name, it.Name);
        var state = Ui.Text(st, 12.5 + e.Cfg.TextSize, dot == Pal.TextFaint ? Pal.TextDim : dot);
        ToolTip.SetTip(state, st);
        if (tiles || narrow)
        {
            var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(name); text.Children.Add(state);
            if (!tiles) text.HorizontalAlignment = HorizontalAlignment.Left;
            Put(g, text, 1);

        }
        else { Put(g, name, 1); Put(g, state, 2); }
        var buttons = Row(6);
        var chips = Row(6);
        if (tiles)
        {
            var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            g.RowDefinitions = new RowDefinitions("54,40,40");
            toggle.HorizontalAlignment = HorizontalAlignment.Left;
            Put(footer, toggle, 0); Put(footer, buttons, 1);
            Put(g, footer, 0, 2); Grid.SetColumnSpan(footer, 3);
            Put(g, chips, 0, 1); Grid.SetColumnSpan(chips, 3);
        }
        else
        {
            chips.HorizontalAlignment = HorizontalAlignment.Right;
            chips.Margin = new Thickness(4, 0, 8, 0);
            Put(g, chips, 3); Put(g, buttons, 4); Put(g, toggle, 5);
        }
        if (it.Kind is "zapret" or "tgws")
        {
            var link = IconButton("☆", Language.Text("Открыть проект на GitHub. Нажмите Star, чтобы поддержать авторов.", "Open the GitHub project. Give it a star to support the authors."));
            link.Click += (_, _) => Sys.Open(it.Kind == "tgws" ? "https://github.com/Flowseal/tg-ws-proxy" : Catalog.Get(it.Kind).Page);
            chips.Children.Add(link);
        }
        name.Tag = it;
        DragHandle(name, it, null);
        DragHandle(tile, it, null);
        if (!exists && !it.Busy && Catalog.Get(it.Kind) != null)
        {
            var inst = Ui.Btn(Language.Text("Установить", "Install"));
            inst.Click += async (_, _) => await Install(it);
            inst.Width = 132; buttons.Children.Add(inst);
        }
        if (it.Kind == "zapret" && exists && !it.Busy)
        {
            var strat = Ui.Btn(Language.Text("Стратегия", "Strategy"));
            ToolTip.SetTip(strat, Zapret.Pretty(e.Cfg.Zapret.Strategy));
            var menu = new MenuFlyout();
            foreach (string bat in Zapret.Strategies())
            {
                string b = bat;
                var mi = new MenuItem { Header = (b == e.Cfg.Zapret.Strategy ? "✓  " : "     ") + Zapret.Pretty(b) };
                mi.Click += async (_, _) => await e.SwitchStrategy(it, b);
                menu.Items.Add(mi);
            }
            strat.Flyout = menu;
            chips.Children.Add(strat);
        }
        if (it.Kind == "warp" && run && !it.Busy)
        {
            var c = Ui.Btn(conn ? Language.Text("Отключить", "Disconnect") : Language.Text("Подключить", "Connect"));
            c.Click += async (_, _) => { if (conn) await e.Disconnect(it); else await e.Connect(it); };
            chips.Children.Add(c);
        }


        if (exists)
        {
            Button act = run
                ? Ui.Btn(it.Kind is "zapret" or "tgws" ? Language.Text("Остановить", "Stop") : Language.Text("Закрыть", "Close"), Kind.Stop, "stop")
                : Ui.Btn(Language.Text("Запустить", "Launch"), Kind.Start, "▶");
            act.MinWidth = 132;
            act.IsEnabled = !it.Busy;
            act.Click += async (_, _) => { if (run) await e.StopOne(it); else await e.RunOne(it, false); };
            ToolTip.SetTip(act, run ? (it.IsVpn ? Language.Text("Закрыть полностью (сначала отключит VPN)", "Quit completely (disconnect VPN first)") : Language.Text("Остановить программу", "Stop app")) : Language.Text("Запустить только эту программу", "Launch this app only"));
            buttons.Children.Add(act);
        }

        var more = Ui.Btn("", Kind.Ghost, "⋯", 18);
        more.Padding = new Thickness(10, 4);
        more.HorizontalAlignment = HorizontalAlignment.Center;
        more.Flyout = ItemMenu(it, exists);
        Grid.SetColumn(more, tiles ? 2 : 6);
        g.Children.Add(more);

        var card = new Border
        {
            Tag = it,
            Background = cardFill,
            BorderBrush = colored ? dot : Pal.Border,
            BorderThickness = colored ? new Thickness(3,0,0,0):new Thickness(1),
            CornerRadius = new CornerRadius(e.Cfg.Radius),
            MinHeight = (tiles ? 158 : compact ? 56 : 74) + e.Cfg.CardSize * 10,
            Padding = new Thickness(tiles ? 12 : 16, tiles ? 10 : 6, 8, tiles ? 10 : 6),
            Child = g
        };
        ToolTip.SetTip(card, string.Join(" · ", new[] { it.Name }.Concat(detail)));
        targets.Add((card, it, e.Cfg.Group(it)));
        return card;
    }

    MenuFlyout ItemMenu(Item it, bool exists)
    {
        var m = new MenuFlyout();
        void Add(string header, Func<Task> act) { var mi = new MenuItem { Header = header }; mi.Click += async (_, _) => await act(); m.Items.Add(mi); }
        var siblings = e.Cfg.Items.Where(x => e.Cfg.Group(x) == e.Cfg.Group(it)).ToList();
        int idx = siblings.IndexOf(it);
        Add(Language.Text("Подробности", "Details"), () => Ui.Info(this, it.Name, Details(it)));
        if (e.Cfg.Grouping == "custom")
            foreach (var group in e.Cfg.Sections.Where(s => s != e.Cfg.Group(it)))
                Add(Language.Text("Перенести в «", "Move to «") + Language.Label(group) + "»", () => { e.Cfg.MoveItem(it, group); SaveLayout(); return Task.CompletedTask; });
        Known k = Catalog.Get(it.Kind);
        if (k?.Page != null) Add(Language.Text("Скачать с официального сайта", "Download from official site"), async () => await Dialogs.Page(this, k));
        if (it.Kind == "zapret" && exists) Add(Language.Text("Переустановить zapret", "Reinstall zapret"), async () => await Install(it));
        if (idx > 0) Add(Language.Text("Выше", "Move up"), () => { Move(it, -1); return Task.CompletedTask; });
        if (idx < siblings.Count - 1) Add(Language.Text("Ниже", "Move down"), () => { Move(it, 1); return Task.CompletedTask; });
        Add(Language.Text("Изменить", "Edit"), async () => { await Dialogs.Edit(this, e, it); Rebuild(); });
        Add(Language.Text("Убрать из списка", "Remove from list"), async () =>
        {
            if (!await Ui.Ask(this, Language.Text("Убрать «", "Remove «") + it.Name + "»?", Language.Text("Программа останется на компьютере — уйдёт только карточка из списка.", "Only the card will be removed. The app will stay installed."), Language.Text("Убрать", "Remove"))) return;
            e.Cfg.Items.Remove(it); e.Save(); Rebuild();
        });
        return m;
    }

    void Move(Item it, int d)
    {
        var list = e.Cfg.Items.Where(x => e.Cfg.Group(x) == e.Cfg.Group(it)).ToList();
        int i = list.IndexOf(it), j = i + d;
        if (i < 0 || j < 0 || j >= list.Count) return;
        int a = e.Cfg.Items.IndexOf(it), b = e.Cfg.Items.IndexOf(list[j]);
        (e.Cfg.Items[a], e.Cfg.Items[b]) = (e.Cfg.Items[b], e.Cfg.Items[a]);
        SaveLayout();
    }

    async Task Install(Item it)
    {
        Known k = Catalog.Get(it.Kind);
        if (k == null) return;
        string how = k.Kind == "zapret"
            ? Language.Text("Старт-пак скачает перенос zapret для Linux с GitHub, стратегии Flowseal и nfqws. Если в системе нет git, curl или nftables — поставит их из репозиториев системы (спросит пароль).", "StartPack will download zapret for Linux, Flowseal strategies and nfqws from GitHub. Missing dependencies (git, curl and nftables) will be installed from system repositories with administrator privileges.")
            : k.Flatpak != null && Sys.HasFlatpak ? Language.Text("Программа поставится из Flathub — пароль не нужен.", "This app will be installed from Flathub without a password.")
            : k.BinAsset != null ? Language.Text("Старт-пак скачает программу из официального выпуска на GitHub и сверит контрольную сумму. Пароль не нужен.", "StartPack will download the official GitHub release and verify its checksum. No password required.")
            : k.GithubRepo != null && Sys.Os().PackageManager != null ? Language.Text("Старт-пак скачает официальный пакет с GitHub, сверит контрольную сумму и установит его (система спросит пароль).", "StartPack will download the official GitHub package, verify its checksum and install it. A password is required.")
            : k.AptPackage != null && Sys.Os().PackageManager == "apt" ? Language.Text("Программа поставится из репозитория системы (система спросит пароль).", "Install from system repositories with administrator privileges.")
            : null;
        if (how == null) { await Dialogs.Page(this, k); return; }
        if (!await Ui.Ask(this, Language.Text("Установить ", "Install ") + k.Name + "?", how, Language.Text("Установить", "Install"))) return;
        it.Busy = true; it.Message = Language.Text("готовлю установку…", "preparing installation…"); Rebuild();
        string err = await e.Install(it, s => Dispatcher.UIThread.Post(() => { it.Message = s; Rebuild(); }));
        it.Busy = false;
        it.Message = err == null ? null : err == "page" ? null : Language.Text("не установилась: ", "installation failed: ") + err;
        it.MessageIsError = err != null && err != "page";
        Rebuild();
        if (err == "page") await Dialogs.Page(this, k);
        else if (err == null) Say(k.Name + Language.Text(" установлена.", " installed."));
        else if (await Ui.Ask(this, Language.Text("Не получилось установить ", "Could not install ") + k.Name, err + Language.Text("\n\nМожно поставить с официального сайта — Старт-пак потом найдёт программу сам.", "\n\nInstall from the official website and StartPack will detect the app automatically."), Language.Text("Открыть сайт", "Open website"), Language.Text("Закрыть", "Close")))
            Sys.Open(k.Page);
    }
}
