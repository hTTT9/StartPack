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
            c.QuickScreen=null;
            c.QuickAnchor=c.QuickX=c.QuickY=c.QuickIcon=c.QuickGap=c.QuickTransparency=c.QuickColor=0;
        }
        public QuickOptions(Config c)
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
            for(int i=0;i<QuickBar.Labels.Length;i++)
            {
                int bit=1<<i;
                var box=Put(new CheckBox{Text=QuickBar.Labels[i],Checked=(mask&bit)!=0},22,54+i*39,265,32);
                box.CheckedChanged+=delegate { mask=box.Checked?mask|bit:mask&~bit; ok.Enabled=mask!=0; };
            }
            Put(new Label{Text="Перетащите за любую кнопку. На панели задач движение ограничено свободным местом.",ForeColor=Theme.Current.TextDim},22,338,244,72);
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
                if(picker.ShowDialog(this)==DialogResult.OK){color=picker.Color.ToArgb();swatch.BackColor=picker.Color;} };
            var theme=Put(new FlatBtn("Из темы",BtnKind.Secondary,null){Compact=true},486,344,108,30);
            theme.Click+=delegate {color=0;swatch.BackColor=Theme.Current.Surface;};
            CancelButton=Put(new FlatBtn("Отмена",BtnKind.Secondary,null){DialogResult=DialogResult.Cancel},350,410,118,36);
            AcceptButton=ok;
            ok.Click+=delegate {
                c.QuickButtons=mask;
                c.QuickScreen=monitor.SelectedIndex==0?null:screens[monitor.SelectedIndex-1].DeviceName;
                c.QuickAnchor=anchor.SelectedIndex;
                c.QuickX=(int)x.Value;c.QuickY=(int)y.Value;
                c.QuickIcon=(int)icon.Value;c.QuickGap=(int)gap.Value;
                c.QuickTransparency=(int)alpha.Value;c.QuickColor=color;
            };
        }
    }
}
