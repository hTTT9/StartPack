using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using StartPack;

class Probe
{
    static int errors;
    static string folder;
    static IEnumerable<Control> Walk(Control root)
    {
        foreach(Control x in root.Controls)
        {
            if (!x.Visible) continue;
            yield return x;
            foreach (Control child in Walk(x)) yield return child;
        }
    }

    static void Shot(Form f, string name)
    {
        if (!f.Visible)
        {
            f.Opacity = 0.01;
            f.ShowInTaskbar = false;
            f.Show();
        }
        Application.DoEvents();
        Rectangle area = Screen.FromControl(f).WorkingArea;
        bool ok = area.Contains(f.Bounds);
        foreach (var panel in Walk(f).OfType<FlowLayoutPanel>().Where(x => x.AutoScroll))
        {
            panel.AutoScrollPosition = new Point(0, panel.VerticalScroll.Maximum);
            Application.DoEvents();
            if (panel.HorizontalScroll.Visible) { Console.WriteLine(name+" horizontal"); ok = false; }
        }
        if (f.AutoScroll)
        {
            f.AutoScrollPosition = new Point(0, f.VerticalScroll.Maximum);
            Application.DoEvents();
            if (f.HorizontalScroll.Visible || f.Controls.Cast<Control>().Any(x => x.Visible && x.Bottom > f.ClientSize.Height))
            { Console.WriteLine(name+" inaccessible bottom or horizontal scroll"); ok=false; }
        }
        if (f is WhatsNewForm && name == "news" && !((WhatsNewForm)f).ScrollListToEnd()) ok=false;
        if (f is MainForm)
        {
            var health=Walk(f).OfType<HealthPill>().Single();
            if (health.Needed>health.Width) { Console.WriteLine(name+" status clipped "+health.Needed+"/"+health.Width); ok=false; }
            foreach(var group in Walk(f).OfType<FlatBtn>().GroupBy(x => x.Parent))
            {
                foreach(var a in group)
                {
                    if (!a.Parent.ClientRectangle.Contains(a.Bounds) || group.Any(b => b!=a && b.Bounds.IntersectsWith(a.Bounds)))
                    { ok=false; Console.WriteLine("overlap "+a.Text+" "+a.Bounds); }
                }
            }
        }
        if(!ok) errors++;
        Console.WriteLine((ok?"OK ":"FAIL ")+name+" "+f.Bounds+" screen "+area);
        using (var b = new Bitmap(f.Width,f.Height))
        {
            f.DrawToBitmap(b,new Rectangle(Point.Empty,f.Size));
            b.Save(Path.Combine(folder,name+".png"),System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    [STAThread] static int Main(string[] args)
    {
        folder=args[0];
        using (var screen=Graphics.FromHwnd(IntPtr.Zero))
            if (Math.Abs(screen.DpiX - 96) > 0.1f)
            {
                Console.WriteLine("Run the DPI simulation on a 96 DPI desktop.");
                return 2;
            }
        Application.EnableVisualStyles();
        Core.Frozen=true;
        Theme.Apply("dark");
        var c=new Config {Items=new List<Item>(), Tray=false,NetCheck=false,Overlay=false, Theme="dark"};
        foreach (string key in new[]{"zapret","byedpi","spotify","Telegram","Discord","warp","happ"})
        {
            var it=new Item {Name=key=="byedpi"?"Обход для выбранных программ (ByeDPI)":key, Special=key=="zapret"?"":key, UpdateKind=key=="zapret"?"zapret":"",Enabled=true};
            it.Normalize(); c.Items.Add(it);
        }
        c.EnsureProfiles();
        Sections.Configure(c);
        var main=new MainForm(c,false,true,null,null);
        Shot(main,"main");
        main.Size=main.MinimumSize;
        Shot(main,"small");
        var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var update=(FlatBtn)typeof(MainForm).GetField("btnUpdate",flags).GetValue(main);
        update.Text="Обновить (10)";
        update.Fit();
        update.Visible=true;
        typeof(MainForm).GetMethod("LayoutHeader",flags).Invoke(main,null);
        Shot(main,"update");
        var method=typeof(MainForm).GetMethod("SetSearch",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        method.Invoke(main,new object[]{true});
        Shot(main,"search");
        Theme.Apply("light");
        main.ApplyTheme();
        Walk(main).OfType<CardList>().Single().Compact=true;
        Shot(main,"compact");
        method.Invoke(main,new object[]{false});
        c.Tiles=true;
        c.CardText=2; c.CardSize=2; c.Corners=2;
        Walk(main).OfType<CardList>().Single().Style(c);
        Shot(main,"tiles");
        c.Tiles=false;
        Theme.Apply("dark");
        using(var help=new HelpForm()) Shot(help,"help");
        using(var news=new WhatsNewForm("Что нового","Версия "+Core.Version,WhatsNew.Current.Items,"Понятно",null,"Все изменения на GitHub",null))
        {
            Shot(news,"news");
            news.ShowDetail(1);
            Shot(news,"detail");
        }
        using(var f=new SettingsForm(c,null,null))
            for(int i=0;i<f.TabCount;i++){f.SelectTab(i);Shot(f,"settings"+i);}
        using(var f=new ItemForm(c.Items.Last(),"Happ")) Shot(f,"edit");
        using(var f=new JournalForm(()=> "Тест")) Shot(f,"journal");
        using(var f=new InstallsForm(c)) Shot(f,"install");
        using(var f=new SetupForm()) Shot(f,"setup");
        using(var f=new OverlaySettingsForm(c,null)) Shot(f,"overlay");
        Console.WriteLine("errors="+errors);
        Console.Out.Flush();
        Environment.Exit(errors==0?0:1);
        return errors;
    }
}