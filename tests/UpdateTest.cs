#if TEST
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Linq;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

static class UpdateTest {
    static void Require(bool pass,[System.Runtime.CompilerServices.CallerLineNumber]int line=0){if(!pass)throw new Exception("update test failed at "+line);}
    public static void Run(string dir){
        string tag="v"+Updates.Current+"-alpha",name=Updates.PackageName;
        var root=AppDomain.CurrentDomain.BaseDirectory;
        var bytes=File.ReadAllBytes(Path.Combine(File.Exists(Path.Combine(root,name))?root:Path.GetFullPath(Path.Combine(root,"..")),name));
        string digest;
        using(var h=SHA256.Create())digest="sha256:"+BitConverter.ToString(h.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
        var asset=new Updates.Asset{name=name,digest=digest,browser_download_url=Updates.Repo+"/releases/download/"+tag+"/"+name};
        var r=new Updates.Release{tag_name=tag,prerelease=true,assets=new[]{asset}};
        var list=new[]{new Updates.Release{tag_name="v4.0.0",draft=true},r,new Updates.Release{tag_name="v2.0.9-alpha"}};
        var json=new JavaScriptSerializer().Serialize(list);
        var old=new Version(0,9,9);
        var c=Updates.Select(json,old,true);
        Require(c.Tag==tag&&c.Name==name&&c.Digest==digest&&Updates.Select(json,Updates.Current,true)==null);
        var legacy="VolumeMemoryMixer-"+Updates.Current+"-Alpha-win-x64.zip";
        Require(Updates.Select(json.Replace(name,legacy),old,true).Name==legacy);
        var fixedAsset=new JavaScriptSerializer().Serialize(asset);
        var both=json.Replace(fixedAsset,fixedAsset.Replace(name,legacy)+","+fixedAsset);
        Require(Updates.Select(both,old,true).Name==name);
        Require(Updates.Select(both.Replace("/"+tag+"/"+name,"/latest/"+name),old,true)==null);
        Require(Updates.Select(json,old,false)==null);
        Require(Updates.Select("[{\"tag_name\":\"v2.0.32\"}]",c.Version,true)==null);
        r.prerelease=false;
        var stable=new JavaScriptSerializer().Serialize(list).Replace("-alpha","").Replace("-Alpha","");
        Require(Updates.Select(stable,c.Version,true)!=null); Require(Updates.Select(stable,old,false)!=null); Require(Updates.Select(stable,c.Version,false)==null);
        foreach(var invalid in new[]{"","sha256:123","sha256:"+new string('z',64)})
            Require(Updates.Select(json.Replace(digest,invalid),old,true)==null);
        Require(Updates.Select(json.Replace("https://github.com","https://example.org"),old,true)==null);
        Require(Updates.Select(json.Replace("win-x64.zip","other.zip"),old,true)==null);
        Require(Updates.Select("[{\"tag_name\":\"v3.0.0\",\"assets\":[]},"+json.Substring(1),old,true).Tag==tag);
        var p=new Preferences();
        Require(Updates.Notify(c,p,false));
        p.SkippedRelease=tag;
        var path=Path.Combine(dir,"settings.xml");p.Save(path);p=Preferences.Read(path);
        Require(!Updates.Notify(c,p,false)&&Updates.Notify(c,p,true));
        p.SkippedRelease="v2.0.31-alpha";Require(Updates.Notify(c,p,false));
        p.AutoUpdateCheck=false;Require(!Updates.Notify(c,p,false)&&Updates.Notify(c,p,true));
        bytes[0]^=1;
        try{Updates.Stage(c,bytes,dir);throw new Exception("bad digest accepted");}catch(InvalidDataException){}
        bytes[0]^=1;
        var stage=Updates.Stage(c,bytes,dir);
        foreach(var f in Updates.Files)File.WriteAllText(Path.Combine(dir,f),"original");
        string exe=Path.Combine(dir,Updates.Files[0]);
        try{Updates.Install(stage,exe,()=>{throw new InvalidOperationException();});throw new Exception("rollback");}catch(InvalidOperationException){}
        Require(Updates.Files.All(f=>File.ReadAllText(Path.Combine(dir,f))=="original"));
        bool started=false;
        File.Copy(typeof(UpdateTest).Assembly.Location,exe,true);
        using(var active=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe,"running-test"){UseShellExecute=false,CreateNoWindow=true})){
            System.Threading.Thread.Sleep(200);
            Require(!active.HasExited);
            Updates.Install(stage,exe,()=>started=true);
            Require(active.WaitForExit(5000)&&active.ExitCode==0);
        }
        Require(started&&System.Reflection.AssemblyName.GetAssemblyName(exe).Version.ToString(3)==Updates.Current.ToString());
        Console.WriteLine("PASS: release selection, skip, persistence, digest, ZIP, rollback and install");
        var home=Directory.CreateDirectory(Path.Combine(dir,"handoff")).FullName;
        var id=Guid.NewGuid();
        var staged=Directory.CreateDirectory(Path.Combine(home,".vmm-"+id.ToString("N"))).FullName;
        var target=Path.Combine(home,Updates.Files[0]);
        foreach(string f in Updates.Files){
            File.WriteAllText(Path.Combine(home,f),"old");
            if(f==Updates.Files[0])File.Copy(typeof(UpdateTest).Assembly.Location,Path.Combine(staged,f));
            else File.WriteAllText(Path.Combine(staged,f),"new");
        }
        foreach(string mode in new[]{"exit","crash","stall"}){
            bool failed=false;
            try{Updates.Install(staged,target,()=>Updates.StartVerified(target,id,mode=="stall"?600:5000,"update-child "+mode));}
            catch(IOException){failed=mode!="stall";}
            catch(TimeoutException){failed=mode=="stall";}
            Require(failed&&Updates.Files.All(f=>File.ReadAllText(Path.Combine(home,f))=="old"));
            Console.WriteLine("PASS: rollback "+mode);
        }
        File.Copy(typeof(UpdateTest).Assembly.Location,target,true);
        using(var oldProcess=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target,"running-test"){UseShellExecute=false,CreateNoWindow=true})){
            System.Threading.Thread.Sleep(200);
            Require(!oldProcess.HasExited);
            Updates.Install(staged,target,()=>Updates.StartVerified(target,id,5000,"update-child success"));
            Require(oldProcess.WaitForExit(5000)&&oldProcess.ExitCode==0);
        }
        Require(System.Threading.SpinWait.SpinUntil(()=>!Directory.Exists(staged),5000));
        Require(File.ReadAllText(Path.Combine(home,Updates.Files[1]))=="new");
        Console.WriteLine("PASS: startup confirmation and cleanup");
        UI.Palette(0);
        for(int i=0;i<3;i++){
            var prompt=new UpdatePrompt("2.0.34 Alpha");
            var buttons=(Panel)((Panel)prompt.Content).Children[4];
            prompt.ContentRendered+=(s,e)=>{
                ((Button)buttons.Children[i]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            };
            Require(prompt.ShowDialog()==(i==2)&&prompt.Skip==(i==0));
        }
        Console.WriteLine("PASS: three choices");
    }
}
#endif
