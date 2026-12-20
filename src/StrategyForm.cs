using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace StartPack
{
    internal sealed class StrategyForm : ThemedForm
    {
        static readonly string[] Sites={"YouTube","Discord","Spotify","Telegram"};
        static readonly string[] Urls={"https://www.youtube.com/generate_204","https://discord.com/api/v10/gateway","https://apresolve.spotify.com/?type=accesspoint","https://web.telegram.org/"};
        readonly Item item;
        readonly Func<Task<List<Item>>> pause;
        internal Func<Item,Task<bool>> Reconnected;
        async Task CheckPaused(List<Item> paused)
        {
            if(paused==null || Reconnected==null)return;
            foreach(var client in paused)
                if(await Reconnected(client))throw new IOException(client.Name+" снова подключён. Тест остановлен, чтобы VPN не исказил результаты.");
        }
        readonly Func<List<Item>,Task> resume;
        readonly Action save;
        readonly Action<bool> busy;
        readonly List<string> files;
        readonly CheckBox[] checks=new CheckBox[Sites.Length];
        readonly DataGridView table=new DataGridView();
        readonly Label status=new Label(),hint=new Label();
        sealed class RunProgress : Control
        {
            public int Maximum=1;
            int value;
            public int Value {get{return value;}set{this.value=value;Invalidate();}}
            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Theme.Current.SurfaceAlt);
                using(var brush=new SolidBrush(Theme.Current.Accent))
                    e.Graphics.FillRectangle(brush,0,0,Width*Value/Maximum,Height);
            }
        }
        readonly RunProgress progress=new RunProgress();
        readonly FlatBtn quick,full,start,apply,close,history,details;
        readonly StringBuilder log=new StringBuilder();
        readonly bool demo=Program.Preview;
        readonly string historyFile;
        bool all,running,closeAfter;
        CancellationTokenSource cancel;
        string best;
        class Result
        {
            public string File;
            public int[] Time={-1,-1,-1,-1};
            public int Hits {get{return Time.Count(t=>t>=0);}}
            public int Mean {get{return Hits==0?Int32.MaxValue:(int)Time.Where(t=>t>=0).Average();}}
        }
        T Put<T>(T c,int x,int y,int w,int h) where T:Control
        {
            c.Bounds=new Rectangle(S(x),S(y),S(w),S(h));Controls.Add(c);return c;
        }
        FlatBtn Button(string text,int x,int y,int w)
        {
            return Put(new FlatBtn(text,BtnKind.Secondary,null){Compact=true},x,y,w,34);
        }
        public StrategyForm(Item it,Func<Task<List<Item>>> pauseVpn,Func<List<Item>,Task> resumeVpn,Action persist,Action<bool> busyState)
        {
            item=it;pause=pauseVpn;resume=resumeVpn;save=persist;busy=busyState;
            files=ZapretCtl.Strategies(it);
            string current=ZapretCtl.Current(it);
            files=files.OrderByDescending(f=>String.Equals(f,current,StringComparison.OrdinalIgnoreCase)).ToList();
            historyFile=Path.Combine(Core.AppDir,demo?"strategy-demo.log":"strategy-history.log");
            Text="Подбор стратегии zapret";
            StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=MinimizeBox=false;ClientSize=new Size(S(754),S(583));
            var theme=Theme.Current;
            Put(new Label{Text="Подбор стратегии",Font=Fonts.Semi(15),TextAlign=ContentAlignment.MiddleLeft},22,12,370,38);
            history=Button("История",492,15,108);details=Button("Журнал",610,15,122);
            history.Click+=delegate {ShowLog(true);};details.Click+=delegate {ShowLog(false);};
            Put(new Label{Text=demo?"Демонстрация · результаты условные, соединение и настройки zapret не меняются.":
                "Во время проверки zapret будет перезапускаться. В конце вернём исходное состояние.",
                ForeColor=demo?theme.Amber:theme.TextDim},24,57,710,26);
            quick=Button("Быстрая",22,91,125);full=Button("Полная",155,91,125);
            quick.Click+=delegate {all=false;Reset();};full.Click+=delegate {all=true;Reset();};
            for(int i=0;i<checks.Length;i++){
                checks[i]=Put(new CheckBox{Text=Sites[i],Checked=i<2},304+i*108,92,107,32);
                checks[i].CheckedChanged+=delegate{Reset();};
            }
            Put(hint,24,135,710,26);hint.ForeColor=theme.TextDim;
            table.ReadOnly=true;table.AllowUserToAddRows=table.AllowUserToDeleteRows=table.AllowUserToResizeRows=false;
            table.RowHeadersVisible=false;table.MultiSelect=false;table.SelectionMode=DataGridViewSelectionMode.FullRowSelect;
            table.BorderStyle=BorderStyle.None;table.BackgroundColor=theme.Surface;table.GridColor=theme.Border;
            table.EnableHeadersVisualStyles=false;table.ColumnHeadersHeight=S(35);table.RowTemplate.Height=S(32);
            table.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None;table.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;
            table.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=theme.SurfaceAlt,ForeColor=theme.Text,SelectionBackColor=theme.SurfaceAlt,SelectionForeColor=theme.Text,Padding=new Padding(S(5),0,0,0)};
            table.DefaultCellStyle=new DataGridViewCellStyle{BackColor=theme.Surface,ForeColor=theme.Text,SelectionBackColor=theme.SurfaceHover,SelectionForeColor=theme.Text,Padding=new Padding(S(5),0,0,0)};
            foreach(string title in new[]{"Стратегия"}.Concat(Sites).Concat(new[]{"Результат"})){
                table.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=title,SortMode=DataGridViewColumnSortMode.NotSortable,Width=S(93)});
            }
            table.Columns[0].AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill;table.Columns[5].Width=S(125);
            Put(table,22,162,710,262);
            Put(progress,22,437,710,6);
            Put(status,23,456,709,55);
            start=Button("Начать проверку",22,528,188);
            apply=Button(demo?"Пример применения":"Применить и перезапустить",222,528,272);
            close=Button("Закрыть",602,528,130);
            start.Click+=async delegate{if(running)Stop();else await Run(false);};
            apply.Click+=async delegate{if(!running && best!=null)await Run(true);};
            close.Click+=delegate{Close();};
            FormClosing+=delegate(object sender,FormClosingEventArgs e){
                if(running){e.Cancel=true;closeAfter=true;Stop();}
            };
            Reset();
        }
        List<string> Plan(){return files.Take(all?files.Count:5).ToList();}
        void Reset()
        {
            if(running)return;
            best=null;apply.Visible=false;
            quick.Kind=all?BtnKind.Secondary:BtnKind.Primary;full.Kind=all?BtnKind.Primary:BtnKind.Secondary;
            quick.Invalidate();full.Invalidate();start.Kind=BtnKind.Primary;
            var plan=Plan();table.Rows.Clear();
            for(int i=0;i<4;i++)table.Columns[i+1].Visible=checks[i].Checked;
            foreach(string file in plan)table.Rows.Add(ZapretCtl.Pretty(file),"—","—","—","—","В очереди");
            progress.Value=0;progress.Maximum=Math.Max(1,plan.Count);
            hint.Text=(all?"Все доступные стратегии":"Сначала текущая, затем первые альтернативы")+" · "+plan.Count+" из "+files.Count;
            start.Enabled=files.Count>0 && checks.Any(x=>x.Checked);
            status.Text=files.Count==0?"Не найдены файлы general*.bat. Проверьте папку zapret.":!start.Enabled?"Выберите хотя бы один сервис.":
                "Сравним доступность по HTTPS, затем время ответа. Проверка сайта не гарантирует работу видео или голосового чата.";
        }
        void Stop()
        {
            if(cancel==null)return;
            cancel.Cancel();start.Enabled=false;status.Text="Останавливаем проверку и возвращаем прежнее состояние…";
        }
        void Note(string line){log.AppendLine(DateTime.Now.ToString("HH:mm:ss")+"  "+line);}
        void ShowLog(bool previous)
        {
            string body=log.ToString();
            if(previous)try{body=File.Exists(historyFile)?File.ReadAllText(historyFile):"";}catch(Exception e){body=e.Message;}
            using(var f=new ThemedForm{Text=previous?"История проверок":"Журнал проверки",ClientSize=new Size(S(680),S(410)),StartPosition=FormStartPosition.CenterParent}){
                f.Controls.Add(new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,
                    BorderStyle=BorderStyle.None,ForeColor=Theme.Current.Text,BackColor=Theme.Current.Surface,
                    Text=body.Length==0?"Записей пока нет.":body});
                f.ShowDialog(this);
            }
        }
        void Remember()
        {
            try{
                string past=File.Exists(historyFile)?File.ReadAllText(historyFile):"";
                if(past.Length>150000)past=past.Substring(0,150000);
                File.WriteAllText(historyFile,DateTime.Now.ToString("dd.MM.yyyy HH:mm")+(demo?" · демонстрация":"")+"\r\n"+log+"\r\n"+past,Encoding.UTF8);
            }catch(Exception e){Note(e.Message);status.Text+=" Историю сохранить не удалось.";}
        }
        async Task Probe(Result row,int site,int index,CancellationToken token)
        {
            if(demo){
                await Task.Delay(540,token);
                row.Time[site]=(index+site)%5==0?-1:35+(index*23+site*13)%70;
                return;
            }
            var req=(HttpWebRequest)WebRequest.Create(Urls[site]);
            req.Proxy=null;req.KeepAlive=false;req.AllowAutoRedirect=false;req.AllowReadStreamBuffering=false;
            req.ConnectionGroupName=Guid.NewGuid().ToString("N");req.UserAgent="Mozilla/5.0 StartPack/"+Core.Version;
            var watch=Stopwatch.StartNew();
            using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(token))
            using(timeout.Token.Register(req.Abort)){
                timeout.CancelAfter(8000);
                try{
                    using(var response=(HttpWebResponse)await req.GetResponseAsync()){
                        int code=(int)response.StatusCode;
                        if(code>=200 && code<300 && (site!=0||code==204))row.Time[site]=(int)watch.ElapsedMilliseconds;
                        else Note(Sites[site]+" · HTTP "+code);
                    }
                }catch(WebException e){
                    if(e.Response!=null)e.Response.Close();
                    token.ThrowIfCancellationRequested();
                    Note(Sites[site]+" · "+(timeout.IsCancellationRequested?"истекло время ожидания":e.Message));
                }finally{req.ServicePoint.CloseConnectionGroup(req.ConnectionGroupName);}
            }
        }

        async Task Run(bool applying)
        {
            if(running)return;
            if(!applying)Reset();
            var plan=Plan();
            var selected=Enumerable.Range(0,4).Where(i=>checks[i].Checked).ToArray();
            if(selected.Length==0||plan.Count==0)return;
            running=true;
            log.Clear();Note((applying?"Применение · "+best:(all?"Полная":"Быстрая"))+" · "+String.Join(", ",selected.Select(i=>Sites[i])));
            busy(true);cancel=new CancellationTokenSource();
            var token=cancel.Token;
            foreach(var box in checks)box.Enabled=false;
            full.Enabled=quick.Enabled=apply.Enabled=false;
            start.Text=applying?"Применяем…":"Остановить";start.Width=S(188);start.Enabled=!applying;
            string message="";
            var results=new List<Result>();
            List<Item> paused=null;
            StrategySession session=null;
            bool opened=false,committed=false,success=false;
            try{
                if(!demo){
                    token.ThrowIfCancellationRequested();
                    status.Text="Подтвердите запуск помощника в окне Windows.";
                    session=new StrategySession();
                    await session.Open(item);opened=true;token.ThrowIfCancellationRequested();
                    if(!applying){
                        paused=await pause();
                        if(paused==null)throw new OperationCanceledException();
                    }
                }
                if(applying){
                    status.Text="Запускаем "+ZapretCtl.Pretty(best)+"…";
                    if(demo)await Task.Delay(350,token);
                    else{
                        await session.Send(best);
                        token.ThrowIfCancellationRequested();
                        await session.Send("commit");committed=true;
                        item.Path=Path.Combine(ZapretCtl.Dir(item),best);
                        save();
                    }
                    message=demo?"Демонстрация завершена. Рабочая стратегия не менялась.":"Запущена стратегия "+ZapretCtl.Pretty(best)+".";
                    best=null;
                }else{
                    for(int i=0;i<plan.Count;i++){
                        token.ThrowIfCancellationRequested();
                        var result=new Result{File=plan[i]};
                        var cells=table.Rows[i].Cells;
                        table.CurrentCell=cells[0];
                        cells[5].Value="Проверяем…";
                        status.Text="Проверка "+(i+1)+" из "+plan.Count+" · "+ZapretCtl.Pretty(result.File);
                        Note(status.Text);
                        if(!demo){await CheckPaused(paused);await session.Send(result.File);await CheckPaused(paused);}
                        token.ThrowIfCancellationRequested();
                        await Task.WhenAll(selected.Select(s=>Probe(result,s,i,token)));
                        token.ThrowIfCancellationRequested();
                        if(!demo){await CheckPaused(paused);await session.Send("verify");}
                        foreach(int j in selected){
                            int ms=result.Time[j];
                            cells[j+1].Value=ms>=0?ms+" мс":"Нет ответа";
                            cells[j+1].Style.ForeColor=ms>=0?Theme.Current.Green:Theme.Current.Red;
                            Note(Sites[j]+" · "+cells[j+1].Value);
                        }
                        cells[5].Value=(100*result.Hits/selected.Length)+"%";
                        results.Add(result);progress.Value=i+1;
                    }
                    token.ThrowIfCancellationRequested();
                    success=true;
                }
            }
            catch(OperationCanceledException){message="Проверка отменена.";}
            catch(Win32Exception e){message=e.NativeErrorCode==1223?"Windows не получила разрешение на запуск.":e.Message;}
            catch(Exception e){message="Ошибка проверки. "+e.Message;Note(e.ToString());}
            {
                start.Enabled=false;
                if(session!=null){
                    if(opened&&!committed){
                        status.Text="Восстанавливаем прежнее состояние…";
                        try{await session.Send("restore");Note("Исходное состояние восстановлено.");}
                        catch(Exception e){success=false;message+=" Проверьте состояние zapret.";Note(e.Message);}
                    }
                    session.Dispose();
                }
                if(paused!=null)try{await resume(paused);}catch(Exception e){message+=" Проверьте подключение VPN.";Note(e.Message);}
                if(success && !token.IsCancellationRequested){
                    var winner=results.Where(r=>r.Hits>0).OrderByDescending(r=>r.Hits).ThenBy(r=>r.Mean).FirstOrDefault();
                    if(winner==null)message="Ни один сервис не ответил. Проверьте интернет и повторите тест. "+message;
                    else{
                        best=winner.File;
                        var win=table.Rows[plan.IndexOf(best)];
                        win.Cells[5].Value="Лучшая · "+(winner.Hits*100/selected.Length)+"%";
                        win.Cells[5].Style.ForeColor=Theme.Current.Green;table.CurrentCell=win.Cells[0];
                        message="Рекомендуем "+ZapretCtl.Pretty(best)+" · доступно "+winner.Hits+" из "+selected.Length+
                            ", среднее время ответа "+winner.Mean+" мс. "+message;
                    }
                    if(!demo && selected.Contains(0) && selected.Contains(1)){
                        foreach(var r in results)StrategyQuality.Put(item,new StrategyStat{Bat=r.File,When=DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                            Source="test",YtMs=r.Time[0],DcMs=r.Time[1],YtOk=r.Time[0]>=0,DcOk=r.Time[1]>=0,Score=100*r.Hits/selected.Length});
                        save();
                    }
                }
                if(!success&&!applying){
                    for(int i=progress.Value;i<plan.Count;i++)table.Rows[i].Cells[5].Value=i==progress.Value?"Прервано":"Пропущено";
                }
                if(String.IsNullOrEmpty(message))message="Проверка отменена.";
                if(!success && !applying && opened && !message.Contains("Проверьте состояние"))message+=" Прежнее состояние восстановлено.";
                status.Text=message.Trim();Note(message);Remember();
                cancel.Dispose();cancel=null;running=false;busy(false);
                foreach(var box in checks)box.Enabled=true;
                full.Enabled=quick.Enabled=start.Enabled=apply.Enabled=true;
                start.Text="Проверить снова";start.Width=S(188);apply.Visible=best!=null;
                if(closeAfter)Close();
            }
        }
    }
}
