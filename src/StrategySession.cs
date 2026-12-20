using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace StartPack
{
    // One UAC prompt per run. Only existing strategy filenames are accepted.
    internal sealed class StrategySession : IDisposable
    {
        readonly string name="StartPack-"+Guid.NewGuid().ToString("N");
        NamedPipeServerStream pipe;
        StreamReader input;
        StreamWriter output;
        Process child;
        [DllImport("kernel32.dll")] static extern bool GetNamedPipeClientProcessId(IntPtr h,out uint id);
        [DllImport("kernel32.dll")] static extern bool GetNamedPipeServerProcessId(IntPtr h,out uint id);
        static StreamWriter Writer(Stream p){return new StreamWriter(p,new UTF8Encoding(false)){AutoFlush=true};}
        public async Task Open(Item item)
        {
            pipe=new NamedPipeServerStream(name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous);
            var connection=Task.Factory.FromAsync(pipe.BeginWaitForConnection,pipe.EndWaitForConnection,null);
            child=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"/strategy-worker "+name){
                UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden});
            if(await Task.WhenAny(connection,Task.Delay(15000))!=connection)
                throw new IOException("Помощник не ответил. Проверьте разрешение на запуск.");
            await connection;
            uint id;
            if(!GetNamedPipeClientProcessId(pipe.SafePipeHandle.DangerousGetHandle(),out id)||id!=child.Id)
                throw new IOException("Не удалось подтвердить процесс проверки.");
            input=new StreamReader(pipe,Encoding.UTF8);
            output=Writer(pipe);
            await Send(Core.Expand(item.Path));
        }
        public async Task Send(string command)
        {
            output.WriteLine(command);
            var read=input.ReadLineAsync();
            if(await Task.WhenAny(read,Task.Delay(45000))!=read)throw new IOException("Время ожидания истекло.");
            string line=await read;
            if(line!="OK")throw new IOException(line??"Нет связи с помощником. Проверьте состояние zapret.");
        }
        public void Dispose()
        {
            if(pipe!=null)pipe.Dispose();
            if(child!=null)child.Dispose();
        }
        public static void Worker(string name)
        {
            if(!Regex.IsMatch(name,@"^StartPack-[a-f0-9]{32}$"))return;
            using(var client=new NamedPipeClientStream(".",name,PipeDirection.InOut,PipeOptions.None,System.Security.Principal.TokenImpersonationLevel.Identification))
            {
                client.Connect(10000);
                uint id;
                if(!GetNamedPipeServerProcessId(client.SafePipeHandle.DangerousGetHandle(),out id))return;
                using(var parent=Process.GetProcessById((int)id))
                    if(!String.Equals(parent.MainModule.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))return;
                Serve(client);
            }
        }
        internal static void Serve(Stream pipe)
        {
            var reader=new StreamReader(pipe,Encoding.UTF8);
            var writer=Writer(pipe);
            var state=new StrategyState();
            using(var mutex=new Mutex(false,@"Local\StartPack-Strategy-Test"))
            {
                bool acquired=false;
                try
                {
                    try {acquired=mutex.WaitOne(0);}catch(AbandonedMutexException){acquired=true;}
                    if(!acquired)throw new IOException("Проверка уже запущена.");
                    state.Begin(reader.ReadLine());
                    writer.WriteLine("OK");
                    for(;;)
                    {
                        string cmd=reader.ReadLine();
                        if(cmd==null)return;
                        if(cmd=="verify"){try{state.EnsureActive();writer.WriteLine("OK");}catch(IOException e){writer.WriteLine(e.Message);}continue;}
                        if(cmd=="restore"){state.Restore();writer.WriteLine("OK");return;}
                        if(cmd=="commit"){state.Commit();writer.WriteLine("OK");return;}
                        try {state.Start(cmd);}catch(Exception e){writer.WriteLine(e.Message.Replace('\r',' ').Replace('\n',' '));continue;}
                        writer.WriteLine("OK");
                    }
                }
                catch(Exception e)
                {
                    string msg=e.Message;
                    try{state.Restore();}catch(Exception restore){msg+=" Не удалось восстановить zapret. "+restore.Message;}
                    try{writer.WriteLine(msg.Replace('\r',' ').Replace('\n',' '));}catch(IOException){}
                }
                finally{try{state.Restore();}finally{if(acquired)mutex.ReleaseMutex();}}
            }
        }
    }

    internal sealed class StrategyState
    {
        string dir,bin;
        HashSet<string> allowed;
        ProcessStartInfo original;
        bool dirty;
        int active;
        static int[] Running()
        {
            var ids=new List<int>();
            foreach(var p in Process.GetProcesses())using(p){
                try{if(Core.IsZapretProc(p.ProcessName))ids.Add(p.Id);}catch(InvalidOperationException){}
            }
            return ids.ToArray();
        }
        string Image(int id)
        {
            using(var p=Process.GetProcessById(id)){
                string path=p.MainModule.FileName;
                if(!String.Equals(Path.GetDirectoryName(path),bin,StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Работает другая копия zapret. Закройте её перед тестом.");
                return path;
            }
        }
        public void Begin(string path)
        {
            if(String.IsNullOrEmpty(path)||!File.Exists(path))throw new IOException("Папка zapret не найдена.");
            dir=Path.GetDirectoryName(Path.GetFullPath(path));
            bin=Path.Combine(dir,"bin");
            allowed=new HashSet<string>(Directory.GetFiles(dir,"general*.bat").Select(f=>Path.GetFileName(f))
                .Where(f=>Regex.IsMatch(f,@"^general(?: \([a-z0-9 _.-]+\))?\.bat$",RegexOptions.IgnoreCase)),StringComparer.OrdinalIgnoreCase);
            if(!allowed.Contains(Path.GetFileName(path)))throw new IOException("Неизвестный формат стратегии.");
            var ids=Running();
            if(ids.Length>1)throw new IOException("Открыто несколько копий zapret. Оставьте одну.");
            if(ids.Length==0)return;
            active=ids[0];
            string exe=Image(active);
            using(var services=new ManagementObjectSearcher("SELECT Name FROM Win32_Service WHERE ProcessId="+active))
            using(var matches=services.Get())if(matches.Count>0)throw new IOException("Сначала отключите службу zapret. Тест её не изменяет.");
            using(var proc=new ManagementObject("Win32_Process.Handle='"+active+"'")){
                string cmd=proc["CommandLine"] as string;
                var m=Regex.Match(cmd??"", "^\\s*(?:\"[^\"]+\"|\\S+)\\s+(.+)$",RegexOptions.Singleline);
                if(!m.Success)throw new IOException("Не удалось сохранить параметры работающей стратегии. Проверка отменена.");
                original=new ProcessStartInfo(exe,m.Groups[1].Value){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=bin};
            }
        }
        void Stop()
        {
            if(active==0||!Running().Contains(active))return;
            Image(active);
            using(var p=Process.GetProcessById(active)){
                p.Kill();
                if(!p.WaitForExit(4500))throw new IOException("Не удалось остановить текущую стратегию.");
            }
            active=0;
        }
        public void Start(string bat)
        {
            if(!allowed.Contains(bat)||!File.Exists(Path.Combine(dir,bat)))throw new IOException("Стратегия недоступна в этой версии zapret.");
            if(Running().Any(id=>id!=active))throw new IOException("Запущена другая копия zapret.");
            dirty=true;
            Stop();
            var psi=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"cmd.exe"),"/d /s /c \"\""+bat+"\"\""){
                UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=dir};
            using(var p=Process.Start(psi)){
                if(!p.WaitForExit(15000)){p.Kill();throw new IOException("Запуск стратегии занял больше 15 секунд.");}
            }
            for(int i=0;i<50;i++){
                var ids=Running();
                if(ids.Length==1){Image(ids[0]);active=ids[0];Thread.Sleep(900);EnsureActive();return;}
                Thread.Sleep(100);
            }
            throw new IOException("Стратегия не запустилась. Проверьте файлы zapret и доступ к драйверу.");
        }
        public void EnsureActive(){
            if(active==0||!Running().Contains(active))throw new IOException("Процесс zapret завершился во время проверки.");
            Image(active);
        }
        public void Commit(){EnsureActive();dirty=false;}
        public void Restore()
        {
            if(!dirty)return;
            Stop();
            if(original!=null){
                if(Running().Length!=0)throw new IOException("Другая копия zapret мешает восстановлению.");
                using(var p=Process.Start(original)){
                    if(p.WaitForExit(800))throw new IOException("Прежняя стратегия не запустилась.");
                }
            }
            dirty=false;
        }
    }
}
