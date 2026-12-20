using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace StartPack.Linux;

public sealed class PanelOptions
{
    public static string[] Names => new[] {Language.Text("Открыть Старт-пак", "Open StartPack"),Language.Text("Запустить профиль", "Launch profile"),Language.Text("Оверлей", "Overlay"),Language.Text("Проверить связь", "Check connectivity"),Language.Text("VPN и zapret", "VPN and zapret"),Language.Text("Оформление", "Appearance")};
    public static readonly string[] Icons={"⌂","▶","▣","↻","◎","⚙"};
    public bool Enabled {get;set;}
    public int[] Order {get;set;}={0,1,2,3,4,5};
    public List<int> Visible {get;set;}=new(){0,1,2};
    public List<string> Hidden {get;set;}=new();
    public int Monitor {get;set;}
    public int Anchor {get;set;}
    public int X {get;set;}
    public int Y {get;set;}
    public int Icon {get;set;}=18;
    public int Gap {get;set;}=14;
    public int Transparency {get;set;}=15;
    public string Fill {get;set;}
    public void Normalize(){
        Order=(Order??Array.Empty<int>()).Concat(Enumerable.Range(0,Names.Length)).Where(k=>k>=0&&k<Names.Length).Distinct().ToArray();
        Visible=(Visible??new()).Where(Order.Contains).Distinct().ToList();
        if(Visible.Count==0)Visible.Add(0);
        Hidden??=new();
        Anchor=Math.Clamp(Anchor,0,2); Monitor=Math.Max(0,Monitor);
        Icon=Math.Clamp(Icon,12,32);Gap=Math.Clamp(Gap,4,36);
        Transparency=Math.Clamp(Transparency,0,100);
        X=Math.Clamp(X,-16000,16000);Y=Math.Clamp(Y,-16000,16000);
    }
    public void Move(int from,int to){
        var list=Order.ToList();
        var key=list[from];list.RemoveAt(from);list.Insert(to,key);Order=list.ToArray();
    }
}

