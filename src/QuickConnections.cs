using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace StartPack
{
    sealed class ConnectionOptions : ThemedForm
    {
        public string[] HiddenIds;
        public static IEnumerable<Item> Sources(Config cfg)
        {
            return cfg.Items.Where(i=>i.UpdateKind=="zapret" || VpnCtl.IsVpn(i)).OrderByDescending(i=>i.UpdateKind=="zapret");
        }
        public ConnectionOptions(Config cfg,string[] hidden)
        {
            Text="VPN и zapret";
            StartPosition=FormStartPosition.CenterParent;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=MinimizeBox=false;
            var excluded=new HashSet<string>(hidden??new string[0]);
            var sources=Sources(cfg).ToList();
            int h=Math.Max(80,Math.Min(290,38*sources.Count));
            ClientSize=new Size(S(395),S(h+160));
            Controls.Add(new Label{Text="Показывать в меню мини-панели",Font=Fonts.Semi(11),
                Bounds=new Rectangle(S(20),S(18),S(356),S(27))});
            Controls.Add(new Label{Text="Карточки и подключения останутся без изменений.",ForeColor=Theme.Current.TextDim,
                Bounds=new Rectangle(S(20),S(49),S(357),S(42))});
            var list=new Panel{AutoScroll=true,Bounds=new Rectangle(S(19),S(89),S(360),S(h))};
            Controls.Add(list);
            foreach(var source in sources){
                var it=source;
                var box=new CheckBox{Checked=!excluded.Contains(it.Id),Text=it.Name,AutoEllipsis=true,
                    Bounds=new Rectangle(0,S(list.Controls.Count*38),S(330),S(34))};
                box.CheckedChanged+=delegate{if(box.Checked)excluded.Remove(it.Id);else excluded.Add(it.Id);};
                list.Controls.Add(box);
            }
            var ok=new FlatBtn("Готово",BtnKind.Primary,null){DialogResult=DialogResult.OK};
            var cancel=new FlatBtn("Отмена",BtnKind.Secondary,null){DialogResult=DialogResult.Cancel};
            ok.Fit();cancel.Fit();ok.Location=new Point(ClientSize.Width-S(20)-ok.Width,S(h+103));
            cancel.Location=new Point(ok.Left-cancel.Width-S(10),ok.Top);
            Controls.Add(ok);Controls.Add(cancel);CancelButton=cancel;AcceptButton=ok;
            ok.Click+=delegate{HiddenIds=excluded.ToArray();};
        }
    }

    public partial class MainForm
    {
        bool quickSwitching;
        void ShowQuickConnections()
        {
            if(quickSwitching)return;
            var menu=Menus.New();
            var hidden=new HashSet<string>(cfg.QuickHidden??new string[0]);
            foreach(var item in ConnectionOptions.Sources(cfg).Where(i=>!hidden.Contains(i.Id))){
                var v=item;
                if(v.UpdateKind=="zapret"){
                    bool up=Core.ZapretRunning();
                    string text=up?"Остановить zapret":AnyVpnConnected()?"Отключить VPN и запустить zapret":"Запустить zapret";
                    Menus.Add(menu.Items,text,Glyph.Shield,async delegate {
                        if(v.Busy || quickSwitching || up!=Core.ZapretRunning())return;
                        ShowFromTray();
                        if(up)await ZapretStop(v);else await QuickZapret(v);
                    }).Enabled=!v.Busy;
                }else{
                    bool active=VpnCtl.IsConnected(v,vpn);
                    Menus.Add(menu.Items,(active?"Отключить ":"Подключить ")+v.Name,active?Glyph.Unlink:Glyph.Link,
                        async delegate { ShowFromTray(); if (!v.Busy && !quickSwitching) await OnChip(v,active?"disconnect":"connect"); }).Enabled=!v.Busy;
                }
            }
            if(menu.Items.Count>0)menu.Items.Add(new ToolStripSeparator());
            Menus.Add(menu.Items,"Настроить список…",Glyph.Settings,delegate {
                using(var f=new ConnectionOptions(cfg,cfg.QuickHidden))
                    if(f.ShowDialog(this)==DialogResult.OK){cfg.QuickHidden=f.HiddenIds;SaveCfg();}
            });
            menu.Closed+=delegate { BeginInvoke(new Action(menu.Dispose)); };
            menu.Show(Cursor.Position);
        }

        async Task QuickZapret(Item z)
        {
            if(quickSwitching || z.Busy || runningAll)return;
            quickSwitching=true;
            var paused=new List<Item>();
            try{
                try { await SwitchToZapret(z,paused); }
                catch(Exception e){Status("Не удалось переключиться. "+e.Message);}
                if(paused.Count>0 && !Core.ZapretRunning())await ResumeVpns(paused);
            }catch(Exception e){Status("Проверьте VPN. "+e.Message);}
            finally{quickSwitching=false;}
        }

        async Task SwitchToZapret(Item z,List<Item> paused)
        {
                if(!Core.PathExists(z.Path)){Status("Проверьте путь к стратегии zapret.");return;}
                var clients=cfg.Items.Where(VpnCtl.IsVpn).ToList();
                var connected=new List<Item>();
                foreach(var v in clients){
                    if(v.Busy){Status("Дождитесь завершения операции VPN.");return;}
                    if(Core.IsRunning(v,Core.RunningNames()) && await ConnectedNow(v))connected.Add(v);
                }
                if(connected.Count>0 && !Ask("Переключиться на zapret?",
                    "Будут отключены: "+string.Join(", ",connected.Select(v=>v.Name))+". Соединение прервётся. Если zapret не запустится, попробуем вернуть VPN.",
                    "Переключиться","Отмена"))return;
                foreach(var v in connected){
                    await VpnDisconnect(v,false);
                    if(await ConnectedNow(v)){Status("Не удалось отключить "+v.Name+". Запуск отменён.");return;}
                    paused.Add(v);
                }
                foreach(var v in clients)
                    if(Core.IsRunning(v,Core.RunningNames()) && await ConnectedNow(v)){Status("VPN снова подключён. Запуск отменён.");return;}
                if(!Core.ZapretRunning())await RunOne(z,false);
                if(Core.ZapretRunning()){zapretPausedForVpn=false;Status("zapret запущен.");}
        }
    }
}
