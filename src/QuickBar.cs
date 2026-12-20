using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace StartPack
{
    public partial class MainForm
    {
        QuickBar quickBar;
        void ApplyQuickPanel()
        {
            if (quickBar != null && (!cfg.QuickPanel || quickBar.IsDisposed || !quickBar.Matches(cfg)))
            {
                quickBar.Dispose();
                quickBar = null;
            }
            if (!cfg.QuickPanel) return;
            if (quickBar == null)
            {
                quickBar = new QuickBar(cfg, new Action[] {
                    ShowFromTray, RunAll, ToggleOverlay,
                    async delegate { ShowFromTray(); await CheckNet(true); },
                    async delegate {
                        ShowFromTray();
                        var it = cfg.Items.FirstOrDefault(x => x.Special == "spotify" && HostsFix.Valid(x.HostsFixDir));
                        if (it == null) { Status("Добавьте Spotify и установите фикс на его карточке."); return; }
                        if (!it.Busy && it.HostsState != "checking" && it.HostsState != "fixing") await CheckHosts(it,true);
                    },
                    delegate {
                        var menu = Menus.New();
                        foreach (var item in cfg.Items.Where(VpnCtl.IsVpn))
                        {
                            var v=item;
                            bool active=VpnCtl.IsConnected(v,vpn);
                            Menus.Add(menu.Items,(active?"Отключить ":"Подключить ")+v.Name,Glyph.Link,
                                async delegate { ShowFromTray(); if (!v.Busy) await OnChip(v,active?"disconnect":"connect"); });
                        }
                        if(menu.Items.Count==0) { menu.Dispose(); ShowFromTray(); Status("Добавьте VPN в список программ."); return; }
                        menu.Closed+=delegate { BeginInvoke(new Action(menu.Dispose)); };
                        menu.Show(Cursor.Position);
                    },
                    delegate { ShowFromTray(); OpenSettings(true); }
                }, delegate {
                    cfg.QuickPanel = false;
                    SaveCfg();
                    ApplyQuickPanel();
                });
                quickBar.Show();
            }
            quickBar.Recolor();
        }
    }

    sealed class QuickBar : Form
    {
        public static readonly string[] Labels={"Открыть Старт-пак","Запустить всё по профилю","Показать или скрыть оверлей",
            "Проверить связь","Проверить hosts Spotify","Управление VPN","Открыть оформление"};
        static readonly string[] Symbols={"\uE80F",Glyph.Play,"\uE7F4",Glyph.Globe,Glyph.Search,Glyph.Shield,Glyph.Settings};
        public static int Mask(Config cfg)
        {
            int bits=cfg.QuickButtons & ((1<<Labels.Length)-1);
            return bits==0?7:bits;
        }
        readonly int bits;
        readonly bool docked;
        readonly ToolTip tips = new ToolTip();
        readonly Timer timer = new Timer { Interval=600 };
        readonly int unit;
        public bool Matches(Config cfg) { return cfg.QuickDock==docked && Mask(cfg)==bits; }
        protected override bool ShowWithoutActivation { get { return true; } }
        public QuickBar(Config cfg,Action[] actions,Action hide)
        {
            bits=Mask(cfg);
            docked=cfg.QuickDock;
            FormBorderStyle=FormBorderStyle.None;
            ShowInTaskbar=false;
            TopMost=true;
            StartPosition=FormStartPosition.Manual;
            Text="Мини-панель Старт-пака";
            using(var g=CreateGraphics()) unit=(int)Math.Round(36*g.DpiX/96);
            int x=0;
            if(!docked)
            {
                var grip=new Label {Text="⠿",TextAlign=ContentAlignment.MiddleCenter,Cursor=Cursors.SizeAll,Bounds=new Rectangle(0,0,unit/2,unit)};
                Controls.Add(grip);
                tips.SetToolTip(grip,"Перетащите панель");
                Point offset=Point.Empty;
                grip.MouseDown+=delegate(object sender,MouseEventArgs e){offset=e.Location;};
                grip.MouseMove+=delegate(object sender,MouseEventArgs e){
                    if(e.Button!=MouseButtons.Left)return;
                    var pos=Cursor.Position;
                    var bounds=Screen.FromPoint(pos).WorkingArea;
                    Location=new Point(Math.Max(bounds.Left,Math.Min(bounds.Right-Width,pos.X-offset.X)),
                        Math.Max(bounds.Top,Math.Min(bounds.Bottom-Height,pos.Y-offset.Y)));
                };
                x+=unit/2;
            }
            for(int i=0;i<Labels.Length;i++)
                if((bits&(1<<i))!=0) { AddButton(x,unit,Symbols[i],Labels[i],actions[i]); x+=unit; }
            AddButton(x,unit*2/3,"\uE711","Отключить мини-панель",hide);
            ClientSize=new Size(x+unit*2/3,unit);
            using(var shape=Gfx.Round(ClientRectangle,unit*.29f)) Region=new Region(shape);
            Recolor();
            Place();
            if(docked) { timer.Tick+=delegate { Place(); }; timer.Start(); }
        }
        void AddButton(int x,int width,string symbol,string label,Action action)
        {
            var b=new Button {FlatStyle=FlatStyle.Flat, Cursor=Cursors.Hand, AccessibleName=label,
                Text=symbol,Font=new Font("Segoe MDL2 Assets",width==unit?11:8),UseVisualStyleBackColor=false,
                Bounds=new Rectangle(x,0,width,unit)};
            b.FlatAppearance.BorderSize=0;
            b.Click+=delegate {action();};
            tips.SetToolTip(b,label);
            Controls.Add(b);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Rect { public int Left,Top,Right,Bottom; }
        [DllImport("user32.dll")] static extern IntPtr FindWindow(string cls,string title);
        [DllImport("user32.dll")] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out Rect bounds);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point pt);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,int flag);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr order,int x,int y,int w,int height,uint flags);

        void Place()
        {
            var area=Screen.PrimaryScreen.WorkingArea;
            var target=new Point(area.Right-Width-10,area.Bottom-Height-10);
            if(docked)
            {
                var shell=FindWindow("Shell_TrayWnd",null);
                Rect bar,tray,apps,fg;
                var screen=Screen.PrimaryScreen.Bounds;
                var front=GetForegroundWindow();
                if(front!=shell && front!=Handle && front!=FindWindow("Progman",null) &&
                    front!=FindWindow("WorkerW",null) && GetWindowRect(front,out fg) && fg.Left<=screen.Left && fg.Top<=screen.Top &&
                    fg.Right>=screen.Right && fg.Bottom>=screen.Bottom && fg.Bottom>area.Bottom)
                {
                    if(Visible) Hide();
                    return;
                }
                if(shell!=IntPtr.Zero && GetWindowRect(shell,out bar) && bar.Bottom-bar.Top>=Height &&
                    bar.Bottom-bar.Top<unit*3 && bar.Bottom<=screen.Bottom && bar.Top>=screen.Top &&
                    GetWindowRect(FindWindowEx(shell,IntPtr.Zero,"TrayNotifyWnd",null),out tray) &&
                    GetWindowRect(FindWindowEx(shell,IntPtr.Zero,"ReBarWindow32",null),out apps))
                {
                    int x=tray.Left-Width-unit/2, y=(bar.Top+bar.Bottom-Height)/2;
                    bool free=x>=apps.Right+unit/2 && x>=bar.Left;
                    for(int i=1;free && i<Width;i+=6)
                    {
                        var root=GetAncestor(WindowFromPoint(new Point(x+i,y+Height/2)),2);
                        free=root==shell || root==Handle;
                    }
                    if(free) target=new Point(x,y);
                }
                if(!Visible && timer.Enabled) Show();
            }
            if(Location!=target) Location=target;
            if(docked && Visible && !ContainsFocus && Bounds.IntersectsWith(new Rectangle(area.Left,area.Bottom,area.Width,unit*3)))
            {
                var top=GetAncestor(WindowFromPoint(new Point(Left+Width/2,Top+Height/2)),2);
                if(top==FindWindow("Shell_TrayWnd",null)) SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x13);
            }
        }
        public void Recolor()
        {
            var t=Theme.Current;
            BackColor=t.Surface;
            foreach(Control c in Controls)
            {
                c.ForeColor=c.Text==Glyph.Play?t.Accent:t.TextDim;
                var b=c as Button;
                if(b!=null)b.FlatAppearance.MouseOverBackColor=t.SurfaceHover;
            }
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) {timer.Dispose();tips.Dispose();}
            base.Dispose(disposing);
        }
    }
}
