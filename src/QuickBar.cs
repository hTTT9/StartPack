using System;
using System.Drawing;
using System.Windows.Forms;

namespace StartPack
{
    public partial class MainForm
    {
        QuickBar quickBar;
        void ApplyQuickPanel()
        {
            if (!cfg.QuickPanel)
            {
                if (quickBar != null) quickBar.Dispose();
                quickBar = null;
                return;
            }
            if (quickBar == null || quickBar.IsDisposed)
            {
                quickBar = new QuickBar(ShowFromTray, RunAll, ToggleOverlay, delegate {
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
        readonly ToolTip tips = new ToolTip();
        protected override bool ShowWithoutActivation { get { return true; } }
        public QuickBar(Action open, Action run, Action overlay, Action hide)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Text = "Мини-панель Старт-пака";
            int unit;
            using (var g = CreateGraphics()) unit = (int)Math.Round(36*g.DpiX/96);
            ClientSize = new Size(unit*4,unit);
            var area = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(area.Right-Width-10, area.Bottom-Height-10);
            var grip = new Label {Text="⠿",TextAlign=ContentAlignment.MiddleCenter, Cursor=Cursors.SizeAll, Bounds=new Rectangle(0,0,unit/2,unit)};
            Controls.Add(grip);
            tips.SetToolTip(grip,"Перетащите панель");
            Point offset = Point.Empty;
            grip.MouseDown += delegate(object sender, MouseEventArgs e) { offset=e.Location; };
            grip.MouseMove += delegate(object sender, MouseEventArgs e) {
                if (e.Button != MouseButtons.Left) return;
                var pos=Cursor.Position;
                var bounds=Screen.FromPoint(pos).WorkingArea;
                Location=new Point(Math.Max(bounds.Left,Math.Min(bounds.Right-Width,pos.X-offset.X)),
                    Math.Max(bounds.Top,Math.Min(bounds.Bottom-Height,pos.Y-offset.Y)));
            };
            string[] labels={"Открыть Старт-пак","Запустить всё по профилю","Показать или скрыть оверлей","Отключить мини-панель"};
            string[] symbols={"\uE80F",Glyph.Play,"\uE7F4","\uE711"};
            Action[] actions={open,run,overlay,hide};
            for(int i=0;i<4;i++)
            {
                int k=i;
                var button=new Button {FlatStyle=FlatStyle.Flat, Cursor=Cursors.Hand, AccessibleName=labels[i],
                    Text=symbols[i],Font=new Font("Segoe MDL2 Assets",i==3?8:11),UseVisualStyleBackColor=false,
                    Bounds=new Rectangle(unit/2+i*unit,0,i==3?unit-unit/2:unit,unit)};
                button.FlatAppearance.BorderSize=0;
                button.Click+=delegate {actions[k]();};
                tips.SetToolTip(button,labels[i]);
                Controls.Add(button);
            }
            Recolor();
        }
        public void Recolor()
        {
            var t=Theme.Current;
            BackColor=t.Surface;
            foreach(Control c in Controls)
            {
                c.ForeColor=c==Controls[2]?t.Accent:t.TextDim;
                var b=c as Button;
                if(b!=null) b.FlatAppearance.MouseOverBackColor=t.SurfaceHover;
            }
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) tips.Dispose();
            base.Dispose(disposing);
        }
    }
}
