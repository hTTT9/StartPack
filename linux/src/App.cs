// Точка входа и оформление.
//   startpack               — окно
//   startpack --autorun     — «Запустить всё» без окна (так его запускает автозапуск при входе в систему)
//   startpack --selftest F  — самопроверка без окна, результат — в файл F (для GitHub Actions)
//   startpack --screenshots D — снимки окон без экрана в папку D

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace StartPack.Linux;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        Language.Select("system");
        if (args.Length > 0 && args[0] == "--selftest") return SelfTest.Run(args.Length > 1 ? args[1] : "selftest.log");
        if (args.Length > 0 && args[0] == "--screenshots") return Shots.Run(args.Length > 1 ? args[1] : "shots");
        if (args.Contains("--version")) { Console.WriteLine(Language.Text("Старт-пак для Linux ", "StartPack for Linux ") + App.Version); return 0; }
        if (args.Contains("--autorun")) return Autorun();

        if (!SingleInstance.Acquire()) return 0;   // уже открыт — показали его окно
        App.Updated = args.Contains("--updated");
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        return 0;
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();

    // При входе в систему: всё из «Запустить всё», без окна. Пароль для zapret спросит системное окно.
    static int Autorun()
    {
        var cfg = Store.Load();
        var e = new Engine(cfg);
        Log.Write(Language.Text("старт", "startup"), Language.Text("автозапуск при входе в систему", "launch at login"));
        Thread.Sleep(5000);   // дать сети подняться
        e.RunAll().GetAwaiter().GetResult();
        return 0;
    }
}

// Второй запуск не открывает второе окно, а просит первое показаться.
public static class SingleInstance
{
    static FileStream lockFile;
    static string Dir => Path.Combine(Path.GetTempPath(), "startpack-" + Environment.UserName);
    public static string ShowRequest => Path.Combine(Dir, "show");

    public static bool Acquire()
    {
        Directory.CreateDirectory(Dir);
        try
        {
            lockFile = new FileStream(Path.Combine(Dir, "lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            return true;
        }
        catch (IOException)
        {
            File.WriteAllText(ShowRequest, DateTime.Now.ToString("O"));
            return false;
        }
    }
}

public class App : Application
{
    public const string Version = "1.1.1";
    public static bool Updated, Capturing;
    public static Config Cfg;
    public static Engine Engine;

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        Cfg ??= Store.Load();
        Pal.Apply(this, Cfg.Theme, Cfg.Accent, Cfg);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d)
        {
            Engine ??= new Engine(Cfg);
            d.MainWindow = new MainWindow(Engine);
        }
        base.OnFrameworkInitializationCompleted();
    }
}

// Цвета — как у Старт-пака для Windows: тёмная и мягкая светлая тема.
public static class Pal
{
    public static bool Dark;
    public static bool UseDark(string mode, Avalonia.Platform.PlatformThemeVariant? system) =>
        mode == "dark" || (mode == "system" && system == Avalonia.Platform.PlatformThemeVariant.Dark);
    public static IBrush Bg, Surface, SurfaceHover, SurfaceAlt, Border, Text, TextDim, TextFaint, Accent, AccentHover, OnAccent, Green, Red, Amber, Blue, Track;

    static IBrush B(uint rgb) => new SolidColorBrush(Color.FromUInt32(0xFF000000 | rgb));

