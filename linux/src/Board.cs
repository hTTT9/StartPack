using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;

namespace StartPack.Linux;

public partial class MainWindow
{
    Config C => e.Cfg;
    ScrollViewer scroll;
    Button profile, grouping, view;
    TextBox search;
    Window overlay;
    ToggleSwitch overlayControl;

    void UpdateOverlay()
    {
        if (!IsVisible) return;
        if (!C.Overlay) { overlay?.Close(); return; }
        if (overlay == null)
        {
            overlay = new Window
            {
                Width = 300,
                SizeToContent = SizeToContent.Height,
                CanResize = false,
                Topmost = true,
                Title = Language.Text("Старт-пак · Оверлей", "StartPack · Overlay"),
                ShowInTaskbar = false,
                SystemDecorations = SystemDecorations.None,
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            overlay.Closed += (_, _) => { overlay = null; if (IsVisible && C.Overlay) overlayControl.IsChecked = false; };
            overlay.PointerPressed += (_, a) =>
            {
                if (a.GetCurrentPoint(overlay).Properties.IsLeftButtonPressed && !a.Handled) overlay.BeginMoveDrag(a);
            };
        }
        var content = new StackPanel { Spacing = 5, Margin = new Thickness(12, 6) };
        var head = new Grid { ColumnDefinitions = new("*,Auto") };
        var close = IconButton("×", Language.Text("Скрыть оверлей", "Hide overlay"));
        close.Click += (_, _) => overlayControl.IsChecked = false;
        Put(head, Ui.Text(Language.Text($"Старт-пак · работает {C.Items.Count(e.IsRunning)} из {C.Items.Count}", $"StartPack · {C.Items.Count(e.IsRunning)} of {C.Items.Count} running"), 14, Pal.Text, FontWeight.SemiBold), 0);
        Put(head, close, 1); content.Children.Add(head);
        var running = string.Join(", ", C.Items.Where(e.IsRunning).Select(i => i.Name));
        if (running.Length > 0) content.Children.Add(Ui.Text(running, 12, Pal.TextDim));
        if (C.ShowConnection) foreach (var n in e.Net)
            {
                var line = Row(8);
                line.Children.Add(Ui.Dot(n.State == "ok" ? Pal.Green : n.State == "fail" ? Pal.Red : Pal.TextFaint));
                line.Children.Add(Ui.Text(n.Name, 13));
                line.Children.Add(Ui.Text(n.State switch { "ok" => n.Ms >= 0 ? n.Ms + Language.Text(" мс", " ms") : Language.Text("доступен", "online"), "fail" => Language.Text("нет связи", "offline"), "checking" => "…", _ => Language.Text("не проверено", "unchecked") }, 12, Pal.TextDim));
                content.Children.Add(line);
            }
        overlay.Opacity=Math.Clamp(C.OverlayOpacity,20,100)/100d;
        overlay.Background = Pal.Surface;
        overlay.Content = content;
        if (!overlay.IsVisible) overlay.Show();
    }

    Grid toolbar;
    StackPanel links;
    bool narrow, dragging, runningOnly;
    int columns;
    readonly List<(Border box, Item item, string group)> targets = new();
    static StackPanel Row(int gap) => new() { Orientation = Orientation.Horizontal, Spacing = gap, VerticalAlignment = VerticalAlignment.Center };
    static void Put(Grid g, Control c, int col, int row = 0)
    {
        Grid.SetColumn(c, col); Grid.SetRow(c, row); g.Children.Add(c);
    }

    static Button IconButton(string glyph, string tip)
    {
        var b = Ui.Btn("", Kind.Ghost, glyph, 17);
        b.Width = 36; b.Height = 32; b.Padding = new Thickness(0);
        b.HorizontalContentAlignment = HorizontalAlignment.Center;
        ToolTip.SetTip(b, tip);
        Avalonia.Automation.AutomationProperties.SetName(b, tip);
        return b;
    }

    void SystemChanged(object sender, PlatformColorValues colors) => Dispatcher.UIThread.Post(() =>
    {
        if (IsVisible && C.Theme == "system" && Pal.Dark != Pal.UseDark(C.Theme, colors.ThemeVariant)) ApplyLook();
    });

    internal void ApplyLook()
    {
        string filter = search.Text;
        var offset = scroll.Offset;
        Pal.Apply(Application.Current, C.Theme, C.Accent,C);
        Background=Pal.Bg;
        BuildWindow();
        Rebuild(); UpdatePanel();
        search.IsVisible = runningOnly || !string.IsNullOrEmpty(filter);
        search.Text = filter;
        Dispatcher.UIThread.Post(() => scroll.Offset = offset, DispatcherPriority.Loaded);
    }

    void SaySummary()
    {
        var n = C.Items.Count(i => e.IsRunning(i));
        status.Text = Language.Text($"Работает {n} из {C.Items.Count}", $"{n} of {C.Items.Count} running") + (e.ZapretPausedForVpn ? Language.Text(" · zapret на паузе из-за VPN", " · zapret paused while VPN is active") : "");
        ToolTip.SetTip(status, status.Text);
    }

    Grid Toolbar()
    {
        toolbar = new Grid
        {
            ColumnDefinitions = new("*,Auto"),
            RowDefinitions = new("Auto,Auto"),
            Margin = new Thickness(24, 4, 24, 10)
        };
        var controls = Row(6);
        profile = Ui.Btn(Language.Text("Профиль", "Profile"));
        profile.MaxWidth = 148;
        view = IconButton("▦", Language.Text("Вид списка и оформление", "Layout and appearance"));
        grouping = Ui.Btn(Language.Text("Разделы", "Sections"));
        var find = IconButton("⌕", Language.Text("Найти программу · Ctrl+F", "Find an app · Ctrl+F"));
        find.Click += (_, _) => Find();
        controls.Children.Add(profile); controls.Children.Add(view); controls.Children.Add(grouping); controls.Children.Add(find);
        Put(toolbar, controls, 0);
        links = Row(4);
        var refresh = IconButton("↻", Language.Text("Проверить связь", "Check connectivity"));
        refresh.Click += async (_, _) => await e.CheckNet();
        links.Children.Add(refresh); links.Children.Add(netRow);
        links.HorizontalAlignment = HorizontalAlignment.Right;
        Put(toolbar, links, 1);
        search = new TextBox { Watermark = Language.Text("Найти программу · Esc — закрыть", "Find an app · Esc to close"), IsVisible = false, Margin = new Thickness(0, 6, 0, 0) };
        search.TextChanged += (_, _) => { scroll.Offset = default; Rebuild(); };
        toolbar.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        var filter = new Grid { ColumnDefinitions = new("*,Auto"), IsVisible = false };
        var only = new CheckBox { Content = Language.Text("Только запущенные", "Running only"), IsChecked = runningOnly, Margin = new Thickness(12, 6, 0, 0) };
        only.IsCheckedChanged += (_, _) => { runningOnly = only.IsChecked == true; Rebuild(); };
        search.PropertyChanged += (_, a) =>
        {
            if (a.Property == IsVisibleProperty) { filter.IsVisible = search.IsVisible; if (!search.IsVisible) only.IsChecked = false; }
        };
        Put(filter, search, 0); Put(filter, only, 1);
        Put(toolbar, filter, 0, 2); Grid.SetColumnSpan(filter, 2);
        return toolbar;
    }

    void ResizeLayout()
    {
        double w = Bounds.Width > 0 ? Bounds.Width : Width;
        bool small = w < 1000;
        int n = Math.Clamp((int)((w - 64) / 302), 2, 4);
        Grid.SetRow(links, small ? 1 : 0);
        Grid.SetColumn(links, small ? 0 : 1);
        Grid.SetColumnSpan(links, small ? 2 : 1);
        links.Margin = new Thickness(0, small ? 6 : 0, 0, 0);
        count.IsVisible = w >= 1000;
        if (narrow != small || columns != n) { narrow = small; columns = n; Rebuild(); }
    }

    void Find()
    {
        search.IsVisible = true; search.Focus(); search.SelectAll();
    }

    void Shortcut(object sender, KeyEventArgs args)
    {
        if (args.Key == Key.F && args.KeyModifiers.HasFlag(KeyModifiers.Control)) Find();
        else if (args.Key == Key.Escape && search.IsVisible) { search.Text = ""; search.IsVisible = false; profile.Focus(); }
        else return;
        args.Handled = true;
    }

    static void Option(MenuFlyout menu, string title, Action action, bool selected = false)
    {
        var item = new MenuItem { Header = (selected ? "✓  " : "") + title };
        item.Click += (_, _) => action();
        menu.Items.Add(item);
    }

    void SaveLayout() { C.SaveProfile(); e.Save(); Rebuild(); }

    async Task NameDialog(bool forProfile)
    {
        var label = forProfile ? Language.Text("Новый профиль из текущего", "Copy current profile") : Language.Text("Новый раздел", "New section");
        var field = new TextBox { Watermark = Language.Text("Название", "Name"), MaxLength = 32 };
        var stack = new StackPanel { Spacing = 12 };
        var window = Ui.Dialog(label, stack, 400);
        var ok = Ui.Btn(Language.Text("Создать", "Create"), Kind.Primary);
        var error = Ui.Text("", 13, Pal.Red);
        stack.Children.Add(Ui.Text(label, 17, weight: FontWeight.SemiBold)); stack.Children.Add(field);
        stack.Children.Add(error); stack.Children.Add(ok);
        ok.Click += (_, _) =>
        {
            string name = field.Text?.Trim() ?? "";
            if (name.Length == 0 || (forProfile ? C.Profiles.ContainsKey(name) || C.Profile == name : C.Sections.Contains(name)))
            { error.Text = Language.Text("Введите уникальное название.", "Enter a unique name."); return; }
            if (forProfile) C.ChooseProfile(name);
            else { C.Sections.Add(name); C.Grouping = "custom"; }
            SaveLayout(); window.Close();
        };
        window.Opened += (_, _) => field.Focus();
        await window.ShowDialog(this);
    }

    void RefreshMenus()
    {
        links.IsVisible = C.ShowConnection;
        profile.Content = Ui.Text(Language.Text("Профиль: ", "Profile: ") + Language.Label(C.Profile), 13, weight: FontWeight.SemiBold);
        if (profile.Flyout?.IsOpen != true)
        {
            var pm = new MenuFlyout();
            foreach (string name in C.Profiles.Keys.Append(C.Profile).Distinct())
                Option(pm, Language.Label(name), () => { C.ChooseProfile(name); SaveLayout(); }, name == C.Profile);
            Option(pm, Language.Text("Новый профиль из текущего", "Copy current profile"), () => _ = NameDialog(true));
            if (C.Profile != "Все") Option(pm, Language.Text("Удалить текущий профиль", "Delete current profile"), async () =>
            {
                string old = C.Profile;
                if (await Ui.Ask(this, Language.Text("Удалить профиль «", "Delete profile «") + old + "»?", Language.Text("Программы останутся в списке.", "Apps will stay in the list."), Language.Text("Удалить", "Delete")))
                { C.ChooseProfile("Все"); C.Profiles.Remove(old); SaveLayout(); }
            });
            profile.Flyout = pm;
        }
        if (view.Flyout?.IsOpen != true)
        {
            var vm = new MenuFlyout();
            foreach (var (id, title) in new[] { ("compact", Language.Text("Компактный список", "Compact list")), ("list", Language.Text("Обычный список", "Standard list")), ("tiles", Language.Text("Плитки", "Tiles")) })
                Option(vm, title, () => { C.View = id; scroll.Offset = default; SaveLayout(); }, C.View == id);
            Option(vm, Language.Text("Строка связи", "Connection status"), () => { C.ShowConnection = !C.ShowConnection; SaveLayout(); }, C.ShowConnection);
            Option(vm, Language.Text("Оформление", "Appearance"), async () => { await Dialogs.Settings(this, e); ApplyLook(); });
            view.Flyout = vm;
        }
        if (grouping.Flyout?.IsOpen != true)
        {
            var gm = new MenuFlyout();
            foreach (var (id, title) in new[] { ("auto", Language.Text("По типу", "By type")), ("custom", Language.Text("Свои разделы", "Custom sections")), ("none", Language.Text("Без разделов", "No sections")) })
                Option(gm, title, () => { C.Grouping = id; SaveLayout(); }, C.Grouping == id);
            Option(gm, Language.Text("Создать раздел", "Create section"), () => _ = NameDialog(false));
            grouping.Flyout = gm;
        }
    }

    string Details(Item i) => string.Join("\n", new[]{i.Command,i.Message,
        i.Kind=="zapret"?Language.Text("Стратегия: ", "Strategy: ")+Zapret.Pretty(C.Zapret.Strategy):null,
        i.Kind=="happ"?Language.Text("Подключение в окне Happ", "Connect in Happ"):null,
        i.Kind=="warp" && i.AutoConnect?Language.Text("Автоподключение включено", "Auto-connect enabled"):null,
        Language.Text("Задержка запуска: ", "Launch delay: ")+i.Delay+Language.Text(" с", " s")}.Where(s => !string.IsNullOrEmpty(s)));

    void DrawGroups()
    {
        string term = search.Text?.Trim() ?? "";
        bool filtering = term != "" || runningOnly;
        foreach (string group in C.Groups())
        {
            var items = C.Items.Where(i => C.Group(i) == group && (!runningOnly || e.IsRunning(i)) && i.Name.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
            if (items.Count == 0 && (C.Grouping != "custom" || filtering)) continue;
            bool folded = !filtering && C.Folded.Contains(group);
            if (group != "") cards.Children.Add(GroupHeader(group, items, folded, filtering));
            if (folded) continue;
            if (C.View != "tiles") foreach (var item in items) cards.Children.Add(Card(item));
            else
            {
                int n = Math.Max(2, columns);
                foreach (var chunk in items.Chunk(n))
                {
                    var row = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(",", Enumerable.Repeat("*", n))) };
                    for (int i = 0; i < chunk.Length; i++)
                    {
                        var card = Card(chunk[i]); card.Margin = new Thickness(i == 0 ? 0 : 4, 0, i == n - 1 ? 0 : 4, 0);
                        Put(row, card, i);
                    }
                    cards.Children.Add(row);
                }
            }
        }
        if (cards.Children.Count == 0) cards.Children.Add(Ui.Text(Language.Text("Ничего не найдено. Нажмите Esc, чтобы вернуться к списку.", "No matches. Press Esc to return to the list."), 14, Pal.TextDim));
    }

