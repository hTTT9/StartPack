// Окна: возможности, настройки, добавить и изменить программу, официальный сайт.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace StartPack.Linux;

public static partial class Dialogs
{
    static Control Sep() => new Border { Height = 1, Background = Pal.Border, Margin = new Thickness(0, 4) };
    static TextBlock Section(string s) => Ui.Text(s, 12, Pal.TextDim, FontWeight.SemiBold);

    static Control Toggle(string title, string hint, bool on, Action<bool> set)
    {
        var t = new ToggleSwitch { IsChecked = on, OnContent = "", OffContent = "", MinWidth = 0, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -4, 12, 0) };
        t.IsCheckedChanged += (_, _) => set(t.IsChecked == true);
        var text = new StackPanel { Spacing = 2 };
        text.Children.Add(Ui.Text(title, 14));
        if (hint != null) text.Children.Add(Ui.Text(hint, 12.5, Pal.TextDim, wrap: true));
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        g.Children.Add(t);
        Grid.SetColumn(text, 1);
        g.Children.Add(text);
        return g;
    }

    static Control Choice(string[] names, string[] values, string current, Action<string> set)
    {
        var row = new WrapPanel();
        string group = Guid.NewGuid().ToString();
        for (int i = 0; i < names.Length; i++)
        {
            string v = values[i];
            var b = new RadioButton { GroupName = group, Content = names[i], IsChecked = v == current, Margin = new Thickness(0, 0, 14, 0) };
            b.IsCheckedChanged += (_, _) => { if (b.IsChecked == true) set(v); };
            row.Children.Add(b);
        }
        return row;
    }

    // ---------------------------------------------------------------- возможности

    static readonly (string, string)[] HelpItems =
    {
        (Language.Text("Запуск", "Launching apps"), Language.Text("«Запустить всё» запускает включённые карточки сверху вниз. Кнопка справа на карточке запускает или останавливает одну программу.", "Launch all starts enabled apps from top to bottom. Use the button on each card to start or stop one app.")),
        (Language.Text("Разделы", "Sections"), Language.Text("Чтобы переносить программы между разделами, выберите «Свои разделы». Перетащите название карточки или используйте меню ⋯. Порядок разделов меняется за заголовок.", "Choose Custom sections to move apps. Drag a card by its name or use the ⋯ menu. Drag section headers to reorder sections.")),
        (Language.Text("Вид и поиск", "Layout and search"), Language.Text("Кнопка справа от профиля переключает список и плитки. Ctrl+F открывает поиск, Esc возвращает весь список. Поиск не меняет очередь запуска.", "Use the button next to the profile to switch between lists and tiles. Ctrl+F opens search. Esc restores the list. Search preserves launch order.")),
        (Language.Text("Запуск с системой", "Start at login"), Language.Text("Переключатель внизу справа: после входа в систему всё из «Запустить всё» запустится само.", "Turn on the switch at the bottom right to launch enabled apps when you sign in.")),
        ("zapret", Language.Text("Обход блокировок Discord и YouTube — перенос стратегий Flowseal для Linux. «Стратегия» на карточке меняет способ обхода. Запуск и остановка требуют пароль администратора: zapret работает системной службой.", "Flowseal strategies for Discord and YouTube on Linux. Use Strategy on the card to switch. Starting or stopping the system service requires administrator privileges.")),
        (Language.Text("VPN: Cloudflare WARP и Happ", "VPN with Cloudflare WARP and Happ"), Language.Text("WARP подключается и отключается прямо с карточки. Happ на Linux снаружи не подключить — Старт-пак откроет его, а подключитесь вы в его окне. Пока VPN подключён, zapret на паузе: вместе они ломают Discord и YouTube.", "Control WARP from its card. For Happ, StartPack opens the app so you can connect manually. StartPack pauses zapret while a VPN is active to avoid conflicts with Discord and YouTube.")),
        (Language.Text("Установка программ", "Installing apps"), Language.Text("«Установить» на карточке: из Flathub, из репозитория системы или из официального выпуска на GitHub с проверкой контрольной суммы. Не получилось — «⋯» → «Скачать с официального сайта».", "Install apps from Flathub, system repositories or verified GitHub releases. If installation fails, choose ⋯ → Download from official site.")),
        (Language.Text("Связь", "Connectivity"), Language.Text("Таблетки YouTube, Discord, Spotify, Telegram: зелёная — отвечает, красная — нет. ↻ — проверить ещё раз, наведите на таблетку — причина.", "Green means the service responded. Red means it did not. Select ↻ to retry or hover for details.")),
        (Language.Text("Если что-то не так", "Troubleshooting"), Language.Text("Журнал — «Настройки» → «Открыть журнал». Его можно приложить к сообщению об ошибке на GitHub.", "Select Settings → Open log to view a log you can attach to a GitHub issue.")),
    };

    public static async Task Help(Window owner)
    {
        var p = new StackPanel { Spacing = 12 };
        p.Children.Add(Ui.Text(Language.Text("Как пользоваться", "How to use StartPack"), 20, weight: FontWeight.SemiBold));
        bool first = true;
        foreach (var (t, x) in HelpItems)
        {
            if (!first) p.Children.Add(Sep());
            first = false;
            var s = new StackPanel { Spacing = 3 };
            s.Children.Add(Ui.Text(t, 15, weight: FontWeight.SemiBold));
            s.Children.Add(Ui.Text(x, 13.5, Pal.TextDim, wrap: true));
            p.Children.Add(s);
        }
        Window w = Ui.Dialog(Language.Text("Возможности", "Features"), new ScrollViewer { Content = p, MaxHeight = 620 }, 620);
        var ok = Ui.Btn(Language.Text("Понятно", "Got it"), Kind.Primary);
        ok.HorizontalAlignment = HorizontalAlignment.Right;
        ok.Margin = new Thickness(0, 10, 0, 0);
        ok.Click += (_, _) => w.Close();
        p.Children.Add(ok);
        await w.ShowDialog(owner);
    }

    // ---------------------------------------------------------------- настройки

    public static async Task Settings(Window owner, Engine e)
    {
        var c = e.Cfg;
        var main=(MainWindow)owner;
        void Live(){e.Save();main.ApplyLook();}
        var p = new StackPanel { Spacing = 14 };
        p.Children.Add(Ui.Text(Language.Text("Настройки", "Settings"), 20, weight: FontWeight.SemiBold));

        p.Children.Add(Section(Language.Text("ЯЗЫК · ПОСЛЕ ПЕРЕЗАПУСКА", "LANGUAGE · AFTER RESTART")));
        p.Children.Add(Choice(new[] { Language.Text("Как в системе", "System"), "Русский", "English" },
            new[] { "system", "ru", "en" }, c.LanguageMode, value => { c.LanguageMode = value; e.Save(); }));
        p.Children.Add(Section(Language.Text("ТЕМА", "THEME")));
        p.Children.Add(Choice(new[] { Language.Text("Тёмная", "Dark"), Language.Text("Светлая", "Light"), Language.Text("Как в системе", "System") }, new[] { "dark", "light", "system" }, c.Theme, v =>
        {
            c.Theme = v; Live();
        }));
        p.Children.Add(Ui.Text(Language.Text("Изменения сразу видны в главном окне. Введите свой цвет в формате #RRGGBB.", "Changes appear immediately in the main window. Enter custom colors as #RRGGBB."), 12.5, Pal.TextDim));
        p.Children.Add(Section(Language.Text("ОФОРМЛЕНИЕ", "APPEARANCE")));
        p.Children.Add(ColorRow(Language.Text("Акцент", "Accent"),c.Accent,v=>{c.Accent=v??"auto";Live();}));
        p.Children.Add(ColorRow(Language.Text("Фон", "Background"),c.Background,v=>{c.Background=v;Live();}));
        p.Children.Add(ColorRow(Language.Text("Запущены", "Running"),c.ActiveColor,v=>{c.ActiveColor=v;Live();}));
        p.Children.Add(ColorRow(Language.Text("Остановлены", "Stopped"),c.IdleColor,v=>{c.IdleColor=v;Live();}));
        var panelButton=Ui.Btn(Language.Text("Настроить мини-панель…", "Configure mini panel…"));
        panelButton.Click+=async (_,_)=>await PanelSettings(main,e,(Window)TopLevel.GetTopLevel(panelButton));
        p.Children.Add(Field(Language.Text("Мини-панель", "Mini panel"),panelButton));
        p.Children.Add(Number(Language.Text("Оверлей, %", "Overlay, %"),c.OverlayOpacity,20,100,v=>{c.OverlayOpacity=v;Live();}));
        void SizeRow(string title, int current, Action<int> change)
        {
            var line = new Grid { ColumnDefinitions = new("145,*") };
            line.Children.Add(Ui.Text(title));
            var choices = Choice(new[] { Language.Text("Обычный", "Normal"), Language.Text("Крупный", "Large"), Language.Text("Ещё крупнее", "Larger") }, new[] { "0", "1", "2" }, current.ToString(), v => { change(int.Parse(v)); Live(); });
            Grid.SetColumn(choices, 1); line.Children.Add(choices); p.Children.Add(line);
        }
        SizeRow(Language.Text("Размер текста", "Text size"), c.TextSize, v => c.TextSize = v);
        SizeRow(Language.Text("Размер карточек", "Card size"), c.CardSize, v => c.CardSize = v);
        p.Children.Add(Choice(new[] { Language.Text("Прямые углы", "Square"), Language.Text("Скруглённые", "Rounded"), Language.Text("Округлые", "Round") }, new[] { "0", "12", "20" }, c.Radius.ToString(), v => { c.Radius = int.Parse(v); Live(); }));
        var reset = Ui.Btn(Language.Text("Сбросить оформление", "Reset appearance"));
        p.Children.Add(reset);

        p.Children.Add(Section(Language.Text("ЗАПУСК", "STARTUP")));
        p.Children.Add(Toggle(Language.Text("Не держать zapret и VPN включёнными вместе", "Pause zapret while a VPN is connected"), Language.Text("Вместе они ломают Discord и YouTube. VPN подключился — zapret останавливается, отключился — запускается снова.", "Using both can disrupt Discord and YouTube. When the VPN disconnects, zapret resumes."), c.PauseZapretForVpn, v => { c.PauseZapretForVpn = v; e.Save(); }));
        p.Children.Add(Toggle(Language.Text("Проверять связь после запуска", "Check connectivity after launch"), Language.Text("YouTube, Discord, Spotify и Telegram — зелёная точка значит, что отвечают.", "A green dot means YouTube, Discord, Spotify or Telegram responded."), c.NetCheck, v => { c.NetCheck = v; e.Save(); }));
        p.Children.Add(Toggle(Language.Text("Проверять обновления при каждом запуске", "Check for updates at startup"), Language.Text("Если есть новая версия Старт-пака, вверху появится кнопка «Обновить».", "An Update button appears at the top when a new version is available."), c.CheckUpdates, v => { c.CheckUpdates = v; e.Save(); }));

        p.Children.Add(Section("ZAPRET"));
        var ifaces = Zapret.Interfaces();
        var cb = new ComboBox { ItemsSource = ifaces.Select(i => i == "any" ? Language.Text("любой (рекомендуется)", "Any (recommended)") : i).ToList(), SelectedIndex = Math.Max(0, ifaces.IndexOf(c.Zapret.Interface)), MinWidth = 260 };
        cb.SelectionChanged += (_, _) => { if (cb.SelectedIndex >= 0) { c.Zapret.Interface = ifaces[cb.SelectedIndex]; e.Save(); } };
        var ifRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        ifRow.Children.Add(Ui.Text(Language.Text("Сетевой интерфейс", "Network interface"), 14));
        ifRow.Children.Add(cb);
        p.Children.Add(ifRow);
        p.Children.Add(Toggle(Language.Text("Игровой фильтр TCP", "TCP game filter"), Language.Text("Обход и для игр (порты выше 1024). Включайте, если не работают игры, — иначе лучше оставить выключенным.", "Include game ports above 1024. Enable only if games fail to connect."), c.Zapret.GameFilterTcp, v => { c.Zapret.GameFilterTcp = v; e.Save(); }));
        p.Children.Add(Toggle(Language.Text("Игровой фильтр UDP", "UDP game filter"), null, c.Zapret.GameFilterUdp, v => { c.Zapret.GameFilterUdp = v; e.Save(); }));
        p.Children.Add(Ui.Text(Language.Text("Изменения применятся при следующем запуске zapret.", "Changes take effect the next time zapret starts."), 12.5, Pal.TextDim));

        p.Children.Add(Section(Language.Text("О ПРОГРАММЕ", "ABOUT")));
        p.Children.Add(Ui.Text(Language.Text("Старт-пак для Linux ", "StartPack for Linux ") + App.Version + Language.Text(" (бета) · ", " (beta) · ") + Sys.Os().Name, 14));
        var links = new WrapPanel();
        var gh = Ui.Btn(Language.Text("Проект на GitHub", "Project on GitHub"), Kind.Secondary, "🌐"); gh.Margin = new Thickness(0, 0, 8, 8);
        gh.Click += (_, _) => Sys.Open("https://github.com/" + Engine.ProjectRepo);
        var log = Ui.Btn(Language.Text("Открыть журнал", "Open log")); log.Margin = new Thickness(0, 0, 8, 8);
        log.Click += (_, _) => Sys.Open(Log.FilePath);
        var thanks = Ui.Btn(Language.Text("Поблагодарить", "Support us"), Kind.Ghost, "♡"); thanks.Margin = new Thickness(0, 0, 8, 8);
        thanks.Click += (_, _) => Sys.Open("https://www.donationalerts.com/c/hornetdx");
        links.Children.Add(gh); links.Children.Add(log); links.Children.Add(thanks);
        p.Children.Add(links);

        Window w = Ui.Dialog(Language.Text("Настройки", "Settings"), new ScrollViewer { Content = p, MaxHeight = Math.Clamp(owner.Bounds.Height - 88, 340, 700) }, 640);
        reset.Click += (_, _) =>
        {
            c.Theme = "system"; c.View = "compact"; c.Accent = "auto"; c.TextSize = c.CardSize = 0;
            c.Background=c.ActiveColor=c.IdleColor=null;c.Panel=new();c.OverlayOpacity=90;c.Radius = 12; c.ShowConnection = true; e.Save(); w.Close();
        };
        var done = Ui.Btn(Language.Text("Готово", "Done"), Kind.Primary);
        done.HorizontalAlignment = HorizontalAlignment.Right;
        done.Click += (_, _) => w.Close();
        p.Children.Add(done);
        await w.ShowDialog(owner);
    }

    // ---------------------------------------------------------------- добавить

    public static int AddStandard(Engine e)
    {
        int n = 0;
        foreach (Known k in Catalog.All)
        {
            if (e.Cfg.Items.Any(i => i.Kind == k.Kind)) continue;
            e.Cfg.Items.Add(Catalog.Make(k, Catalog.Detect(k)));
            n++;
        }
        // VPN — в конец списка
        var vpn = e.Cfg.Items.Where(i => i.IsVpn).ToList();
        e.Cfg.Items.RemoveAll(i => i.IsVpn);
        e.Cfg.Items.AddRange(vpn.OrderBy(i => i.Kind == "warp" ? 0 : 1));
        e.Save();
        e.Refresh();
        return n;
    }

    public static async Task Add(Window owner, Engine e)
    {
        var p = new StackPanel { Spacing = 12 };
        p.Children.Add(Ui.Text(Language.Text("Добавить", "Add"), 20, weight: FontWeight.SemiBold));
        Window w = Ui.Dialog(Language.Text("Добавить", "Add"), p, 520);
        var std = Ui.Btn(Language.Text("Стандартный набор — все программы", "Standard set — all apps"), Kind.Primary, "★");
        std.Click += (_, _) => { int n = AddStandard(e); w.Close(); };
        p.Children.Add(std);
        p.Children.Add(Ui.Text(Language.Text("zapret, TG WS Proxy, Spotify, Telegram, Discord, Cloudflare WARP, Happ. Чего нет на компьютере — появится с кнопкой «Установить».", "zapret, TG WS Proxy, Spotify, Telegram, Discord, Cloudflare WARP and Happ. Missing apps have an Install button."), 13, Pal.TextDim, wrap: true));
        p.Children.Add(Sep());
        var own = Ui.Btn(Language.Text("Своя программа", "Custom app"), Kind.Secondary, "+");
        own.Click += async (_, _) =>
        {
            w.Close();
            var it = new Item { Name = "", Command = "" };
            if (await Edit(owner, e, it, true)) { e.Cfg.Items.Insert(e.Cfg.Items.Count(i => !i.IsVpn), it); e.Save(); e.Refresh(); }
        };
        p.Children.Add(own);
        await w.ShowDialog(owner);
    }

    // ---------------------------------------------------------------- изменить

    public static async Task<bool> Edit(Window owner, Engine e, Item it, bool isNew = false)
    {
        bool known = Catalog.Get(it.Kind) != null;
        var p = new StackPanel { Spacing = 10 };
        p.Children.Add(Ui.Text(isNew ? Language.Text("Своя программа", "Custom app") : Language.Text("Изменить: ", "Edit: ") + it.Name, 20, weight: FontWeight.SemiBold));
        TextBox Field(string label, string value, string hint = null)
        {
            p.Children.Add(Ui.Text(label, 13.5, Pal.TextDim));
            var tb = new TextBox { Text = value ?? "", Watermark = hint };
            p.Children.Add(tb);
            return tb;
        }
        TextBox name = Field(Language.Text("Название", "Name"), it.Name);
        TextBox cmd = Field(Language.Text("Что запускать", "Command"), it.Command, Language.Text("/usr/bin/программа или flatpak:org.id", "/usr/bin/app or flatpak:org.id"));
        if (it.Kind == "zapret") cmd.IsEnabled = false;
        var browse = Ui.Btn(Language.Text("Выбрать файл", "Choose file"));
        browse.Click += async (_, _) =>
        {
            var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = Language.Text("Что запускать", "Command"), AllowMultiple = false });
            if (files.Count > 0)
            {
                string path = files[0].TryGetLocalPath();
                if (path != null)
                {
                    cmd.Text = path;
                    if (string.IsNullOrWhiteSpace(name.Text)) name.Text = Path.GetFileNameWithoutExtension(path);
                }
            }
        };
        if (it.Kind != "zapret") p.Children.Add(browse);
        TextBox args = Field(Language.Text("Параметры", "Arguments"), it.Args);
        TextBox proc = Field(Language.Text("Процесс", "Process"), it.Process, Language.Text("имя процесса — по нему видно, что программа работает", "Process name used to detect running apps"));
        if (known) { proc.IsEnabled = false; p.Children.Add(Ui.Text(Language.Text("Тип и имя процесса определены по самой программе.", "App type and process name detected automatically."), 12.5, Pal.TextDim)); }
        var delay = new NumericUpDown { Value = it.Delay, Minimum = 0, Maximum = 120, Increment = 1, FormatString = "0", Width = 140, HorizontalAlignment = HorizontalAlignment.Left };
        p.Children.Add(Ui.Text(Language.Text("Пауза после запуска, сек", "Delay after launch, s"), 13.5, Pal.TextDim));
        p.Children.Add(delay);
        if (it.Kind == "warp")
        {
            var ac = new CheckBox { Content = Language.Text("Подключать после запуска", "Connect after launch"), IsChecked = it.AutoConnect };
            ac.IsCheckedChanged += (_, _) => it.AutoConnect = ac.IsChecked == true;
            p.Children.Add(ac);
        }

        bool saved = false;
        Window w = Ui.Dialog(isNew ? Language.Text("Добавить", "Add") : Language.Text("Изменить", "Edit"), p, 560);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        var cancel = Ui.Btn(Language.Text("Отмена", "Cancel")); cancel.Click += (_, _) => w.Close();
        var ok = Ui.Btn(Language.Text("Сохранить", "Save"), Kind.Primary);
        ok.Click += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(name.Text) || (it.Kind != "zapret" && string.IsNullOrWhiteSpace(cmd.Text)))
            {
                await Ui.Info(w, Language.Text("Не хватает данных", "Missing information"), Language.Text("Заполните название и что запускать.", "Enter a name and a command."));
                return;
            }
            it.Name = name.Text.Trim();
            if (it.Kind != "zapret") it.Command = cmd.Text.Trim();
            it.Args = args.Text?.Trim() ?? "";
            if (!known) it.Process = string.IsNullOrWhiteSpace(proc.Text) ? Path.GetFileName(it.Command.Split(' ')[0]) : proc.Text.Trim();
            it.Delay = (int)(delay.Value ?? 0);
            e.Save();
            saved = true;
            w.Close();
        };
        row.Children.Add(cancel); row.Children.Add(ok);
        p.Children.Add(row);
        await w.ShowDialog(owner);
        return saved;
    }

    // ---------------------------------------------------------------- официальный сайт

    public static async Task Page(Window owner, Known k)
    {
        if (await Ui.Ask(owner, Language.Text("Скачать ", "Download ") + k.Name + Language.Text(" с официального сайта", " from official site"),
            k.PageHint + Language.Text("\n\nПосле установки вернитесь в Старт-пак — он сам найдёт программу.\n\n", "\n\nAfter installation, return to StartPack to detect the app automatically.\n\n") + k.Page, Language.Text("Открыть сайт", "Open website"), Language.Text("Закрыть", "Close")))
            Sys.Open(k.Page);
    }
}
