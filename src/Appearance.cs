using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace StartPack
{
    public partial class SettingsForm
    {
        void BuildAppearance(TableLayoutPanel page)
        {
            var preview = new CardList { Width=S(542), Height=S(86), Margin=new Padding(0,S(8),0,S(8)) };
            preview.Items.Add(new Item { Name="Моя программа" });
            preview.Describe = x => new CardInfo { Status="Работает", Action="Закрыть", Running=true, Dot=Theme.Current.Green };
            var sample=IconLoader.App(S(48)); preview.IconOf = x => sample; preview.Disposed+=delegate { if(sample!=null) sample.Dispose(); };
            var refresh = new List<Action>();
            Action update = delegate {
                Theme.BackgroundRgb=cfg.BackgroundRgb; Theme.AccentRgb=cfg.AccentRgb;
                Theme.Motion=!cfg.ReduceMotion;
                Theme.Apply(cfg.Theme);
                Restyle(this);
                preview.Style(cfg);
                foreach(var f in refresh) f();
                Changed();
                try { Core.Save(cfg); } catch(Exception ex) { Dlg.Info(this,"Не удалось сохранить",ex.Message); }
            };
            Action<string,string[],Func<int>,Action<int>> row = (title,names,read,write) => {
                var line=new FlowLayoutPanel { AccessibleName=title, AutoSize=true, WrapContents=false, Margin=new Padding(0,0,0,S(14)) };
                var label=Lbl(title,"");
                label.AutoSize=false; label.Size=new Size(S(116),S(32)); label.TextAlign=ContentAlignment.MiddleLeft;
                line.Controls.Add(label);
                for(int i=0;i<names.Length;i++)
                {
                    int k=i;
                    var btn=new FlatBtn(names[i], BtnKind.Secondary,null){Compact=true, Margin=new Padding(0,0,S(5),0)};
                    btn.Fit();
                    btn.Width=S(title=="Мини-панель" ? (i==0?65:i==1?104:138) : names.Length==2?208:137);
                    btn.Click+=delegate { write(k); update(); };
                    Action mark=delegate { btn.Kind=read()==k?BtnKind.Primary:BtnKind.Secondary; btn.Invalidate(); };
                    refresh.Add(mark);mark();
                    line.Controls.Add(btn);
                }
                page.Controls.Add(line);
            };
            row("Режим",new[]{"Список","Компактный","Плитки"},()=>cfg.Tiles?2:cfg.Compact?1:0,i=>{cfg.Tiles=i==2;cfg.Compact=i==1;});
            row("Карточки",new[]{"Обычные","Выше","Высокие"},()=>cfg.CardSize,i=>cfg.CardSize=i);
            row("Текст",new[]{"Обычный","Крупнее","Крупный"},()=>cfg.CardText,i=>cfg.CardText=i);
            row("Углы",new[]{"Обычные","Прямые","Круглые"},()=>cfg.Corners,i=>cfg.Corners=i);
            row("Анимации",new[]{"Вкл","Выкл"},()=>cfg.ReduceMotion?1:0,i=>cfg.ReduceMotion=i==1);
            var palette=new FlowLayoutPanel {AutoSize=true,WrapContents=false,Margin=new Padding(0)};
            var caption=Lbl("Акцент","");caption.AutoSize=false;caption.Size=new Size(S(116),S(32));caption.TextAlign=ContentAlignment.MiddleLeft;
            palette.Controls.Add(caption);
            foreach(int rgb in new[]{0x36D6A0,0x459AFF,0xAD83FF,0xF6BD60,0xFF81AF})
            {
                Color color=Color.FromArgb(rgb | unchecked((int)0xff000000));
                var swatch=new Button {Size=new Size(S(42),S(31)),FlatStyle=FlatStyle.Flat,BackColor=color,UseVisualStyleBackColor=false,Margin=new Padding(0,0,S(8),0),AccessibleName=color.Name};
                swatch.FlatAppearance.BorderSize=0;
                swatch.Click+=delegate {cfg.AccentRgb=color.ToArgb();update();};
                palette.Controls.Add(swatch);
            }
            var pick=new FlatBtn("Свой цвет…",BtnKind.Secondary,null){Compact=true};pick.Fit(); pick.Width=S(171);pick.Margin=new Padding(0);
            pick.Click+=delegate {using(var d=new ColorDialog{Color=Theme.Current.Accent,FullOpen=true})
                if(d.ShowDialog(this)==DialogResult.OK){cfg.AccentRgb=d.Color.ToArgb();update();}};
            palette.Controls.Add(pick);
            page.Controls.Add(palette);
            var backgrounds = new FlowLayoutPanel {AutoSize=true, WrapContents=false, Margin=new Padding(0,S(12),0,S(14))};
            var bgLabel=Lbl("Фон","");
            bgLabel.AutoSize=false; bgLabel.Size=new Size(S(116),S(32)); bgLabel.TextAlign=ContentAlignment.MiddleLeft;
            backgrounds.Controls.Add(bgLabel);
            foreach(int rgb in new[]{0x243349,0x203D36,0x392C50,0x47372D,0x472B39})
            {
                Color color=Color.FromArgb(rgb | unchecked((int)0xff000000));
                var swatch=new Button {Size=new Size(S(42),S(31)),FlatStyle=FlatStyle.Flat,BackColor=color,UseVisualStyleBackColor=false,Margin=new Padding(0,0,S(8),0),AccessibleName="Фон "+color.Name};
                swatch.FlatAppearance.BorderSize=0;
                swatch.Click+=delegate {cfg.BackgroundRgb=color.ToArgb();update();};
                backgrounds.Controls.Add(swatch);
            }
            var custom=new FlatBtn("Свой цвет…",BtnKind.Secondary,null){Compact=true};custom.Fit();custom.Width=S(98);custom.Margin=new Padding(0,0,S(6),0);
            custom.Click+=delegate {using(var d=new ColorDialog{Color=Theme.Current.Bg,FullOpen=true})
                if(d.ShowDialog(this)==DialogResult.OK){cfg.BackgroundRgb=d.Color.ToArgb();update();}};
            backgrounds.Controls.Add(custom);
            var clear=new FlatBtn("Сброс",BtnKind.Secondary,null){Compact=true};clear.Fit();clear.Width=S(67);clear.Margin=new Padding(0);
            clear.Click+=delegate {cfg.BackgroundRgb=0;update();};
            backgrounds.Controls.Add(clear);
            page.Controls.Add(backgrounds);
            var states=new FlowLayoutPanel {AutoSize=true,WrapContents=false,Margin=new Padding(0,0,0,S(14))};
            var labelStates=Lbl("Статусы","");
            labelStates.AutoSize=false;labelStates.Size=new Size(S(116),S(32));labelStates.TextAlign=ContentAlignment.MiddleLeft;
            states.Controls.Add(labelStates);
            bool sampleRunning=true;
            foreach(bool on in new[]{true,false}){
                bool active=on;
                var chip=new Button{FlatStyle=FlatStyle.Flat,UseVisualStyleBackColor=false,Size=new Size(S(31),S(31)),
                    Margin=new Padding(0,0,S(4),0),AccessibleName=active?"Цвет запущенных":"Цвет остановленных"};
                chip.FlatAppearance.BorderSize=0;
                var name=new FlatBtn(active?"Запущены":"Остановлены",BtnKind.Secondary,null){Compact=true};
                name.Fit();name.Width=S(134);name.Margin=new Padding(0,0,S(8),0);
                Action repaint=delegate{
                    int rgb=active?cfg.RunningRgb:cfg.StoppedRgb;
                    chip.BackColor=rgb==0?(active?Theme.Current.Green:Theme.Current.TextDim):Color.FromArgb(rgb);
                };
                refresh.Add(repaint);repaint();
                EventHandler pickState=delegate{
                    using(var dialog=new ColorDialog{FullOpen=true,Color=chip.BackColor})
                        if(dialog.ShowDialog(this)==DialogResult.OK){
                            if(active)cfg.RunningRgb=dialog.Color.ToArgb();else cfg.StoppedRgb=dialog.Color.ToArgb();
                            sampleRunning=active;update();
                        }
                };
                chip.Click+=pickState;name.Click+=pickState;states.Controls.Add(chip);states.Controls.Add(name);
            }
            var resetStates=new FlatBtn("Сброс",BtnKind.Secondary,null){Compact=true,Margin=Padding.Empty};
            resetStates.Fit();resetStates.Width=S(67);
            resetStates.Click+=delegate{cfg.RunningRgb=cfg.StoppedRgb=0;update();};
            states.Controls.Add(resetStates);page.Controls.Add(states);
            preview.Describe=x=>new CardInfo{Status=sampleRunning?"Работает":"Не запущена",Action=sampleRunning?"Закрыть":"Запустить",
                Running=sampleRunning,Dot=sampleRunning?Theme.Current.Green:Theme.Current.TextDim};
            row("Мини-панель",new[]{"Выкл","Плавающая","На панели задач"},
                ()=>!cfg.QuickPanel?0:cfg.QuickDock?2:1,i=>{cfg.QuickPanel=i!=0; cfg.QuickDock=i==2;});
            var choose=new FlatBtn("Настроить",BtnKind.Secondary,null){Compact=true};
            choose.Fit(); choose.Width=S(99);choose.Margin=new Padding(0);
            page.Controls[page.Controls.Count-1].Controls.Add(choose);
            choose.Click+=delegate {
                var main=Owner as MainForm;
                bool accepted=false;
                try {
                    using(var dialog=new QuickOptions(cfg,main==null?null:new Action<Config>(main.PreviewPanel)))
                    accepted=dialog.ShowDialog(this)==DialogResult.OK;
                } finally { if(main!=null)main.PreviewPanel(null); }
                if(accepted)update();
            };
            preview.Style(cfg);
            page.Controls.Add(preview);
            var reset=new FlatBtn("Вернуть стандартное оформление",BtnKind.Secondary,Glyph.Reset){Compact=true};reset.Fit();
            reset.Click+=delegate {
                cfg.Compact=true; cfg.Tiles=cfg.ReduceMotion=cfg.HideNetwork=false;
                cfg.RunningRgb=cfg.StoppedRgb=0;sampleRunning=true;cfg.QuickHidden=null;
                cfg.CardSize=cfg.CardText=cfg.Corners=cfg.AccentRgb=cfg.BackgroundRgb=0; cfg.QuickPanel=cfg.QuickDock=false; cfg.QuickButtons=0; QuickOptions.Reset(cfg);
                Theme.AccentRgb=0;
                SetTheme("dark");update();
            };
            page.Controls.Add(reset);
        }
    }
}