    Border GroupHeader(string group, List<Item> items, bool folded, bool filtered)
    {
        var grid = new Grid { ColumnDefinitions = new("36,*,62,40") };
        var fold = IconButton(folded ? "›" : "⌄", folded ? Language.Text("Развернуть", "Expand") : Language.Text("Свернуть", "Collapse"));
        fold.IsEnabled = !filtered;
        fold.Click += (_, _) => { if (!C.Folded.Remove(group)) C.Folded.Add(group); SaveLayout(); };
        Put(grid, fold, 0);
        var title = Ui.Text(Language.Label(group) + "    " + items.Count(i => i.Enabled) + "/" + items.Count, 14, Pal.Text, FontWeight.SemiBold);
        var groupTitle = Row(9);
        var symbol = C.SectionIcons.GetValueOrDefault(group) ?? group;
        var stroke = C.SectionColors.GetValueOrDefault(group) switch
        {
            "Синий" => Pal.Blue,
            "Зелёный" => Pal.Green,
            "Янтарный" => Pal.Amber,
            "Красный" => Pal.Red,
            _ => Pal.Accent
        };
        string icon = symbol switch
        {
            "VPN" => "M2,10 A8,8 0 1 1 18,10 A8,8 0 1 1 2,10 M2,10 L18,10 M10,2 C5,5 5,15 10,18 C15,15 15,5 10,2",
            "Обход блокировок" => "M10,2 L17,5 L17,10 Q17,15 10,18 Q3,15 3,10 L3,5 Z",
            _ => "M2,4 L18,4 L18,16 L2,16 Z M2,8 L18,8"
        };
        groupTitle.Children.Add(new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(icon), Stroke = stroke, StrokeThickness = 1.5, Width = 20, Height = 20, VerticalAlignment = VerticalAlignment.Center });
        groupTitle.Children.Add(title);
        Put(grid, groupTitle, 1); DragHandle(title, null, group);
        var play = IconButton("▷", Language.Text("Запустить включённые программы раздела, включая скрытые поиском", "Launch enabled apps in this section, including those hidden by search"));
        play.Background = Ui.Mix(Pal.Surface, Pal.Accent, .12);
        play.HorizontalAlignment = HorizontalAlignment.Center;
        play.IsEnabled = C.Queue(group).Count > 0 && !runningAll;
        play.Click += async (_, _) => await RunAll(group);
        Put(grid, play, 2);
        var more = IconButton("⋯", Language.Text("Настроить раздел", "Edit section"));
        more.HorizontalAlignment = HorizontalAlignment.Center;
        var menu = new MenuFlyout();
        var colors = new MenuItem { Header = Language.Text("Цвет значка", "Icon color") };
        foreach (string value in new[] { "По умолчанию", "Синий", "Зелёный", "Янтарный", "Красный" })
        {
            var pick = new MenuItem { Header = Language.Label(value) };
            pick.Click += (_, _) => { C.SectionColors[group] = value; SaveLayout(); };
            colors.Items.Add(pick);
        }
        menu.Items.Add(colors);
        var icons = new MenuItem { Header = Language.Text("Значок", "Icon") };
        foreach (var (key, label) in new[] { ("Программы", Language.Text("Окно", "Window")), ("VPN", Language.Text("Глобус", "Globe")), ("Обход блокировок", Language.Text("Щит", "Shield")) })
        {
            var pick = new MenuItem { Header = label };
            pick.Click += (_, _) => { C.SectionIcons[group] = key; SaveLayout(); };
            icons.Items.Add(pick);
        }
        menu.Items.Add(icons);
        int idx = C.Sections.IndexOf(group);
        void Shift(int d) { C.Sections.Remove(group); C.Sections.Insert(idx + d, group); SaveLayout(); }
        if (idx > 0) Option(menu, Language.Text("Выше", "Move up"), () => Shift(-1));
        if (idx < C.Sections.Count - 1) Option(menu, Language.Text("Ниже", "Move down"), () => Shift(1));
        Option(menu, Language.Text("Создать раздел", "Create section"), () => _ = NameDialog(false));
        if (group is not ("Программы" or "VPN" or "Обход блокировок"))
            Option(menu, Language.Text("Удалить раздел", "Delete section"), async () =>
            {
                if (!await Ui.Ask(this, Language.Text("Удалить раздел «", "Delete section «") + group + "»?", Language.Text("Карточки вернутся в разделы по типу.", "Apps will return to sections based on their type."), Language.Text("Удалить", "Delete"))) return;
                foreach (var i in C.Items.Where(i => i.Section == group)) i.Section = "";
                C.Sections.Remove(group); C.Folded.Remove(group); C.SectionColors.Remove(group); C.SectionIcons.Remove(group); SaveLayout();
            });
        more.Flyout = menu; Put(grid, more, 3);
        var box = new Border { Child = grid, Padding = new Thickness(2, 0, 8, 0), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8) };
        targets.Add((box, null, group));
        return box;
    }

    static readonly Cursor DragCursor = new(StandardCursorType.SizeAll);
    void DragHandle(Control handle, Item source, string section)
    {
        Point origin = default;
        bool active = false;
        Border highlighted = null;
        IBrush prior = null;
        void Clear()
        {
            if (highlighted != null) highlighted.BorderBrush = prior;
            highlighted = null;
        }
        handle.Cursor = DragCursor;
        handle.PointerPressed += (_, a) =>
        {
            if (!a.GetCurrentPoint(handle).Properties.IsLeftButtonPressed) return;
            origin = a.GetPosition(scroll); dragging = true;
            a.Pointer.Capture(handle); a.Handled = true;
        };
        handle.PointerMoved += (_, a) =>
        {
            if (a.Pointer.Captured != handle) return;
            var pos = a.GetPosition(scroll);
            if (!active && Math.Abs(pos.X - origin.X) + Math.Abs(pos.Y - origin.Y) < 5) return;
            active = true;
            if (pos.Y < 24 || pos.Y > scroll.Bounds.Height - 24)
                scroll.Offset = new Vector(0, scroll.Offset.Y + (pos.Y < 24 ? -18 : 18));
            Clear();
            foreach (var t in targets)
            {
                if (!new Rect(scroll.Bounds.Size).Contains(pos) || !new Rect(t.box.Bounds.Size).Contains(a.GetPosition(t.box))) continue;
                if (source == null && section == t.group) break;
                if (source != null && (source == t.item || (C.Grouping != "custom" && C.Group(source) != t.group))) break;
                highlighted = t.box; prior = t.box.BorderBrush; t.box.BorderBrush = Pal.Accent; break;
            }
        };
        handle.PointerCaptureLost += (_, _) => { active = false; dragging = false; Clear(); };
        handle.PointerReleased += (_, a) =>
        {
            if (a.Pointer.Captured != handle) return;
            var t = targets.FirstOrDefault(x => x.box == highlighted);
            bool drop = active && t.box != null && new Rect(t.box.Bounds.Size).Contains(a.GetPosition(t.box));
            a.Pointer.Capture(null);
            if (!drop) return;
            if (source == null)
            {
                int index = C.Sections.IndexOf(t.group);
                C.Sections.Remove(section); C.Sections.Insert(index, section);
            }
            else
            {
                Item before = t.item;
                if (before != null)
                {
                    var p = a.GetPosition(t.box);
                    bool after = C.View == "tiles" ? p.X > t.box.Bounds.Width / 2 : p.Y > t.box.Bounds.Height / 2;
                    if (after) before = C.Items.Where(i => C.Group(i) == t.group).SkipWhile(i => i != before).Skip(1).FirstOrDefault();
                }
                C.MoveItem(source, t.group, before);
            }
            SaveLayout();
        };
    }
}
