using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace StartPack.Linux;

public static partial class Dialogs
{
    static Grid Field(string title,Control control){
        var line=new Grid{ColumnDefinitions=new("145,*")};
        line.Children.Add(Ui.Text(title));Grid.SetColumn(control,1);line.Children.Add(control);return line;
    }
    static Control ColorRow(string title,string current,Action<string> changed){
        var row=new StackPanel{Orientation=Orientation.Horizontal,Spacing=6};
        var hex=new TextBox{Watermark="#RRGGBB",Text=Pal.Custom(current)?current:"",Width=108,MaxLength=7};
        ToolTip.SetTip(hex,Language.Text("Свой цвет в формате #RRGGBB", "Custom color as #RRGGBB"));
        foreach(string value in new[]{"#4267C9","#27A984","#9968C7","#EEAD46","#DD6892"}){
            var pick=new Button{Width=30,Height=30,MinWidth=0,Padding=new Thickness(0),Background=Pal.Brush(value),CornerRadius=new CornerRadius(8)};
            ToolTip.SetTip(pick,value);pick.Click+=(_,_)=>hex.Text=value;row.Children.Add(pick);
        }
        row.Children.Add(hex);
        var reset=Ui.Btn(Language.Text("Сброс", "Reset"));reset.Click+=(_,_)=>{hex.Text="";changed(null);};row.Children.Add(reset);
        hex.TextChanged+=(_,_)=>{
            if(Pal.Custom(hex.Text)){hex.BorderBrush=Pal.Border;changed(hex.Text);}
            else if(string.IsNullOrEmpty(hex.Text)){hex.BorderBrush=Pal.Border;}
            else hex.BorderBrush=Pal.Red;
        };
        return Field(title,row);
    }
    static Control Number(string title,int value,int min,int max,Action<int> change){
        var field=new NumericUpDown{Minimum=min,Maximum=max,Value=Math.Clamp(value,min,max),FormatString="0",Width=134,HorizontalAlignment=HorizontalAlignment.Left};
        field.ValueChanged+=(_,_)=>{if(field.Value is decimal v)change((int)v);};
        return Field(title,field);
    }
    public static async Task PanelSettings(MainWindow owner,Engine e,Window parent=null)
    {
        var c=e.Cfg;
        var o=c.Panel;
        var p=new StackPanel{Spacing=12};
        void Live(){o.Normalize();owner.UpdatePanel();e.Save();}
        p.Children.Add(Toggle(Language.Text("Мини-панель поверх окон", "Keep mini panel on top"),Language.Text("Перетаскивайте за ⠿. Положение зависит от оконного менеджера.", "Drag using ⠿. Position depends on your window manager."),o.Enabled,v=>{o.Enabled=v;Live();}));
        p.Children.Add(Section(Language.Text("КНОПКИ · ПОТЯНИТЕ ЗА ⠿ ДЛЯ ПЕРЕСТАНОВКИ", "BUTTONS · DRAG ⠿ TO REORDER")));
        var list=new StackPanel{Spacing=2};
        p.Children.Add(list);
        void Rows(){
            list.Children.Clear();
            foreach(int key in o.Order){
                int pos=Array.IndexOf(o.Order,key);
                var line=new Grid{ColumnDefinitions=new("38,*,48,48"),Height=38};
                var handle=Ui.Text("⠿",19);handle.Cursor=new Cursor(StandardCursorType.SizeNorthSouth);
                line.Children.Add(handle);
                void Move(int to){
                    if(to==pos || to<0||to>=o.Order.Length)return;
                    o.Move(pos,to);Rows();Live();
                }
                handle.PointerPressed+=(_,a)=>{if(a.GetCurrentPoint(handle).Properties.IsLeftButtonPressed)a.Pointer.Capture(handle);};
                handle.PointerMoved+=(_,a)=>{if(a.Pointer.Captured==handle)handle.Text=a.GetPosition(line).Y<0?"↑":a.GetPosition(line).Y>38?"↓":"⠿";};
                handle.PointerReleased+=(_,a)=>{
                    if(a.Pointer.Captured!=handle)return;
                    int to=Math.Clamp((int)(a.GetPosition(list).Y/40),0,o.Order.Length-1);
                    a.Pointer.Capture(null);handle.Text="⠿";Move(to);
                };
                var box=new CheckBox{Content=PanelOptions.Names[key],IsChecked=o.Visible.Contains(key)};
                box.IsCheckedChanged+=(_,_)=>{
                    if(box.IsChecked==true){if(!o.Visible.Contains(key))o.Visible.Add(key);}
                    else if(o.Visible.Count==1){box.IsChecked=true;return;}
                    else o.Visible.Remove(key);
                    Live();
                };
                Grid.SetColumn(box,1);line.Children.Add(box);
                foreach(int dir in new[]{-1,1}){
                    var shift=Ui.Btn(dir<0?"↑":"↓",Kind.Ghost);shift.Padding=new Thickness(3);
                    shift.IsEnabled=pos+dir>=0 && pos+dir<o.Order.Length;shift.Click+=(_,_)=>Move(pos+dir);
                    Grid.SetColumn(shift,dir<0?2:3);line.Children.Add(shift);
                }
                list.Children.Add(line);
            }
        }
        Rows();
        p.Children.Add(Section(Language.Text("VPN И ZAPRET · ПОКАЗЫВАТЬ В МЕНЮ", "VPN AND ZAPRET · SHOW IN MENU")));
        foreach(var it in c.Items.Where(x=>x.Kind=="zapret"||x.IsVpn).OrderByDescending(x=>x.Kind=="zapret")){
            p.Children.Add(Toggle(it.Name,null,!o.Hidden.Contains(it.Id),v=>{o.Hidden.Remove(it.Id);if(!v)o.Hidden.Add(it.Id);Live();}));
        }
        p.Children.Add(Section(Language.Text("ПОЛОЖЕНИЕ И ЦВЕТ", "POSITION AND COLOR")));
        var screens=owner.Screens.All;
        var monitor=new ComboBox{ItemsSource=new[]{Language.Text("Основной", "Primary")}.Concat(screens.Select((s,i)=>Language.Text($"Монитор {i+1} · {s.Bounds.Width} × {s.Bounds.Height}", $"Display {i+1} · {s.Bounds.Width} × {s.Bounds.Height}"))).ToArray(),SelectedIndex=o.Monitor<=screens.Count?o.Monitor:0};
        monitor.SelectionChanged+=(_,_)=>{o.Monitor=monitor.SelectedIndex;Live();};p.Children.Add(Field(Language.Text("Монитор", "Display"),monitor));
        p.Children.Add(Field(Language.Text("Расположение", "Position"),Choice(new[]{Language.Text("Справа", "Right"),Language.Text("Слева", "Left"),Language.Text("По центру", "Center")},new[]{"0","1","2"},o.Anchor.ToString(),v=>{o.Anchor=int.Parse(v);Live();})));
        p.Children.Add(Number(Language.Text("Сдвиг X", "Offset X"),o.X,-16000,16000,v=>{o.X=v;Live();}));
        p.Children.Add(Number(Language.Text("Сдвиг Y", "Offset Y"),o.Y,-16000,16000,v=>{o.Y=v;Live();}));
        p.Children.Add(Number(Language.Text("Значки", "Icons"),o.Icon,12,32,v=>{o.Icon=v;Live();}));
        p.Children.Add(Number(Language.Text("Интервал", "Spacing"),o.Gap,4,36,v=>{o.Gap=v;Live();}));
        p.Children.Add(Number(Language.Text("Прозрачность, %", "Opacity, %"),o.Transparency,0,100,v=>{o.Transparency=v;Live();}));
        p.Children.Add(ColorRow(Language.Text("Фон", "Background"),o.Fill,v=>{o.Fill=v;Live();}));
        var w=Ui.Dialog(Language.Text("Мини-панель", "Mini panel"),new ScrollViewer{Content=p,MaxHeight=Math.Clamp(owner.Bounds.Height-88,340,700)},640);
        var ok=Ui.Btn(Language.Text("Готово", "Done"),Kind.Primary);ok.Click+=(_,_)=>w.Close();p.Children.Add(ok);
        await w.ShowDialog(parent??owner);
    }
}