public partial class MainWindow
{
    Window panel;
    bool switching;
    internal void UpdatePanel(){
        var o=C.Panel;
        if(!o.Enabled||!IsVisible){panel?.Close();return;}
        if(panel==null){
            panel=new Window{Title=Language.Text("Старт-пак · Мини-панель", "StartPack · Mini panel"),CanResize=false,Topmost=true,ShowInTaskbar=false,
                SystemDecorations=SystemDecorations.None,Background=Brushes.Transparent,
                TransparencyLevelHint=new[]{WindowTransparencyLevel.Transparent},ShowActivated=false};
            panel.Closed+=(_,_)=>panel=null;
        }
        var w=panel;
        var ids=o.Order.Where(o.Visible.Contains).ToArray();
        int cell=Math.Max(28,o.Icon+o.Gap);
        w.Width=cell*(ids.Length+1)+28;w.Height=Math.Max(38,o.Icon+12);
        var screen=Screens.All.ElementAtOrDefault(o.Monitor-1)??Screens.Primary??Screens.All.First();
        var area=screen.WorkingArea;
        int width=(int)Math.Ceiling(w.Width*screen.Scaling), height=(int)Math.Ceiling(w.Height*screen.Scaling);
        int start=o.Anchor==1?area.X+10:o.Anchor==2?area.X+(area.Width-width)/2:area.Right-width-10;
        int bottom=area.Bottom-height-10;
        PixelPoint Clamp(int x,int y)=>new(Math.Max(area.X,Math.Min(area.Right-width,x)),Math.Max(area.Y,Math.Min(area.Bottom-height,y)));
        var row=Row(0);
        var grip=Ui.Text("⠿",16,Pal.TextDim);grip.Width=28;grip.TextAlignment=TextAlignment.Center;
        grip.Height=w.Height;grip.VerticalAlignment=VerticalAlignment.Center;grip.Padding=new Thickness(0,8,0,0);
        ToolTip.SetTip(grip,Language.Text("Потяните для перемещения", "Drag to move"));row.Children.Add(grip);
        PixelPoint? down=null;PixelPoint origin=default;
        grip.PointerPressed+=(_,a)=>{if(!a.GetCurrentPoint(grip).Properties.IsLeftButtonPressed)return;
            down=grip.PointToScreen(a.GetPosition(grip));origin=w.Position;a.Pointer.Capture(grip);};
        grip.PointerMoved+=(_,a)=>{if(down is not {} p)return;
            var at=grip.PointToScreen(a.GetPosition(grip));
            w.Position=Clamp(origin.X+at.X-p.X,origin.Y+at.Y-p.Y);};
        grip.PointerReleased+=(_,a)=>{if(down==null)return;down=null;a.Pointer.Capture(null);
            o.X=w.Position.X-start;o.Y=w.Position.Y-bottom;e.Save();};
        grip.PointerCaptureLost+=(_,_)=>down=null;
        foreach(var k in ids.Append(-1)){
            var b=Ui.Btn(k<0?"×":PanelOptions.Icons[k],Kind.Ghost,null,o.Icon);
            b.Width=cell;b.Height=w.Height;b.MinWidth=0;b.Padding=new Thickness(0);
            ToolTip.SetTip(b,k<0?Language.Text("Скрыть панель", "Hide panel"):PanelOptions.Names[k]);
            b.Click+=async (_,_)=>{
                switch(k){
                    case -1:o.Enabled=false;e.Save();UpdatePanel();break;
                    case 0:WindowState=WindowState.Normal;Activate();break;
                    case 1:await RunAll();break;
                    case 2:overlayControl.IsChecked=!C.Overlay;break;
                    case 3:await e.CheckNet();break;
                    case 4:Connections(b);break;
                    case 5:WindowState=WindowState.Normal;Activate();await Dialogs.Settings(this,e);ApplyLook();break;
                }
            };
            row.Children.Add(b);
        }
        var ink=Pal.Custom(o.Fill)?Pal.Brush(o.Fill):(SolidColorBrush)Pal.Surface;
        var bg=new SolidColorBrush(ink.Color,(100-o.Transparency)/100d);
        foreach(var b in row.Children.OfType<Button>()){
            b.Foreground=Pal.Readable(Pal.Text,Ui.Mix(Pal.Bg,ink,(100-o.Transparency)/100d));
            b.Resources["ButtonForeground"]=b.Foreground;
        }
        w.Content=new Border{Background=bg,Child=row,CornerRadius=new CornerRadius(12)};
        w.Position=Clamp(start+o.X,bottom+o.Y);
        if(!w.IsVisible)w.Show();
    }
    void Connections(Button b){
        var menu=new MenuFlyout();
        foreach(var it in C.Items.Where(i=>i.IsVpn||i.Kind=="zapret").OrderByDescending(i=>i.Kind=="zapret")){
            if(C.Panel.Hidden.Contains(it.Id))continue;
            bool up=e.IsRunning(it),connected=it.IsVpn&&Vpn.Connected(it,e.Procs);
            string title=it.Kind=="zapret"?(up?Language.Text("Остановить zapret", "Stop zapret"):e.AnyVpnConnected()?Language.Text("Перейти на zapret", "Switch to zapret"):Language.Text("Запустить zapret", "Start zapret")):
                (it.Kind=="happ"?Language.Text("Открыть ", "Open "):connected?Language.Text("Отключить ", "Disconnect "):Language.Text("Подключить ", "Connect "))+it.Name;
            Option(menu,title,async ()=>{
                if(switching||it.Busy)return;
                switching=true;
                try{
                    if(!Catalog.Exists(it)){await Ui.Info(this,it.Name,Language.Text("Установите программу на её карточке.", "Install the app from its card."));return;}
                    if(it.Kind=="zapret"){
                        if(e.IsRunning(it)){await e.StopOne(it);return;}
                        if(Vpn.HappConnected(e.Procs)){await Ui.Info(this,Language.Text("Happ подключён", "Happ is connected"),Language.Text("Отключите VPN в окне Happ и повторите запуск zapret.", "Disconnect the VPN in Happ and try starting zapret again."));return;}
                        var warp=C.Items.FirstOrDefault(i=>i.Kind=="warp"&&Vpn.Connected(i,e.Procs));
                        if(warp!=null){
                            if(!await Ui.Ask(this,Language.Text("Перейти на zapret?", "Switch to zapret?"),Language.Text("Соединение WARP будет прервано.", "WARP will disconnect."),Language.Text("Отключить WARP", "Disconnect WARP")))return;
                            await e.Disconnect(warp,false);
                            if(e.AnyVpnConnected())return;
                        }
                        try{await e.StartZapret(it);}
                        finally{if(warp!=null&&!e.IsRunning(it))await e.Connect(warp);}
                    }
                    else if(it.Kind=="happ"||!up)await e.RunOne(it,false);
                    else if(connected)await e.Disconnect(it);else await e.Connect(it);
                }catch(Exception ex){Say(ex.Message);}finally{switching=false;}
            });
        }
        Option(menu,Language.Text("Настроить список…", "Edit list…"),async()=>{await Dialogs.PanelSettings(this,e);UpdatePanel();});
        menu.ShowAt(b);
    }
}