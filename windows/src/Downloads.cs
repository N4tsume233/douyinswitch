using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace DouyinSwitch
{
    static class ShareLinks
    {
        static readonly Regex Link = new Regex(@"https?://[^\s<>，。；、！）】,;""'（）]+",RegexOptions.IgnoreCase);
        public static Uri Parse(string text) { return Extract(text).FirstOrDefault(); }

        // Persist the work address only. Share parameters and clipboard text stay out of the queue.
        public static IEnumerable<Uri> Extract(string text)
        {
            foreach(Match match in Link.Matches(text??"")){
                Uri u;
                if(!Uri.TryCreate(match.Value.TrimEnd(')',']','.', '!', '?'),UriKind.Absolute,out u) ||
                    u.Scheme!=Uri.UriSchemeHttps || !u.IsDefaultPort || u.UserInfo.Length!=0) continue;
                string path=u.AbsolutePath.TrimEnd('/');
                if(u.Host=="v.douyin.com" && Regex.IsMatch(path,@"^/[A-Za-z0-9_-]{1,128}$"))
                    yield return new Uri("https://v.douyin.com"+path+"/");
                else if((u.Host=="www.douyin.com" || u.Host=="douyin.com") &&
                        Regex.IsMatch(path,@"^/(video|note)/[0-9]{1,32}$"))
                    yield return new Uri("https://www.douyin.com"+path);
            }
        }
    }

    enum DownloadState { Waiting, Active, Saved, Failed, Cancelled }
    sealed class DownloadItem
    {
        public string Url {get;set;}
        public string Folder {get;set;}
        public string FileName {get;set;}
        public string Error {get;set;}
        public DownloadState State {get;set;}
        [ScriptIgnore] public DownloadProgress Progress = new DownloadProgress();
        [ScriptIgnore] public string Label {
            get { return string.IsNullOrEmpty(FileName) ? Url.Substring(8) : Path.GetFileName(FileName); }
        }
    }

    sealed class DownloadProgress
    {
        public int Percent=-1;
        public string Speed="", Eta="";
        public static DownloadProgress Parse(string line)
        {
            if(line==null || !line.StartsWith("DS_PROGRESS|",StringComparison.Ordinal))return null;
            var parts=line.Split('|');
            if(parts.Length!=4)return null;
            var value=new DownloadProgress();
            double number;
            if(double.TryParse(parts[1].Trim().TrimEnd('%'),NumberStyles.Float,CultureInfo.InvariantCulture,out number)
                && number>=0 && number<=100)value.Percent=(int)number;
            value.Speed=parts[2].Trim();
            if(value.Speed=="NA" || value.Speed.Contains("Unknown"))value.Speed="";
            value.Eta=parts[3].Trim();
            if(value.Eta=="NA" || value.Eta=="Unknown")value.Eta="";
            return value;
        }
    }

    sealed class DownloadWorker
    {
        readonly string program;
        public DownloadWorker(string executable){program=executable;}
        static string Quote(string value){
            if(value.Contains("\""))throw new IOException("文件路径无效。");
            return "\""+value.TrimEnd('\\')+(value.EndsWith("\\",StringComparison.Ordinal)?"\\\\":"")+"\"";
        }
        internal static string Arguments(DownloadItem item,string cookies)
        {
            return "--ignore-config --no-playlist --no-simulate --socket-timeout 20 --retries 1 --no-mtime --continue --no-overwrites --encoding utf-8 -f b --windows-filenames "+
                "--newline --progress --progress-delta 0.4 --color never --progress-template "+
                "\"download:DS_PROGRESS|%(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s\" "+
                "--print \"after_move:DS_FILE|%(filepath)s\" -P "+Quote(item.Folder)+
                (string.IsNullOrEmpty(cookies)?"":" --cookies "+Quote(cookies))+" -- "+Quote(item.Url);
        }

        // A bundled yt-dlp can spawn a child process. Only terminate this task's process group.
        [DllImport("kernel32.dll",SetLastError=true)] static extern IntPtr CreateJobObject(IntPtr attributes,string name);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool TerminateJobObject(IntPtr job,uint code);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

        public string Run(DownloadItem item,string cookies,CancellationToken token,IProgress<DownloadProgress> progress)
        {
            token.ThrowIfCancellationRequested();
            if(!File.Exists(program))throw new IOException("请把安装包里的 yt-dlp.exe 放在主程序旁边。");
            if(!Directory.Exists(item.Folder))throw new IOException("找不到保存目录，请检查磁盘或重新添加任务。");
            if(!string.IsNullOrEmpty(cookies) && !File.Exists(cookies))throw new IOException("Cookie 文件不可用，请重新选择或清除。");
            var info=new ProcessStartInfo(program,Arguments(item,cookies)){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
                StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
            };
            info.EnvironmentVariables["PYTHONIOENCODING"]="utf-8";
            using(var process=new Process{StartInfo=info}){
                string file=null,error="";
                DataReceivedEventHandler receive=(sender,args)=>{
                    var line=args.Data;
                    if(string.IsNullOrEmpty(line))return;
                    var sample=DownloadProgress.Parse(line);
                    if(sample!=null)progress.Report(sample);
                    else if(line.StartsWith("DS_FILE|",StringComparison.Ordinal))file=line.Substring(8);
                    else if(line.StartsWith("ERROR:",StringComparison.OrdinalIgnoreCase))error=line;
                };
                process.OutputDataReceived+=receive;
                process.ErrorDataReceived+=receive;
                var job=CreateJobObject(IntPtr.Zero,null);
                try{
                    process.Start();
                    bool grouped=job!=IntPtr.Zero && AssignProcessToJobObject(job,process.Handle);
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    var clock=Stopwatch.StartNew();
                    while(!process.WaitForExit(150)){
                        if(!token.IsCancellationRequested && clock.Elapsed.TotalMinutes<60)continue;
                        if(!grouped || !TerminateJobObject(job,1)){
                            try{process.Kill();}catch(InvalidOperationException){}
                        }
                        process.WaitForExit(4000);
                        token.ThrowIfCancellationRequested();
                        throw new IOException("任务超时，请检查网络后重试。");
                    }
                    process.WaitForExit();
                    if(process.ExitCode==0 && !string.IsNullOrEmpty(file) && File.Exists(file))return Path.GetFullPath(file);
                    token.ThrowIfCancellationRequested();
                    if(error.IndexOf("cookie",StringComparison.OrdinalIgnoreCase)>=0 || error.Contains("403"))
                        throw new IOException("抖音要求登录或拒绝请求，请选择有效的本地 Cookie 文件后重试。");
                    if(!string.IsNullOrEmpty(cookies))error=error.Replace(cookies,"[Cookie 文件]");
                    if(error.Length==0)throw new IOException("未找到下载结果，请检查作品是否可访问。");
                    error=Regex.Replace(error,@"https?://\S+","[链接]");
                    throw new IOException(error.Substring(0,Math.Min(300,error.Length)));
                } finally {if(job!=IntPtr.Zero)CloseHandle(job);}
            }
        }
    }

    // Queue mutations and callbacks run on the WinForms thread. Only the process runs in the background.
    sealed class DownloadQueue
    {
        const string Store="download-queue";
        public readonly List<DownloadItem> Items=new List<DownloadItem>();
        public event Action Changed=delegate{};
        public event Action ProgressChanged=delegate{};
        public event Action<int,int> Finished=delegate{};
        public bool Paused {get;private set;}
        public bool Busy {get;private set;}
        public bool Stopping {get{return cancel!=null && cancel.IsCancellationRequested;}}
        public string StorageError {get;private set;}
        public string Cookies;
        public int Waiting {get{return Items.Count(i=>i.State==DownloadState.Waiting);}}
        public bool CanToggle {get{return !Stopping && (Busy || Waiting>0);}}
        public string Status {
            get {
                if (Stopping) return "正在停止下载";
                if (Paused) return "已暂停  ·  "+Waiting+" 项";
                if (!Busy) return "";
                var job=Items.FirstOrDefault(i=>i.State==DownloadState.Active);
                return job!=null && job.Progress.Percent>=0 ? "下载中  "+job.Progress.Percent+"%" : "正在下载";
            }
        }
        readonly DownloadWorker worker;
        readonly JavaScriptSerializer serializer=new JavaScriptSerializer{MaxJsonLength=16*1024*1024};
        CancellationTokenSource cancel;
        bool removeActive;
        int saved,failed;

        public DownloadQueue(DownloadWorker worker)
        {
            this.worker=worker;
            try{
                var jobs=serializer.Deserialize<List<DownloadItem>>(Preferences.Read(Store,"[]"));
                foreach(var i in jobs??new List<DownloadItem>()){
                    if(i==null || string.IsNullOrWhiteSpace(i.Folder) || !Path.IsPathRooted(i.Folder) ||
                       !Enum.IsDefined(typeof(DownloadState),i.State))continue;
                    var url=ShareLinks.Parse(i.Url);
                    if(url==null || url.AbsoluteUri!=i.Url)continue;
                    if(i.State==DownloadState.Saved && (string.IsNullOrWhiteSpace(i.FileName) ||
                       i.FileName.IndexOfAny(Path.GetInvalidPathChars())>=0 || !Path.IsPathRooted(i.FileName))) continue;
                    if(i.State==DownloadState.Active)i.State=DownloadState.Waiting;
                    Items.Add(i);
                }
                Paused=Waiting>0;
            }catch(Exception){StorageError="无法读取上次的下载记录。";}
        }
        void Save()
        {
            try{
                Preferences.WriteAtomic(Store,serializer.Serialize(Items));
                StorageError=null;
            }catch(Exception e){StorageError="无法保存队列："+e.Message;}
            Changed();
        }
        public int Add(IEnumerable<Uri> urls,string folder)
        {
            var existing=new HashSet<string>(Items.Where(i=>i.State==DownloadState.Waiting || i.State==DownloadState.Active ||
                (i.State==DownloadState.Saved && File.Exists(i.FileName) && string.Equals(i.Folder,folder,StringComparison.OrdinalIgnoreCase))).Select(i=>i.Url));
            int count=0;
            foreach(var url in urls){
                if(!existing.Add(url.AbsoluteUri))continue;
                Items.Add(new DownloadItem{Url=url.AbsoluteUri,Folder=folder});count++;
            }
            if(count>0){Save();Pump();}
            return count;
        }
        public void TogglePause()
        {
            if(!CanToggle)return;
            Paused=!Paused;
            if(Paused && cancel!=null)cancel.Cancel();
            Save();Pump();
        }
        public void Cancel(DownloadItem item)
        {
            if(item.State==DownloadState.Active && cancel!=null){removeActive=true;cancel.Cancel();}
            else if(item.State==DownloadState.Waiting)item.State=DownloadState.Cancelled;
            if(!Busy && Waiting==0)Paused=false;
            Save();
        }
        public void Retry(IEnumerable<DownloadItem> jobs)
        {
            var queued=new HashSet<string>(Items.Where(i=>i.State==DownloadState.Active || i.State==DownloadState.Waiting).Select(i=>i.Url));
            foreach(var i in jobs){
                if(i.State!=DownloadState.Cancelled && i.State!=DownloadState.Failed)continue;
                if(!queued.Add(i.Url))continue;
                i.State=DownloadState.Waiting;i.Error=null;i.Progress=new DownloadProgress();
            }
            Save();Pump();
        }
        public static bool CanClear(DownloadItem item)
        {
            return item.State==DownloadState.Saved || item.State==DownloadState.Cancelled || item.State==DownloadState.Failed;
        }
        public void Clear(IEnumerable<DownloadItem> jobs)
        {
            var selected=new HashSet<DownloadItem>(jobs);
            Items.RemoveAll(i=>selected.Contains(i) && CanClear(i));
            Save();
        }
        async void Pump()
        {
            if(Busy || Paused || Waiting==0)return;
            Busy=true;
            try{
                DownloadItem item;
                while(!Paused && (item=Items.FirstOrDefault(x=>x.State==DownloadState.Waiting))!=null){
                    removeActive=false;
                    var current=item;
                    var source=cancel=new CancellationTokenSource();
                    var cookies=Cookies;
                    var progress=new Progress<DownloadProgress>(p=>{
                        if(cancel!=source || source.IsCancellationRequested)return;
                        current.Progress=p;ProgressChanged();
                    });
                    current.State=DownloadState.Active;Save();
                    try{
                        current.FileName=await Task.Run(()=>worker.Run(current,cookies,source.Token,progress));
                        current.State=DownloadState.Saved;saved++;
                        Preferences.Record("作品下载","已保存："+current.FileName);
                    }catch(OperationCanceledException){
                        current.State=removeActive?DownloadState.Cancelled:DownloadState.Waiting;
                    }catch(Exception ex){
                        current.State=DownloadState.Failed;current.Error=ex.Message;failed++;
                        Preferences.Record("作品下载","下载失败："+ex.Message);
                    }finally{cancel=null;source.Dispose();Save();}
                }
            }finally{
                Busy=false;
                if(Waiting==0){
                    Paused=false;
                    int good=saved,bad=failed;saved=failed=0;
                    if(good+bad>0)Finished(good,bad);
                }
                Changed();
            }
        }
    }
}
