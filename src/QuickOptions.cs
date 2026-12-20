using System;
using System.Drawing;
using System.Windows.Forms;

namespace StartPack
{
    sealed class QuickOptions : Form
    {
        readonly float scale;
        int S(int n) { return (int)Math.Round(n*scale); }
        T Put<T>(T c,int x,int y,int w,int h) where T:Control
        {
            c.Bounds=new Rectangle(S(x),S(y),S(w),S(h));
            Controls.Add(c);
            return c;
        }
        void Caption(string label,int x,int y,int w)
        {
            Put(new Label{Text=label,TextAlign=ContentAlignment.MiddleLeft},x,y,w,30);
        }
        NumericUpDown Number(string name,int row,int value,int min,int max)
        {
            int y=144+row*40;
            Caption(name,290,y,170);
            return Put(new NumericUpDown {Minimum=min,Maximum=max,Value=Math.Max(min,Math.Min(max,value)),
                AccessibleName=name,BackColor=Theme.Current.Surface,ForeColor=ForeColor,BorderStyle=BorderStyle.FixedSingle},468,y+3,126,28);
        }
        public static void Reset(Config c)
        {
            c.QuickOrder=null;c.QuickScreen=null;
            c.QuickAnchor=c.QuickX=c.QuickY=c.QuickIcon=c.QuickGap=c.QuickTransparency=c.QuickColor=0;
        }
        public QuickOptions(Config c,Action<Config> preview)
        {
            using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=g.DpiX/96f;
            Text="Мини-панель";
            Font=Fonts.Semi(10f);
            BackColor=Theme.Current.Bg;
            ForeColor=Theme.Current.Text;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=MinimizeBox=false;
            StartPosition=FormStartPosition.CenterParent;
            ClientSize=new Size(S(620),S(464));
            Caption("Быстрые действия",22,12,230);
            Caption("Положение и внешний вид",290,12,305);
            var ok=Put(new FlatBtn("Готово",BtnKind.Primary,null){DialogResult=DialogResult.OK},480,410,114,36);
            int mask=QuickBar.Mask(c);
            var order=QuickBar.Order(c);
            var boxes=new CheckBox[order.Length];
            var grips=new Label[order.Length];
            Action live=delegate{};
            Action arrange=delegate {
                for(int pos=0;pos<order.Length;pos++){
                    int key=order[pos];
                    boxes[key].Top=grips[key].Top=S(54+pos*39);
                    boxes[key].TabIndex=pos;
                }
            };
            for(int i=0;i<QuickBar.Labels.Length;i++)
            {
                int bit=1<<i,key=i;
                var grip=grips[key]=Put(new Label{Text="⠿",TextAlign=ContentAlignment.MiddleCenter,
                    Cursor=Cursors.SizeNS,ForeColor=Theme.Current.TextDim,AccessibleName="Порядок "+QuickBar.Labels[i]},12,0,26,32);
                grip.MouseDown+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)grip.Capture=true;};
                grip.MouseMove+=delegate(object sender,MouseEventArgs e){
                    if(!grip.Capture||e.Button!=MouseButtons.Left)return;
                    int from=Array.IndexOf(order,key);
                    int to=Math.Max(0,Math.Min(order.Length-1,(grip.Top+e.Y-S(54))/S(39)));
                    if(from==to)return;
                    QuickBar.MoveSlot(order,from,to);
                    arrange();live();
                };
                var box=boxes[key]=Put(new CheckBox{Text=QuickBar.Labels[i],Checked=(mask&bit)!=0},39,54+i*39,247,32);
                box.CheckedChanged+=delegate { mask=box.Checked?mask|bit:mask&~bit; ok.Enabled=mask!=0;live(); };
            }
            arrange();
            Put(new Label{Text="Перетащите строку за ⠿ или удерживайте Ctrl и тяните кнопку на самой панели.",ForeColor=Theme.Current.TextDim},22,338,244,72);
            var links=Put(new FlatBtn("Состав меню VPN и zapret…",BtnKind.Secondary,null){Compact=true},22,410,262,36);
            string[] hidden=c.QuickHidden;
            links.Click+=delegate {
                using(var f=new ConnectionOptions(c,hidden))
                    if(f.ShowDialog(this)==DialogResult.OK)hidden=f.HiddenIds;
            };
            var screens=Screen.AllScreens;
            var monitor=Put(new ComboBox{FlatStyle=FlatStyle.Flat,BackColor=Theme.Current.Surface,ForeColor=ForeColor,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Монитор"},290,54,304,30);
            monitor.Items.Add("Основной монитор");
            monitor.SelectedIndex=0;
            for(int i=0;i<screens.Length;i++){
                var b=screens[i].Bounds;
                monitor.Items.Add("Монитор "+(i+1)+"  ·  "+b.Width+" × "+b.Height+(screens[i].Primary?"  (основной)":""));
                if(c.QuickScreen==screens[i].DeviceName)monitor.SelectedIndex=i+1;
            }
            var anchor=Put(new ComboBox{FlatStyle=FlatStyle.Flat,BackColor=Theme.Current.Surface,ForeColor=ForeColor,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Расположение"},290,98,304,30);
            anchor.Items.AddRange(new object[]{"Справа","Слева","По центру"});
            anchor.SelectedIndex=Math.Max(0,Math.Min(2,c.QuickAnchor));
            var x=Number("Сдвиг по X, пикс.",0,c.QuickX,-32000,32000);
            var y=Number("Сдвиг по Y, пикс.",1,c.QuickY,-32000,32000);
            anchor.SelectedIndexChanged+=delegate{x.Value=0;};
            monitor.SelectedIndexChanged+=delegate{x.Value=y.Value=0;};
            var icon=Number("Значки, пикс.",2,c.QuickIcon==0?16:c.QuickIcon,12,32);
            var gap=Number("Интервал, пикс.",3,c.QuickGap==0?16:c.QuickGap,4,36);
            var alpha=Number("Прозрачность, %",4,c.QuickTransparency,0,100);
            int color=c.QuickColor;
            Caption("Цвет фона",290,344,120);
            var swatch=Put(new Button{FlatStyle=FlatStyle.Flat,AccessibleName="Цвет фона",BackColor=color==0?Theme.Current.Surface:Color.FromArgb(color)},420,344,58,30);
            swatch.Click+=delegate { using(var picker=new ColorDialog{FullOpen=true,Color=swatch.BackColor})
                if(picker.ShowDialog(this)==DialogResult.OK){color=picker.Color.ToArgb();swatch.BackColor=picker.Color;live();} };
            var theme=Put(new FlatBtn("Из темы",BtnKind.Secondary,null){Compact=true},486,344,108,30);
            theme.Click+=delegate {color=0;swatch.BackColor=Theme.Current.Surface;live();};
            CancelButton=Put(new FlatBtn("Отмена",BtnKind.Secondary,null){DialogResult=DialogResult.Cancel},350,410,118,36);
            AcceptButton=ok;
            Action<Config> apply=target=>{
                target.QuickOrder=(int[])order.Clone();
                target.QuickDock=c.QuickDock;
                target.QuickButtons=mask;target.QuickHidden=hidden;
                target.QuickScreen=monitor.SelectedIndex==0?null:screens[monitor.SelectedIndex-1].DeviceName;
                target.QuickAnchor=anchor.SelectedIndex;
                target.QuickX=(int)x.Value;target.QuickY=(int)y.Value;
                target.QuickIcon=(int)icon.Value;target.QuickGap=(int)gap.Value;
                target.QuickTransparency=(int)alpha.Value;target.QuickColor=color;
            };
            live=delegate {
                if(preview==null || !Visible)return;
                var draft=new Config();
                apply(draft);
                preview(draft);
            };
            Shown+=delegate{live();};
            foreach(var field in new[]{x,y,icon,gap,alpha}){
                field.ValueChanged+=delegate{live();};
                field.TextChanged+=delegate{
                    int value;
                    if(int.TryParse(field.Text,out value)&&value>=field.Minimum&&value<=field.Maximum&&field.Value!=value)
                        field.Value=value;
                };
            }
            monitor.SelectedIndexChanged+=delegate{live();};
            anchor.SelectedIndexChanged+=delegate{live();};
            ok.Click+=delegate {apply(c);};
        }
    }
}
