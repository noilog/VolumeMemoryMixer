using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

static class Updates {
    internal const string PackageName="VolumeMemoryMixer-win-x64.zip";
    internal const string Repo="https://github.com/noilog/VolumeMemoryMixer";
    internal static readonly Version Current=new Version(typeof(Updates).Assembly.GetName().Version.ToString(3));
    internal static readonly string Display=Current.ToString(3);
    public class Asset {
        public string name {get;set;}
        public string browser_download_url {get;set;}
        public string digest {get;set;}
    }
    public class Release {
        public bool draft {get;set;}
        public bool prerelease {get;set;}
        public string tag_name {get;set;}
        public Asset[] assets {get;set;}
    }
    internal sealed class Candidate {
        public Version Version;
        public string Tag,Name,Url,Digest;
        public bool Alpha;
        public string Label=>Version+(Alpha?" Alpha":"");
    }
    internal static Candidate Select(string json,Version current,bool alpha){
        var releases=new JavaScriptSerializer{MaxJsonLength=4194304}.Deserialize<Release[]>(json);
        Candidate best=null;
        foreach(var r in releases){
            if(r==null||r.draft)continue;
            var m=Regex.Match(r.tag_name??"", @"\Av?([0-9]+\.[0-9]+\.[0-9]+)(-alpha)?\z",RegexOptions.IgnoreCase);
            if(!m.Success||!Version.TryParse(m.Groups[1].Value,out var v))continue;
            bool pre=m.Groups[2].Success;
            if((pre&&!alpha)||(r.prerelease&&!pre)||v<current||(v==current&&(!alpha||pre)))continue;
            if(best!=null&&(best.Version>v||(best.Version==v&&(!best.Alpha||pre))))continue;
            // Keep downloads pinned to the selected tag and its digest.
            var name=r.assets?.Any(a=>a?.name==PackageName)==true
                ?PackageName:"VolumeMemoryMixer-"+v+(pre?"-Alpha":"")+"-win-x64.zip";
            string url=Repo+"/releases/download/"+r.tag_name+"/"+name;
            var asset=r.assets?.FirstOrDefault(a=>a?.name==name&&a.browser_download_url==url);
            if(!Regex.IsMatch(asset?.digest??"", @"\Asha256:[0-9a-fA-F]{64}\z"))continue;
            best=new Candidate{Version=v,Tag=r.tag_name,Alpha=pre,Name=name,Url=url,Digest=asset.digest};
        }
        return best;
    }
    internal static bool Notify(Candidate c,Preferences p,bool manual)=>
        c!=null&&(manual||(p.AutoUpdateCheck&&p.SkippedRelease!=c.Tag));

