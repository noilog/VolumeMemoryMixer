using System;
using System.IO;
using System.Xml;
using System.Xml.Serialization;
using System.Collections.Generic;
using System.Linq;

public class Rule {
    public string Key,Device,App;
    public int Cap=100,Saved=-1,Background=100;
    public bool Memory;
    internal string AppLabel=>Key!=null&&Key.EndsWith("|system",StringComparison.Ordinal)?Lang.SystemSounds:App;
    public Rule Copy()=> (Rule)MemberwiseClone();
    public bool Enabled=>Cap<100||Memory||Background<100;
}
public class AppAlias {
    public string Identity,Label;
}
public class Preferences {
    public bool AutoUpdateCheck=true;
    public string SkippedRelease="";
    public bool GuideSeen;
    public bool TrayHintSeen;
    public bool ShowTips=true;
    public int NameMode;
    public List<AppAlias> Aliases=new List<AppAlias>();
    // Audio keys are endpoint|identity. Only the display name follows the app across outputs.
    static string AppId(string key)=>key.Substring(key.IndexOf('|')+1);
    public string DisplayName(string key,string fallback){
        if(Aliases.Count==0||string.IsNullOrEmpty(key))return fallback;
        string id=AppId(key);
        return Aliases.FirstOrDefault(a=>a.Identity==id)?.Label??fallback;
    }
    public void Rename(string key,string label){
        string id=AppId(key);
        Aliases.RemoveAll(a=>a.Identity==id);
        if(!string.IsNullOrWhiteSpace(label))Aliases.Add(new AppAlias{Identity=id,Label=label.Trim()});
    }
    public int TrayStyle=2;
    public List<Rule> Rules=new List<Rule>();
    public List<string> Hidden=new List<string>();
    public List<string> Folded=new List<string>();
    public List<string> Order=new List<string>();
    public List<string> TrayPins=new List<string>();
    public int Language=0;
    public int Initial=100,LastInitial=30,Step=2,Theme=0,MixerSize=1;
    public bool Wheel=true,BarWheel=true,Pin,Shortcut=false,DefaultMemory=true;
    public double Left=-99999,Top,Width=800,Height=460;
    static readonly XmlSerializer xml=new XmlSerializer(typeof(Preferences));
    public Preferences Copy(){
        var copy=(Preferences)MemberwiseClone();
        copy.Aliases=Aliases.Select(a=>new AppAlias{Identity=a.Identity,Label=a.Label}).ToList();
        copy.Rules=Rules.Select(r=>r.Copy()).ToList();
        copy.Hidden=Hidden.ToList();copy.Folded=Folded.ToList();copy.Order=Order.ToList();copy.TrayPins=TrayPins.ToList();
        return copy;
    }
    public Rule Get(string key)=>Rules.FirstOrDefault(r=>r.Key==key);
    internal void Forget(HashSet<string> keys,bool removeRules){
        if(removeRules){
            var ids=new HashSet<string>(keys.Select(AppId));
            Rules.RemoveAll(r=>keys.Contains(r.Key));
            ids.ExceptWith(Rules.Select(r=>AppId(r.Key)));
            Aliases.RemoveAll(a=>ids.Contains(a.Identity));
        }else{
            foreach(var r in Rules)if(keys.Contains(r.Key))r.Saved=-1;
        }
    }
    public Rule NewRule(string key,string device,string app,bool identifiable=true)=>
        new Rule{Key=key,Device=device,App=app,Memory=identifiable&&DefaultMemory};
    // XmlSerializer silently keeps field defaults for absent elements.
    static void RequireOnce(XmlNode parent,string name){
        var fields=parent.SelectNodes(name);
        if(fields.Count!=1||string.IsNullOrWhiteSpace(fields[0].InnerText))
            throw new InvalidDataException(Lang.MissingEmptyOrDuplicateSetting+name);
    }
    public static Preferences Read(string path){
        using(var reader=XmlReader.Create(path,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=4000000})){
            // A well-formed but empty Preferences element would silently reset every rule.
            var doc=new XmlDocument{XmlResolver=null};
            doc.Load(reader);
            if(doc.SelectNodes("/Preferences/Rules").Count!=1)
                throw new InvalidDataException(Lang.MissingOrDuplicateVolumeSettings);
            // Support the legacy Rules-only export without global defaults or attenuation.
            var root=doc.DocumentElement;
            if(root["Language"]!=null)RequireOnce(root,"Language");
            bool legacy=root.ChildNodes.OfType<XmlElement>().Count()==1;
            if(!legacy){
                RequireOnce(root,"Initial");
                RequireOnce(root,"DefaultMemory");
            }
            foreach(var entry in root["Rules"].ChildNodes.OfType<XmlElement>()){
                if(entry.Name!="Rule"||entry.NamespaceURI!="")
                    throw new InvalidDataException(Lang.UnknownEntryInVolumeSettings);
                RequireOnce(entry,"Key");
                RequireOnce(entry,"Cap");
                RequireOnce(entry,"Saved");
                RequireOnce(entry,"Memory");
                if(!legacy||entry["Background"]!=null)RequireOnce(entry,"Background");
            }
            Preferences p;
            using(var nodes=new XmlNodeReader(doc))p=(Preferences)xml.Deserialize(nodes);
            if(p.Language<0||p.Language>2||p.TrayStyle<0||p.TrayStyle>=TrayArt.Titles.Length||p.MixerSize<0||p.MixerSize>2||p.Initial<0||p.Initial>100||p.LastInitial<0||p.LastInitial>99||p.Step<1||p.Step>10||p.Theme<0||p.Theme>4||
                !(p.Width>=360&&p.Width<=20000&&p.Height>=180&&p.Height<=20000)||
                ! (Math.Abs(p.Left)<1000000&&Math.Abs(p.Top)<1000000)||
                p.NameMode<0||p.NameMode>2||p.Aliases.Any(a=>a==null||string.IsNullOrEmpty(a.Identity)||string.IsNullOrWhiteSpace(a.Label)||a.Label.Length>64||a.Label.Any(char.IsControl))||
                p.Aliases.GroupBy(a=>a.Identity).Any(g=>g.Count()>1)||
                p.Rules.Any(r=>r==null||string.IsNullOrEmpty(r.Key)||r.Cap<0||r.Cap>100||r.Saved< -1||r.Saved>100||r.Background<0||r.Background>100)||
                p.Rules.GroupBy(r=>r.Key).Any(g=>g.Count()>1))throw new InvalidDataException(Lang.InvalidSettings);
            return p;
        }
    }
    public void Save(string path){Write(path,null);}
    internal void Write(string path,string previous){
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var file=File.Create(tmp)){xml.Serialize(file,this);file.Flush(true);}
            Read(tmp);
            if(File.Exists(path))File.Replace(tmp,path,previous);else File.Move(tmp,path);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}
