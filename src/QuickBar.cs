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
        internal void PreviewPanel(Config draft)
        {
            if(quickBar!=null){quickBar.Dispose();quickBar=null;}
            if(draft==null){ApplyQuickPanel();return;}
            if(draft.QuickButtons==0)return;
            quickBar=new QuickBar(draft,Enumerable.Repeat<Action>(delegate{},QuickBar.Labels.Length).ToArray(),delegate{});
            quickBar.Enabled=false;
            quickBar.Show();
        }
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
                quickBar.MovedByUser=SaveCfg;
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
        public static int[] Order(Config c)
        {
            return (c.QuickOrder??new int[0]).Concat(Enumerable.Range(0,Labels.Length))
                .Where(i=>i>=0 && i<Labels.Length).Distinct().ToArray();
        }
        public static void MoveSlot(int[] list,int from,int to)
        {
            int value=list[from];
            if(from<to)Array.Copy(list,from+1,list,from,to-from);
            if(from>to)Array.Copy(list,to,list,to+1,from-to);
            list[to]=value;
        }
        readonly Config cfg;
        readonly string layout;
        readonly Action[] actions;
        readonly int[] keys;
        readonly ToolTip tips=new ToolTip();
        readonly Timer timer=new Timer {Interval=750};
        readonly int cell,icon;
        int hover=-1,pressed=-1;
        Point down,origin;
        bool dragging,reorder;
        int dragIndex;
        public Action MovedByUser;
        static string LayoutKey(Config c) {
            return string.Join("|",c.QuickDock,Mask(c),string.Join(",",Order(c)),c.QuickScreen,c.QuickAnchor,c.QuickIcon,c.QuickGap,c.QuickTransparency,c.QuickColor);
        }
        public bool Matches(Config c){return LayoutKey(c)==layout;}
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams {
            get {var cp=base.CreateParams;cp.ExStyle|=0x80000|0x80;return cp;}
        }
        public QuickBar(Config c,Action[] handlers,Action hide)
        {
            cfg=c;layout=LayoutKey(c);
            actions=handlers.Concat(new[]{hide}).ToArray();
            keys=Order(c).Where(i=>(Mask(c)&(1<<i))!=0).Concat(new[]{Labels.Length}).ToArray();
            FormBorderStyle=FormBorderStyle.None;
            ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;
            Text="Мини-панель Старт-пака";
            float scale;
            using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=g.DpiX/96f;
            icon=c.QuickIcon==0?(int)(16*scale):Math.Max(12,Math.Min(32,c.QuickIcon));
            cell=Math.Max(24,icon+(c.QuickGap==0?(int)(16*scale):Math.Max(4,Math.Min(36,c.QuickGap))));
            ClientSize=new Size(cell*keys.Length,Math.Max(32,icon+10));
            Cursor=Cursors.Hand;
            Location=Target();
            timer.Tick+=delegate {if(pressed<0)Place();};
        }
        protected override void OnShown(EventArgs e){base.OnShown(e);Recolor();timer.Start();}
        protected override void OnMouseDown(MouseEventArgs e){
            base.OnMouseDown(e);
            if(e.Button!=MouseButtons.Left)return;
            pressed=e.X/cell;dragIndex=pressed;reorder=pressed<keys.Length-1 && (ModifierKeys&Keys.Control)!=0;origin=Location;down=PointToScreen(e.Location);dragging=false;Capture=true;
        }
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);
            if(pressed>=0 && e.Button==MouseButtons.None)pressed=-1;
            if(pressed>=0){
                Point p=PointToScreen(e.Location);
                int dx=p.X-down.X,dy=p.Y-down.Y;
                if(!dragging && Math.Abs(dx)+Math.Abs(dy)<5)return;
                dragging=true;
                if(reorder){
                    int nextSlot=Clamp(e.X/cell,0,keys.Length-2);
                    if(nextSlot!=dragIndex){
                        MoveSlot(keys,dragIndex,nextSlot);
                        hover=dragIndex=nextSlot;
                        Recolor();
                    }
                    return;
                }
                var area=MonitorArea().WorkingArea;
                cfg.QuickX=origin.X+dx-AnchorX(area);
                if(!cfg.QuickDock)cfg.QuickY=origin.Y+dy-(area.Bottom-Height-10);
                Location=Target();
                cfg.QuickX=Left-AnchorX(area);
                if(!cfg.QuickDock)cfg.QuickY=Top-(area.Bottom-Height-10);
                return;
            }
            int next=Math.Min(keys.Length-1,Math.Max(0,e.X/cell));
            if(next==hover)return;
            hover=next;
            int k=keys[next];
            tips.SetToolTip(this,(k==Labels.Length?"Отключить мини-панель":Labels[k])+" · Потяните для перемещения, с Ctrl — для перестановки");
            Recolor();
        }
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=-1;Recolor();}
        protected override void OnMouseUp(MouseEventArgs e){
            base.OnMouseUp(e);
            if(e.Button!=MouseButtons.Left || pressed<0)return;
            int index=pressed;pressed=-1;Capture=false;
            if(dragging){
                if(reorder){
                    var order=Order(cfg);
                    int n=0;
                    for(int i=0;i<order.Length;i++)if((Mask(cfg)&(1<<order[i]))!=0)order[i]=keys[n++];
                    cfg.QuickOrder=order;
                }
                if(MovedByUser!=null)MovedByUser();
                return;
            }
            if(ClientRectangle.Contains(e.Location)&&index==e.X/cell)actions[keys[index]]();
        }
        Screen MonitorArea(){return Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==cfg.QuickScreen)??Screen.PrimaryScreen;}
        int AnchorX(Rectangle a){return cfg.QuickAnchor==1?a.Left+12:cfg.QuickAnchor==2?a.Left+(a.Width-Width)/2:a.Right-Width-12;}
        [StructLayout(LayoutKind.Sequential)]
        struct Rect { public int Left,Top,Right,Bottom; public Rectangle Bounds {get{return Rectangle.FromLTRB(Left,Top,Right,Bottom);}} }
        [DllImport("user32.dll")] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out Rect bounds);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point pt);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,int flag);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr order,int x,int y,int w,int height,uint flags);
        static int Clamp(int x,int min,int max){return Math.Max(min,Math.Min(x,max));}
        IntPtr shell;
        Point Target(){
            var screen=MonitorArea();
            var a=screen.WorkingArea;
            int x=AnchorX(a)+Clamp(cfg.QuickX,-32000,32000);
            int y=Clamp(cfg.QuickY,-32000,32000);
            var fallback=new Point(Clamp(x,a.Left,a.Right-Width),Clamp(a.Bottom-Height-10+(cfg.QuickDock?0:y),a.Top,a.Bottom-Height));
            shell=IntPtr.Zero;
            if(!cfg.QuickDock)return fallback;
            Rect r;
            while((shell=FindWindowEx(IntPtr.Zero,shell,screen.Primary?"Shell_TrayWnd":"Shell_SecondaryTrayWnd",null))!=IntPtr.Zero){
                if(!GetWindowRect(shell,out r)||!screen.Bounds.Contains(r.Bounds)||r.Bounds.Height<Height||r.Bounds.Height>150)continue;
                var bar=r.Bounds;
                int left=bar.Left+6,right=bar.Right-(screen.Primary?6:bar.Height*3);
                var blocked=new System.Collections.Generic.List<Rectangle>();
                foreach(string cls in new[]{"Start","ReBarWindow32","WorkerW","TrayNotifyWnd","TrayDummySearchControl"}){
                    var child=FindWindowEx(shell,IntPtr.Zero,cls,null);
                    if(child==IntPtr.Zero || !GetWindowRect(child,out r) || r.Bounds.Width<=0)continue;
                    blocked.Add(Rectangle.Inflate(r.Bounds,12,0));
                    // Windows 11 may exclude the search box and task view from ReBarWindow32.
                    if(cls=="Start" && r.Left-bar.Left>bar.Height*2){
                        blocked.Add(new Rectangle(bar.Left,bar.Top,bar.Height*4,bar.Height));
                        blocked.Add(Rectangle.FromLTRB(r.Left-16,bar.Top,bar.Right-(r.Left-bar.Left)+16,bar.Bottom));
                    }
                }
                IntPtr hub=IntPtr.Zero;
                while((hub=FindWindowEx(IntPtr.Zero,hub,"BatteryHub.Taskbar.Strip",null))!=IntPtr.Zero)
                    if(IsWindowVisible(hub)&&GetWindowRect(hub,out r))blocked.Add(Rectangle.Inflate(r.Bounds,8,0));
                int best=int.MaxValue;
                Point result=fallback;
                int top=Clamp(bar.Top+(bar.Height-Height)/2+y,bar.Top,bar.Bottom-Height);
                foreach(var obstacle in blocked.Where(b=>b.IntersectsWith(bar)).OrderBy(b=>b.Left)
                    .Concat(new[]{new Rectangle(right,bar.Top,1,1)})){
                    int end=Math.Min(right,obstacle.Left);
                    if(end-left>=Width){
                        int candidate=Clamp(x,left,end-Width);
                        if(Math.Abs(candidate-x)<best){best=Math.Abs(candidate-x);result=new Point(candidate,top);}
                    }
                    left=Math.Max(left,obstacle.Right);
                }
                return result;
            }
            return fallback;
        }
        void Place(){
            var pos=Target();
            Rect fg;
            var front=GetForegroundWindow();
            var screen=MonitorArea();
            if(cfg.QuickDock && front!=Handle && front!=shell && front!=FindWindowEx(IntPtr.Zero,IntPtr.Zero,"Progman",null)
                && front!=FindWindowEx(IntPtr.Zero,IntPtr.Zero,"WorkerW",null)
                && GetWindowRect(front,out fg)&&fg.Bounds.Contains(screen.Bounds)&&screen.Bounds!=screen.WorkingArea){
                if(Visible)Hide();return;
            }
            if(!Visible)Show();
            if(Location!=pos)Location=pos;
            if(shell!=IntPtr.Zero && GetAncestor(WindowFromPoint(new Point(Left+Width/2,Top+Height/2)),2)==shell)
                SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x13);
        }
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dst,ref Point pos,ref Size size,IntPtr src,ref Point zero,int key,ref int blend,int flags);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        public void Recolor(){
            if(!IsHandleCreated||IsDisposed)return;
            var t=Theme.Current;
            var bg=cfg.QuickColor==0?t.Surface:Color.FromArgb(cfg.QuickColor);
            int alpha=Math.Max(1,255-Clamp(cfg.QuickTransparency,0,100)*255/100);
            bool dark=bg.GetBrightness()<.55f;
            using(var bmp=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb)){
                using(var g=Graphics.FromImage(bmp))
                using(var font=new Font("Segoe MDL2 Assets",icon,GraphicsUnit.Pixel))
                using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap}){
                    g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    // Keep the entire button clickable even when the background is invisible.
                    g.Clear(Color.FromArgb(1,0,0,0));
                    using(var path=Gfx.Round(ClientRectangle,Height*.3f))
                    using(var fill=new SolidBrush(Color.FromArgb(alpha,bg)))g.FillPath(fill,path);
                    for(int i=0;i<keys.Length;i++){
                        int k=keys[i];
                        var box=new Rectangle(i*cell,0,cell,Height);
                        Color ink=dark?Color.White:Color.FromArgb(24,30,40);
                        if(k==1 && Math.Abs(t.Accent.GetBrightness()-bg.GetBrightness())>.32f)ink=t.Accent;
                        if(i==hover)using(var b=new SolidBrush(Color.FromArgb(65,ink)))g.FillEllipse(b,box.X+(cell-Height+4)/2,2,Height-4,Height-4);
                        string glyph=k==Labels.Length?"\uE711":Symbols[k];
                        if(alpha<180){
                            ink=Color.White;
                            using(var pen=new SolidBrush(Color.FromArgb(200,0,0,0)))
                                foreach(var p in new[]{new Point(1,0),new Point(-1,0),new Point(0,1),new Point(0,-1)}){
                                    var copy=box;copy.Offset(p);g.DrawString(glyph,font,pen,copy,format);
                                }
                        }
                        using(var brush=new SolidBrush(ink))g.DrawString(glyph,font,brush,box,format);
                    }
                }
                var dc=CreateCompatibleDC(IntPtr.Zero);
                var handle=bmp.GetHbitmap(Color.FromArgb(0));
                var old=SelectObject(dc,handle);
                try {
                    var pt=Location;var size=Size;var zero=Point.Empty;int blend=0x01ff0000;
                    UpdateLayeredWindow(Handle,IntPtr.Zero,ref pt,ref size,dc,ref zero,0,ref blend,2);
                } finally { SelectObject(dc,old);DeleteObject(handle);DeleteDC(dc); }
            }
        }
        protected override void Dispose(bool disposing){
            if(disposing){timer.Dispose();tips.Dispose();}
            base.Dispose(disposing);
        }
    }
}