    static byte[] Get(string url,int limit){
        // Legacy .NET Framework defaults can omit TLS 1.2.
        if(ServicePointManager.SecurityProtocol!=SecurityProtocolType.SystemDefault)
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        var req=WebRequest.CreateHttp(url);
        req.UserAgent="VolumeMemoryMixer/"+Current;
        req.Timeout=20000;req.ReadWriteTimeout=20000;
        req.MaximumAutomaticRedirections=4;
        using(var resp=(HttpWebResponse)req.GetResponse()){
            if(resp.ResponseUri.Scheme!="https"||resp.StatusCode!=HttpStatusCode.OK||resp.ContentLength>limit)
                throw new InvalidDataException();
            using(var input=resp.GetResponseStream())
            using(var data=new MemoryStream()){
                byte[] block=new byte[32768];
                int n;
                while((n=input.Read(block,0,block.Length))!=0){
                    if(data.Length+n>limit)throw new InvalidDataException();
                    data.Write(block,0,n);
                }
                return data.ToArray();
            }
        }
    }
    internal static Candidate Latest(){
        var json=Get("https://api.github.com/repos/noilog/VolumeMemoryMixer/releases?per_page=30",4194304);
        return Select(Encoding.UTF8.GetString(json),Current,false);
    }
    internal static readonly string[] Files={"VolumeMemoryMixer.exe","使い方.txt","利用規約.txt"};
    internal static string Download(Candidate c){
        if(string.IsNullOrEmpty(c.Digest))throw new InvalidDataException();
        return Stage(c,Get(c.Url,33554432),Path.GetDirectoryName(Program.Exe));
    }
    internal static string Stage(Candidate c,byte[] data,string folder){
        using(var hash=SHA256.Create()){
            string actual="sha256:"+BitConverter.ToString(hash.ComputeHash(data)).Replace("-","");
            if(!string.Equals(actual,c.Digest,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
        }
        var dir=Directory.CreateDirectory(Path.Combine(folder,".vmm-"+Guid.NewGuid().ToString("N"))).FullName;
        try{
            using(var zip=new ZipArchive(new MemoryStream(data),ZipArchiveMode.Read)){
                if(zip.Entries.Count!=Files.Length)throw new InvalidDataException();
                foreach(var name in Files){
                    var item=zip.GetEntry(name);
                    if(item==null||item.Length<=0||item.Length>16777216)throw new InvalidDataException();
                    using(var input=item.Open())
                    using(var output=new FileStream(Path.Combine(dir,name),FileMode.CreateNew)){
                        var buffer=new byte[32768];int n;
                        while((n=input.Read(buffer,0,buffer.Length))>0){
                            if(output.Length+n>item.Length)throw new InvalidDataException();
                            output.Write(buffer,0,n);
                        }
                        if(output.Length!=item.Length)throw new InvalidDataException();
                    }
                }
            }
            var exe=AssemblyName.GetAssemblyName(Path.Combine(dir,Files[0]));
            if(exe.Name!="VolumeMemoryMixer"||exe.Version.ToString(3)!=c.Version.ToString())throw new InvalidDataException();
            return dir;
        }catch{Clean(dir);throw;}
    }
    internal static void Clean(string dir){
        try{foreach(var name in Files)File.Delete(Path.Combine(dir,name));Directory.Delete(dir);}
        catch(IOException){}catch(UnauthorizedAccessException){}
    }
    // Rename the running binary on its own volume. Keep original files until launch succeeds.
    internal static void Install(string dir,string exe,Action launch){
        string home=Path.GetDirectoryName(exe);
        if(!string.Equals(Path.GetFileName(exe),Files[0],StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
        var undo=new System.Collections.Generic.Stack<Action>();
        try{
            foreach(string name in Files.Reverse()){
                string src=Path.Combine(dir,name),dst=name==Files[0]?exe:Path.Combine(home,name),bak=src+".previous";
                if(File.Exists(dst)){
                    File.Move(dst,bak);
                    undo.Push(()=>File.Move(bak,dst));
                }
                File.Move(src,dst);
                undo.Push(()=>File.Move(dst,src));
            }
            launch();
        }catch{
            Exception failure=null;
            while(undo.Count>0){
                try{undo.Pop()();}catch(Exception e){failure=e;}
            }
            if(failure!=null)throw new RestoreFailedException(dir,failure);
            throw;
        }
    }
    internal sealed class RestoreFailedException:IOException {
        internal RestoreFailedException(string dir,Exception inner):base(Lang.CouldNotRestoreThePrevious+dir,inner){}
    }

    // The old process owns the rollback until the new UI and audio worker are ready.
    internal static string Channel(Guid id)=>@"Local\VMM.Update."+id.ToString("N");
    internal static void StartVerified(string exe,Guid id,int timeout=30000,string mode="/tray /updated"){
        string channel=Channel(id);
        using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,channel,out bool created))
        using(var commit=new EventWaitHandle(false,EventResetMode.ManualReset,channel+".commit",out bool fresh)){
            if(!created||!fresh)throw new IOException();
            var info=new ProcessStartInfo(exe,mode+" /handoff="+id.ToString("N")){UseShellExecute=false,CreateNoWindow=true};
            using(var child=Process.Start(info)){
                if(child==null)throw new IOException();
                var timer=Stopwatch.StartNew();
                try{
                    while(!ready.WaitOne(100)){
                        if(child.HasExited)throw new IOException(Lang.TheNewVersionQuitDuring);
                        if(timer.ElapsedMilliseconds>=timeout)throw new TimeoutException();
                    }
                    if(child.WaitForExit(1000))throw new IOException(Lang.TheNewVersionQuitJust);
                    commit.Set();
                }catch{
                    if(!child.HasExited){
                        try{child.Kill();}catch(InvalidOperationException){}
                        if(!child.WaitForExit(5000))throw new IOException();
                    }
                    throw;
                }
            }
        }
    }
    internal static Guid Handoff(string[] args){
        string arg=args.FirstOrDefault(x=>x.StartsWith("/handoff=",StringComparison.Ordinal));
        return arg!=null&&Guid.TryParseExact(arg.Substring(9),"N",out var id)?id:Guid.Empty;
    }
    internal static void Confirm(string exe,Guid id){
        string channel=Channel(id);
        if(!EventWaitHandle.TryOpenExisting(channel,out var ready))return;
        using(ready){
            if(!EventWaitHandle.TryOpenExisting(channel+".commit",out var commit))return;
            using(commit){
                ready.Set();
                if(!commit.WaitOne(10000))return;
            }
        }
        // Only remove this transaction's backups, once the old executable is unlocked.
        string dir=Path.Combine(Path.GetDirectoryName(exe),".vmm-"+id.ToString("N"));
        for(int i=0;i<40;i++){
            try{
                if(!Directory.Exists(dir)||(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)return;
                foreach(var name in Files)File.Delete(Path.Combine(dir,name+".previous"));
                Directory.Delete(dir);return;
            }catch(IOException){}catch(UnauthorizedAccessException){}
            Thread.Sleep(250);
        }
    }
}

partial class Program {
    DispatcherTimer updateTimer;
    string pendingInstall;
    Guid handoff;
    void FinishInstall(){
        if(pendingInstall==null)return;
        try{
            if(worker.IsAlive||engine.View.SaveFailed)throw new IOException();
            var id=Guid.ParseExact(Path.GetFileName(pendingInstall).Substring(5),"N");
            Updates.Install(pendingInstall,Exe,()=>Updates.StartVerified(Exe,id));
        }catch(Updates.RestoreFailedException e){
            MessageBox.Show(e.Message,NameText);
        }catch(Exception){
            Updates.Clean(pendingInstall);
            try{
                using(var old=Process.Start(new ProcessStartInfo(Exe,"/tray /rollback"){UseShellExecute=false})){
                    if(old==null)throw new IOException();
                }
            }catch(Exception){
                MessageBox.Show(Lang.UpdateFailedPleaseStartThe+Exe,NameText);
            }
        }
    }
    bool checking;
    void StartUpdateTimer(){
        updateTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(30)};
        updateTimer.Tick+=(s,e)=>{
            if(guide!=null)return;
            updateTimer.Interval=TimeSpan.FromHours(24);
            if(engine.View.Settings.AutoUpdateCheck)CheckRelease(false);
        };
        updateTimer.Start();
    }
    async void CheckRelease(bool manual){
        if(checking){if(manual)MessageBox.Show(Lang.AlreadyCheckingOrDownloadingAn,NameText);return;}
        checking=true;
        bool installing=false;
        string staged=null;
        Window progress=null;
        try{
            if(manual)progress=ProgressWindow(Lang.CheckingGithubForUpdates);
            var c=await Task.Run(()=>Updates.Latest());
            progress?.Close();progress=null;
            if(closing)return;
            if(c==null){if(manual)MessageBox.Show(Lang.YouAreUpToDate+Updates.Display,NameText);return;}
            if(!Updates.Notify(c,engine.View.Settings,manual))return;
            var dialog=new UpdatePrompt(c.Label);
            if(manual&&options!=null&&options.IsVisible)dialog.Owner=options;
            dialog.ShowDialog();
            if(closing)return;
            if(dialog.Skip){engine.Edit(p=>p.SkippedRelease=c.Tag);return;}
            if(dialog.DialogResult!=true)return;
            installing=true;
            progress=ProgressWindow(Lang.DownloadingAndVerifyingTheUpdate);
            staged=await Task.Run(()=>Updates.Download(c));
            progress.Close();progress=null;
            if(closing)return;
            if(engine.View.SaveFailed)throw new IOException();
            pendingInstall=staged;
            staged=null;
            Quit();
        }catch(Exception ex){
            progress?.Close();
            if(!closing&&(manual||installing)){
                var error=ex as WebException;
                bool unavailable=(error?.Response as HttpWebResponse)?.StatusCode==HttpStatusCode.NotFound;
                error?.Response?.Dispose();
                MessageBox.Show(installing?Lang.UpdateFailedCheckThePackage:
                    unavailable?Lang.NoReleaseInformationIsAvailable:Lang.CouldNotCheckGithubFor,NameText);
            }else (ex as WebException)?.Response?.Dispose();
        }finally{
            if(staged!=null)Updates.Clean(staged);
            checking=false;
        }
    }
    static Window ProgressWindow(string text){
        var label=UI.Text(text,15);
        label.Margin=new Thickness(24);
        var window=new Window{Content=label,Title=NameText,Background=UI.Bg,ShowActivated=false,
            WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.WidthAndHeight,
            WindowStartupLocation=WindowStartupLocation.CenterScreen,ShowInTaskbar=false};
        window.Show();return window;
    }
}

sealed class UpdatePrompt:Window {
    internal bool Skip;
    internal UpdatePrompt(string next){
        Title=Lang.VolumeMemoryMixerUpdate;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        SizeToContent=SizeToContent.WidthAndHeight;ResizeMode=ResizeMode.NoResize;
        FontFamily=new System.Windows.Media.FontFamily("Yu Gothic UI");Background=UI.Bg;
        new ThemedTitleBar(this);
        var panel=new StackPanel{Margin=new Thickness(24)};
        Content=panel;
        var heading=UI.Text(Lang.AnUpdateIsAvailable,21);heading.FontWeight=FontWeights.SemiBold;
        panel.Children.Add(heading);
        var versions=UI.Text(Updates.Display+"   →   "+next,16,UI.Accent);
        versions.Margin=new Thickness(0,10,0,18);panel.Children.Add(versions);
        panel.Children.Add(UI.Text(Lang.DownloadAndInstallNow,16));
        var note=UI.Text(Lang.VmmWillRestartVolumeProtection,13,UI.Sub);
        note.Margin=new Thickness(0,6,0,22);panel.Children.Add(note);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal};
        panel.Children.Add(buttons);
        Add(buttons,Lang.SkipThisVersion,182,()=>{Skip=true;DialogResult=false;});
        Add(buttons,Lang.No,94,()=>DialogResult=false).IsCancel=true;
        Add(buttons,Lang.Yes,94,()=>DialogResult=true,true);
    }
    static Button Add(Panel panel,string label,int width,Action click,bool primary=false){
        var b=UI.Button(UI.Text(label,14,primary?UI.Bg:UI.Ink),label,click,width);
        b.Height=38;b.Background=primary?UI.Accent:UI.Panel;
        if(panel.Children.Count>0)b.Margin=new Thickness(10,0,0,0);
        panel.Children.Add(b);return b;
    }
}
