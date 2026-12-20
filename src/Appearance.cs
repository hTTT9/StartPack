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
            var preview = new CardList { Width=S(536), Height=S(164), Margin=new Padding(0,S(8),0,S(8)) };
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
                var line=new FlowLayoutPanel { AutoSize=true, WrapContents=false, Margin=new Padding(0,0,0,S(6)) };
                var label=Lbl(title,"");
                label.AutoSize=false; label.Size=new Size(S(116),S(32)); label.TextAlign=ContentAlignment.MiddleLeft;
                line.Controls.Add(label);
                for(int i=0;i<names.Length;i++)
                {
                    int k=i;
                    var btn=new FlatBtn(names[i], BtnKind.Secondary,null){Compact=true, Margin=new Padding(0,0,S(5),0)};
                    btn.Fit();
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
                var swatch=new Button {Size=new Size(S(30),S(30)),FlatStyle=FlatStyle.Flat,BackColor=color,UseVisualStyleBackColor=false,Margin=new Padding(0,0,S(8),0),AccessibleName=color.Name};
                swatch.FlatAppearance.BorderSize=0;
                swatch.Click+=delegate {cfg.AccentRgb=color.ToArgb();update();};
                palette.Controls.Add(swatch);
            }
            var pick=new FlatBtn("Свой цвет…",BtnKind.Secondary,null){Compact=true};pick.Fit();
            pick.Click+=delegate {using(var d=new ColorDialog{Color=Theme.Current.Accent,FullOpen=true})
                if(d.ShowDialog(this)==DialogResult.OK){cfg.AccentRgb=d.Color.ToArgb();update();}};
            palette.Controls.Add(pick);
            page.Controls.Add(palette);
            var backgrounds = new FlowLayoutPanel {AutoSize=true, WrapContents=false, Margin=new Padding(0,S(5),0,S(6))};
            var bgLabel=Lbl("Фон","");
            bgLabel.AutoSize=false; bgLabel.Size=new Size(S(116),S(32)); bgLabel.TextAlign=ContentAlignment.MiddleLeft;
            backgrounds.Controls.Add(bgLabel);
            foreach(int rgb in new[]{0x243349,0x203D36,0x392C50,0x47372D,0x472B39})
            {
                Color color=Color.FromArgb(rgb | unchecked((int)0xff000000));
                var swatch=new Button {Size=new Size(S(30),S(30)),FlatStyle=FlatStyle.Flat,BackColor=color,UseVisualStyleBackColor=false,Margin=new Padding(0,0,S(8),0),AccessibleName="Фон "+color.Name};
                swatch.FlatAppearance.BorderSize=0;
                swatch.Click+=delegate {cfg.BackgroundRgb=color.ToArgb();update();};
                backgrounds.Controls.Add(swatch);
            }
            var custom=new FlatBtn("Свой цвет…",BtnKind.Secondary,null){Compact=true};custom.Fit();
            custom.Click+=delegate {using(var d=new ColorDialog{Color=Theme.Current.Bg,FullOpen=true})
                if(d.ShowDialog(this)==DialogResult.OK){cfg.BackgroundRgb=d.Color.ToArgb();update();}};
            backgrounds.Controls.Add(custom);
            var clear=new FlatBtn("Сброс",BtnKind.Secondary,null){Compact=true};clear.Fit();
            clear.Click+=delegate {cfg.BackgroundRgb=0;update();};
            backgrounds.Controls.Add(clear);
            page.Controls.Add(backgrounds);
            row("Мини-панель",new[]{"Выкл","Плавающая","На панели задач"},
                ()=>!cfg.QuickPanel?0:cfg.QuickDock?2:1,i=>{cfg.QuickPanel=i!=0; cfg.QuickDock=i==2;});
            var choose=new FlatBtn("Кнопки…",BtnKind.Secondary,null){Compact=true};
            choose.Fit();
            page.Controls[page.Controls.Count-1].Controls.Add(choose);
            choose.Click+=delegate {
                using(var dialog=new Form {Text="Кнопки мини-панели",StartPosition=FormStartPosition.CenterParent,
                    FormBorderStyle=FormBorderStyle.FixedDialog, MaximizeBox=false,MinimizeBox=false,
                    ClientSize=new Size(S(350),S(322)),BackColor=Theme.Current.Bg,ForeColor=Theme.Current.Text,Font=Font})
                {
                    int mask=QuickBar.Mask(cfg);
                    var ok=new FlatBtn("Готово",BtnKind.Primary,null){DialogResult=DialogResult.OK};
                    ok.Fit(); ok.Location=new Point(dialog.ClientSize.Width-ok.Width-S(18),S(265));
                    for(int i=0;i<QuickBar.Labels.Length;i++)
                    {
                        int bit=1<<i;
                        var box=new CheckBox {Text=QuickBar.Labels[i],Checked=(mask&bit)!=0,AutoSize=true,
                            Location=new Point(S(20),S(16+i*35)),ForeColor=Theme.Current.Text};
                        box.CheckedChanged+=delegate {mask=box.Checked?mask|bit:mask&~bit;ok.Enabled=mask!=0;};
                        dialog.Controls.Add(box);
                    }
                    dialog.Controls.Add(ok);dialog.AcceptButton=ok;
                    if(dialog.ShowDialog(this)==DialogResult.OK){cfg.QuickButtons=mask;update();}
                }
            };
            preview.Style(cfg);
            page.Controls.Add(preview);
            var reset=new FlatBtn("Вернуть стандартное оформление",BtnKind.Secondary,Glyph.Reset){Compact=true};reset.Fit();
            reset.Click+=delegate {
                cfg.Compact=true; cfg.Tiles=cfg.ReduceMotion=cfg.HideNetwork=false;
                cfg.CardSize=cfg.CardText=cfg.Corners=cfg.AccentRgb=cfg.BackgroundRgb=0; cfg.QuickPanel=cfg.QuickDock=false; cfg.QuickButtons=0;
                Theme.AccentRgb=0;
                SetTheme("dark");update();
            };
            page.Controls.Add(reset);
        }
    }
}