    public static bool Custom(string value) => value?.Length==7 && value[0]=='#' && Color.TryParse(value,out _);
    public static SolidColorBrush Brush(string hex) => new(Color.Parse(hex));
    static double Lum(IBrush brush)
    {
        var c=((SolidColorBrush)brush).Color;
        static double F(double v)=>v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);
        return .2126*F(c.R/255d)+.7152*F(c.G/255d)+.0722*F(c.B/255d);
    }
    public static IBrush Readable(IBrush ink,IBrush surface)
    {
        double b=Lum(surface);
        var target=B(b>.18?0u:0xffffffu);
        for(int i=0;i<32;i++){
            double v=Lum(ink);
            if((Math.Max(v,b)+.05)/(Math.Min(v,b)+.05)>=4.5)return ink;
            ink=Ui.Mix(ink,target,.12);
        }
        return target;
    }
    public static void Apply(Application app, string mode, string accentName = "auto", Config config=null)
    {
        Avalonia.Platform.PlatformThemeVariant? system = null;
        if (mode == "system")
            try { system = app.PlatformSettings?.GetColorValues().ThemeVariant; }
            catch (NotSupportedException) { }
        Dark = UseDark(mode, system);
        if (Dark)
        {
            Bg = B(0x101218); Surface = B(0x1C202B); SurfaceHover = B(0x21252E); SurfaceAlt = B(0x2C3241); Border = B(0x262A33);
            Text = B(0xEBF1FC); TextDim = B(0xB4C1D5); TextFaint = B(0x99A8BF);
            Accent = B(0x34D399); AccentHover = B(0x6EE7B7); OnAccent = B(0x052E1C);
            Green = B(0x34D399); Red = B(0xF87171); Amber = B(0xFBBF24); Blue = B(0x60A5FA); Track = B(0x3A404C);
        }
        else
        {
            Bg = B(0xECF2FB); Surface = B(0xFFFFFF); SurfaceHover = B(0xF3F7FF); SurfaceAlt = B(0xE1EAF8); Border = B(0xCAD8EB);
            Text = B(0x13233D); TextDim = B(0x425675); TextFaint = B(0x536A89);
            Accent = B(0x095CCB); AccentHover = B(0x064CA9); OnAccent = B(0xFFFFFF);
            Green = B(0x08775C); Red = B(0xB91C1C); Amber = B(0xB45309); Blue = B(0x2563EB); Track = B(0xBCC3CC);
        }
        if(Custom(config?.Background)){
            Bg=Brush(config.Background);
            var target=B(Dark?0u:0xffffffu);
            for(int i=0;i<60 && (Dark?Lum(Bg)>.035:Lum(Bg)<.78);i++)Bg=Ui.Mix(Bg,target,.08);
            var contrast=B(Dark?0xffffffu:0u);
            Surface=Ui.Mix(Bg,contrast,Dark?.065:.045);
            SurfaceAlt=Ui.Mix(Surface,contrast,.09);
            SurfaceHover=Ui.Mix(Surface,contrast,.06);
            Border=Ui.Mix(Surface,contrast,.13);
        }
        if(Custom(accentName)){
            Accent=Readable(Brush(accentName),Surface);
            OnAccent=B(Lum(Accent)>.18?0u:0xffffffu);
            AccentHover=Ui.Mix(Accent,B(Dark?0xffffffu:0u),.12);
        }
        if (accentName is "blue" or "mint" or "purple")
        {
            Accent = accentName switch
            {
                "blue" => B(Dark ? 0x85B8FFu : 0x095CCBu),
                "mint" => B(Dark ? 0x44D9AAu : 0x047457u),
                _ => B(Dark ? 0xC0ACFFu : 0x6941B8u)
            };
            AccentHover = Ui.Mix(Accent, Dark ? B(0xFFFFFF) : B(0x000000), .12);
            OnAccent = B(Dark ? 0x101218u : 0xFFFFFFu);
        }
        app.RequestedThemeVariant = Dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var accent = ((SolidColorBrush)Accent).Color;
        app.Resources["SystemAccentColor"] = accent;
        app.Resources["SystemAccentColorLight1"] = ((SolidColorBrush)AccentHover).Color;
        app.Resources["SystemAccentColorDark1"] = accent;
        app.Resources["ToggleSwitchFillOn"] = Accent;
        app.Resources["ToggleSwitchFillOnPointerOver"] = AccentHover;
        app.Resources["ToggleSwitchKnobFillOn"] = OnAccent;
        app.Resources["ToggleSwitchKnobFillOnPointerOver"] = OnAccent;
    }
}