class StreamState {
    internal const int ResetGuardMs=500;
    internal bool InResetGuard(long now)=>now-Start<ResetGuardMs;
    public bool Forgotten;
#if TEST
    public int TraceId;
#endif
    public long Start;
    public int Normal=-1,Last=-1;
    public bool Dimmed;
    public int Decide(Rule rule,int value,long now,bool background,int manual,int initial,bool paused,out string reason){
        reason=null;
        bool first=Normal<0;
        if(first)Start=now;
        int cap=paused?100:rule.Cap;
        if(manual>=0)Forgotten=false;
        bool memory=!paused&&rule.Memory&&!Forgotten;
        bool drift=value!=Last;
        bool restore=memory&&rule.Saved>=0&&(first||(drift&&value==100&&InResetGuard(now)));
        bool abnormal=value>cap;
        int target;
        if(manual>=0)target=manual;
        else if(restore)target=rule.Saved;
        else if(first&&!paused&&rule.Cap==100&&rule.Background==100&&rule.Saved<0)target=Math.Min(initial,value);
        else if(!first&&(!drift||Dimmed))target=Normal;
        else target=value;
        Normal=Math.Min(cap,target);
        // Never save a reset or a temporary attenuation over a known good level.
        if(memory&&(manual>=0||rule.Saved<0||(!restore&&!abnormal&&drift&&!Dimmed)))rule.Saved=Normal;
        if(memory&&rule.Saved>cap)rule.Saved=cap;
        Dimmed=!paused&&background&&rule.Background<100;
        Last=Dimmed?(int)Math.Round(Normal*rule.Background/100.0):Normal;
        if(Last!=value&&manual<0)
            reason=Dimmed?nameof(Lang.Background):restore?nameof(Lang.RestoredVolume):abnormal?nameof(Lang.LimitReason):first?nameof(Lang.InitialLimit):nameof(Lang.NormalVolumeRestored);
        return Last;
    }
}
class Row {
    public string Alias;
    public string DisplayName=>Alias??Name;
    public string Key,Id,Name,File;
    public bool Master,SystemSound,Default,Muted,Dimmed,Active,Locked;
    public int Level,Normal,Pid;
    public Rule Rule;
}
class Snapshot {
    public long Processed;
    public bool Saving,SaveFailed;
    public Preferences Settings=new Preferences();
    public List<Row> Rows=new List<Row>();
    public string Error="";
    public bool Paused;
    public List<string[]> History=new List<string[]>();
    public IEnumerable<Row> ItemsFor(string id)=>Rows.Where(r=>!r.Master&&r.Id==id).OrderByDescending(r=>r.SystemSound);
    public IEnumerable<Row> Devices=>Rows.Where(r=>r.Master).OrderBy(r=>r.Default).ThenBy(r=>{
        int i=Settings.Order.IndexOf(r.Id);return i<0?int.MaxValue:i;
    }).ThenBy(r=>r.Name);
}


