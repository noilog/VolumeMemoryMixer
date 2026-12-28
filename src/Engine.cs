using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

[ComVisible(true),ClassInterface(ClassInterfaceType.None)]
public sealed class Engine : Listener,SessionEvents {
    const int FastMs=80,IdleMs=400,ProbeMs=60;
    sealed class Subscription {
        public Control2 Control;
        public Volume Volume;
        public SessionEvents Sink;
        public int Cap;
    }
    readonly Dictionary<string,Subscription> subscriptions=new Dictionary<string,Subscription>();
    bool fastScan,checkCaps;
    long focusGuardUntil;
    int created;
#if TEST
    internal int Scans,VolumeSignals,NewSignals,CapProbes;
    internal volatile bool FastForTest,IgnoreVolumeSignals;
    internal int Registered;
#endif
    class Output {
        public string Id,Name;
        public Manager Manager;
        public Master Master;
        public AudioMeter Meter;
        public PeakSource Source;
    }
    class Command {public int Level=-1,Mute=-1;public bool Route;public string Target;}
    readonly string path;
    Preferences settings;
    internal volatile Snapshot View=new Snapshot();
    readonly Dictionary<string,Output> outputs=new Dictionary<string,Output>();
    readonly Dictionary<string,StreamState> sessions=new Dictionary<string,StreamState>();
    readonly Dictionary<string,Row> identities=new Dictionary<string,Row>();
    readonly Dictionary<string,Command> pending=new Dictionary<string,Command>();
    readonly ConcurrentQueue<Action> queue=new ConcurrentQueue<Action>();
    readonly AutoResetEvent wake=new AutoResetEvent(false);
    readonly List<PeakSource> taps=new List<PeakSource>();
    readonly List<object> heldSessions=new List<object>();
    internal volatile Dictionary<string,Peaks> Levels=new Dictionary<string,Peaks>();
    int viewers;
    bool metering;
    internal void Watch(bool show){
        if(show)Interlocked.Increment(ref viewers);else Interlocked.Decrement(ref viewers);
        wake.Set();
    }
    void ReleaseTaps(){
        taps.Clear();
        foreach(var session in heldSessions)Native.Release(session);
        heldSessions.Clear();
    }
    void Sample(){
        var frame=new Dictionary<string,Peaks>();
        foreach(var tap in taps){
            frame.TryGetValue(tap.Key,out var peak);
            if(tap.Sample(ref peak))frame[tap.Key]=peak;
        }
        Levels=frame;
    }
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly List<string[]> log=new List<string[]>();
    readonly int self=Process.GetCurrentProcess().Id;
    long next,saveAt=-1,errorUntil;
    string primary="",error="";
    volatile bool stop;
    bool paused;
    int foreground;
#if TEST
    readonly string traceApp;
    internal readonly ConcurrentQueue<string> Timing=new ConcurrentQueue<string>();
    int traceId;
    // Timestamp at callback entry. Resolve the borrowed control on the MTA
    // worker after correction so COM queries never block the callback.
    readonly ConcurrentQueue<Tuple<IntPtr,long>> arrivals=new ConcurrentQueue<Tuple<IntPtr,long>>();
    readonly Dictionary<string,long> starts=new Dictionary<string,long>();
    void DrainArrivals(){
        while(arrivals.TryDequeue(out var item)){
            object obj=null;
            try{
                obj=Marshal.GetObjectForIUnknown(item.Item1);
                ((Control2)obj).Instance(out string id);
                if(!string.IsNullOrEmpty(id)&&!starts.ContainsKey(id))starts[id]=item.Item2;
            }catch(COMException){}catch(InvalidCastException){}
            finally{Native.Release(obj);Marshal.Release(item.Item1);}
        }
        long cutoff=Stopwatch.GetTimestamp()-10*Stopwatch.Frequency;
        foreach(var pair in starts.ToArray())if(pair.Value<cutoff)starts.Remove(pair.Key);
    }
    [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
    public sealed class TimedSink:SessionEvents {
        internal Engine Owner;
        readonly ConcurrentQueue<Tuple<long,float>> changes=new ConcurrentQueue<Tuple<long,float>>();
        public void OnSimpleVolumeChanged(float volume,int mute,IntPtr context){
            changes.Enqueue(Tuple.Create(Stopwatch.GetTimestamp(),volume));
            Owner.OnSimpleVolumeChanged(volume,mute,context);
        }
        internal long Take(long detected,float raw){
            long at=0;
            while(changes.TryPeek(out var item)&&item.Item1<=detected){
                changes.TryDequeue(out item);
                at=Math.Abs(item.Item2-raw)<0.00001f?item.Item1:0;
            }
            return at;
        }
        public void OnStateChanged(int s){Owner.OnStateChanged(s);}
        public void OnSessionDisconnected(int r){Owner.OnSessionDisconnected(r);}
        public void OnDisplayNameChanged(IntPtr a,IntPtr b){}
        public void OnIconPathChanged(IntPtr a,IntPtr b){}
        public void OnChannelVolumeChanged(uint n,IntPtr a,uint c,IntPtr b){}
        public void OnGroupingParamChanged(IntPtr a,IntPtr b){}
    }
#endif
    internal readonly string SettingsNotice;
#if TEST
    public Engine(string file,string traceApp=null){
        this.traceApp=traceApp;
#else
    public Engine(string file){
#endif
        path=file;settings=SettingsStore.Load(path,out SettingsNotice);
        View.Settings=settings.Copy();
    }
    public void OnSessionCreated(IntPtr session){
#if TEST
        if(traceApp!=null&&session!=IntPtr.Zero){
            long at=Stopwatch.GetTimestamp();
            lock(arrivals){
                if(!stop){
                    Marshal.AddRef(session);
                    arrivals.Enqueue(Tuple.Create(session,at));
                }
            }
        }
#endif
        Interlocked.Exchange(ref created,1);
#if TEST
        Interlocked.Increment(ref NewSignals);
#endif
        wake.Set();
    }
    public void OnSimpleVolumeChanged(float volume,int mute,IntPtr context){
#if TEST
        Interlocked.Increment(ref VolumeSignals);
        if(IgnoreVolumeSignals)return;
#endif
        wake.Set();
    }
    public void OnStateChanged(int state){wake.Set();}
    public void OnSessionDisconnected(int reason){wake.Set();}
    public void OnDisplayNameChanged(IntPtr name,IntPtr context){}
    public void OnIconPathChanged(IntPtr path,IntPtr context){}
    public void OnChannelVolumeChanged(uint count,IntPtr volumes,uint channel,IntPtr context){}
    public void OnGroupingParamChanged(IntPtr group,IntPtr context){}
    // Retain exactly one enumerator reference per live session. The meter can
    // borrow it until the next Tick, when taps are cleared before unsubscribe.
    void Subscribe(string tag,ref object session,Control2 control,Volume volume,int cap,bool tracing=false){
        if(!subscriptions.TryGetValue(tag,out var sub)){
#if TEST
            SessionEvents sink=tracing?(SessionEvents)new TimedSink{Owner=this}:this;
#else
            SessionEvents sink=this;
#endif
            try{control.Register(sink);}
            catch(COMException){fastScan=true;return;}
            sub=new Subscription{Control=control,Volume=volume,Sink=sink};
            subscriptions.Add(tag,sub);
            session=null;
        }
        sub.Cap=cap;
        if(cap<100)checkCaps=true;
    }
    void Unsubscribe(string tag){
        var sub=subscriptions[tag];
        subscriptions.Remove(tag);
        try{sub.Control.Unregister(sub.Sink);}catch(COMException){}
        finally{Native.Release(sub.Control);}
    }
    bool LimitExceeded(){
#if TEST
        CapProbes++;
#endif
        foreach(var sub in subscriptions.Values){
            if(sub.Cap>=100)continue;
            try{
                sub.Volume.Get(out float raw);
                if(raw>sub.Cap/100f)return true;
            }catch(COMException){return true;}
        }
        return false;
    }
    public void Stop(){stop=true;wake.Set();}
    // The UI submits commands in order. Publish their completion with the measured rows.
    long issued,processed;
    long Post(Action a){
        var ticket=Interlocked.Increment(ref issued);
        queue.Enqueue(()=>{try{a();}finally{processed=ticket;}});
        wake.Set();return ticket;
    }
    void Dirty(){if(saveAt<0)saveAt=clock.ElapsedMilliseconds+350;}
    internal long Edit(Action<Preferences> fn)=>Post(()=>{fn(settings);Dirty();});
#if TEST
    // Exercise queued preference edits without opening audio devices.
    internal void ApplyTestEdits(){
        while(queue.TryDequeue(out var command))command();
        Save();View.Settings=settings.Copy();View.Processed=processed;
    }
#endif
    internal long Import(Preferences value,Action<Exception> failed)=>Post(()=>{
        try{
            var copy=value.Copy();
            copy.GuideSeen=settings.GuideSeen;
            copy.TrayHintSeen=settings.TrayHintSeen;
            CommitSettings(copy);
            sessions.Clear();
        }catch(Exception ex){failed(ex);}
    });
    // Commit before publishing the change. A failed write leaves the live protection intact.
    void CommitSettings(Preferences nextSettings){
        if(saveAt>=0)SettingsStore.Save(path,settings);
        SettingsStore.Save(path,nextSettings,settings);
        settings=nextSettings;saveAt=-1;saveFailed=false;
    }
    void ForgetLive(HashSet<string> keys,bool removeRules){
        foreach(var item in identities){
            if(keys!=null&&!keys.Contains(item.Value.Key))continue;
            if(!sessions.TryGetValue(item.Key,out var stream))continue;
            stream.Forgotten=true;
            // Dropping attenuation must not raise the current output.
            if(removeRules){stream.Normal=stream.Last;stream.Dimmed=false;}
        }
        log.RemoveAll(line=>keys==null||keys.Contains(line[0]));
    }
    internal long Forget(IEnumerable<string> selected,bool removeRules,Action<Exception> failed){
        var keys=new HashSet<string>(selected);
        return Post(()=>{
            try{
                var copy=settings.Copy();
                copy.Forget(keys,removeRules);
                CommitSettings(copy);
                ForgetLive(keys,removeRules);
            }catch(Exception ex){failed(ex);}
        });
    }
    internal long ResetSettings(bool keepApps,Action<Exception> failed)=>Post(()=>{
        try{
            var fresh=new Preferences{GuideSeen=settings.GuideSeen,TrayHintSeen=settings.TrayHintSeen};
            if(keepApps){fresh.Rules=settings.Rules;fresh.Aliases=settings.Aliases;}
            CommitSettings(fresh);
            if(!keepApps)ForgetLive(null,true);
        }catch(Exception ex){failed(ex);}
    });
    internal void Pause()=>Post(()=>{paused=!paused;if(!paused)sessions.Clear();});
    internal void Select(string id)=>Post(()=>{if(outputs.ContainsKey(id)){Native.Default(id);next=0;}});
    internal long Change(Row row,Action<Rule> edit)=>Edit(p=>{
        var rule=p.Get(row.Key)??p.NewRule(row.Key,row.Rule.Device,row.Name);
        edit(rule);
        if(rule.Memory&&rule.Saved<0)rule.Saved=Math.Min(row.Normal,rule.Cap);
        if(!rule.Memory)rule.Saved=-1;
        // An explicit OFF is a preference even with no cap or attenuation.
        if(!p.Rules.Contains(rule))p.Rules.Add(rule);
    });
    long Request(Row r,Action<Command> edit)=>Post(()=>{
        if(!pending.TryGetValue(r.Key,out var cmd))pending[r.Key]=cmd=new Command();
        edit(cmd);
    });
    internal long Level(Row r,int n)=>Request(r,c=>c.Level=Math.Max(0,Math.Min(n,100)));
    internal void Mute(Row r)=>Request(r,c=>c.Mute=c.Mute<0?(r.Muted?0:1):1-c.Mute);
    internal void Route(Row r,string id)=>Request(r,c=>{c.Route=true;c.Target=id;});
    void Fault(Exception e,string where){
        fastScan=true;
        error=where+"  0x"+e.HResult.ToString("X8");errorUntil=clock.ElapsedMilliseconds+5000;
        Trace.WriteLine(e);
    }
    void Drop(Output o){
        if(o.Manager!=null)try{o.Manager.Unregister(this);}catch(COMException){}
        Native.Release(o.Meter);Native.Release(o.Manager);Native.Release(o.Master);outputs.Remove(o.Id);
    }
    void Discover(){
        next=clock.ElapsedMilliseconds+2000;
        var devices=(Devices)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
        Endpoints list=null;Endpoint def=null;
        try{
            primary="";
            try{devices.Default(0,0,out def);def.Id(out primary);}catch(COMException){}
            devices.List(0,1,out list);list.Count(out int n);
            var stale=new HashSet<string>(outputs.Keys);
            for(int i=0;i<n;i++){
                Endpoint ep=null;Output item=null;
                try{
                    list.Item(i,out ep);ep.Id(out var id);stale.Remove(id);
                    if(outputs.ContainsKey(id))continue;
                    item=new Output{Id=id,Name=Native.Label(ep)};
                    item.Master=Native.Activate<Master>(ep);
                    try{
                        item.Meter=Native.Activate<AudioMeter>(ep);
                        item.Source=PeakSource.TryOpen(id,item.Meter);
                    }catch(COMException){}catch(InvalidCastException){}
                    item.Manager=Native.Activate<Manager>(ep);
                    item.Manager.Register(this);outputs.Add(id,item);
                }catch(Exception e){if(item!=null)Drop(item);Fault(e,Lang.CouldNotReadDevice);}
                finally{Native.Release(ep);}
            }
            foreach(var id in stale)Drop(outputs[id]);
        }finally{Native.Release(def);Native.Release(list);Native.Release(devices);}
    }
    static int Percent(float value)=>(int)Math.Round(value*100);
    void Scan(Output o,Dictionary<string,Row> rows,HashSet<string> live,bool exiting){
        o.Master.Get(out float f);o.Master.GetMute(out int m);
        if(pending.TryGetValue(o.Id,out var cmd)){
            if(cmd.Level>=0)o.Master.Set(f=cmd.Level/100f,IntPtr.Zero);
            if(cmd.Mute>=0)o.Master.SetMute(m=cmd.Mute,IntPtr.Zero);
        }
        rows[o.Id]=new Row{Key=o.Id,Name=o.Name,Id=o.Id,Master=true,Default=o.Id==primary,Level=Percent(f),Normal=Percent(f),Muted=m!=0};
        o.Manager.Enumerate(out var list);
        try{
            list.Count(out int count);
            for(int i=0;i<count;i++){
                object session=null;
                try{
                    list.Item(i,out session);
                    Check(o,ref session,rows,live,exiting);
                }catch(COMException e){fastScan=true;if((uint)e.HResult!=0x88890004)Fault(e,Lang.CouldNotReadVolume);}
                catch(Exception e){Fault(e,Lang.CouldNotListApps);}
                finally{Native.Release(session);}
            }
        }finally{Native.Release(list);}
        if(metering&&o.Source!=null&&m==0)taps.Add(o.Source);
    }
    void Check(Output o,ref object session,Dictionary<string,Row> rows,HashSet<string> live,bool exiting){
        var control=(Control2)session;control.State(out int state);if(state==2)return;
        control.Pid(out int pid);bool system=control.SystemSounds()==0;
        if(!system&&pid<=0)return;
        control.Instance(out var instance);
        string tag=o.Id+"|"+pid+"|"+instance;
        if(!identities.TryGetValue(tag,out var info)){
            var path=system?"":Native.ImagePath(pid);
            string identity=system?"system":path==""?"pid:"+pid:Native.Identity(pid,path);
            info=new Row{File=path,Key=o.Id+"|"+identity};
            if(system||path!="")identities[tag]=info;
        }
        var file=info.File;
        if(!system&&state==0&&Native.ImagePath(pid)=="")return;
        var key=info.Key;
        var v=(Volume)session;
#if TEST
        bool tracing=traceApp!=null&&string.Equals(Path.GetFileNameWithoutExtension(file),traceApp,StringComparison.OrdinalIgnoreCase);
        long entered=tracing?Stopwatch.GetTimestamp():0;
        bool traceSession=tracing;
#else
        const bool traceSession=false;
#endif
        v.Get(out float raw);
#if TEST
        long detected=tracing?Stopwatch.GetTimestamp():0;
#endif
        v.GetMute(out int mute);
        int value=Percent(raw);
        if(exiting){
            if(sessions.TryGetValue(tag,out var previous)&&previous.Dimmed&&previous.Last==value)
                v.Set(previous.Normal/100f,IntPtr.Zero);
            return;
        }
        live.Add(tag);
        if(!sessions.TryGetValue(tag,out var stream))sessions[tag]=stream=new StreamState();
        var name=system?Lang.SystemSounds:file==""?Lang.App+pid:Path.GetFileNameWithoutExtension(file);
        var stored=settings.Get(key);
        var rule=stored??settings.NewRule(key,o.Name,name,system||file!="");
        if(rule.Saved>=0)stream.Forgotten=false;
#if TEST
        if(pid!=self)rule=new Rule{Key=key,Device=o.Name,App=name};
#endif
        pending.TryGetValue(key,out var cmd);
        if(cmd!=null&&cmd.Mute>=0)v.SetMute(mute=cmd.Mute,IntPtr.Zero);
        bool dim=!system&&foreground!=0&&foreground!=pid;
        int saved=rule.Saved;
#if TEST
        bool first=stream.Normal<0;
        int prior=stream.Last;
#endif
        int result=stream.Decide(rule,value,clock.ElapsedMilliseconds,dim,cmd?.Level??-1,settings.Initial,paused,out string reason);
        if(stream.InResetGuard(clock.ElapsedMilliseconds)||(!system&&file==""))fastScan=true;
        bool write=result!=value||(!paused&&rule.Cap<100&&raw>rule.Cap/100f);
#if TEST
        long begin=0,end=0,confirmed=0;
        float observed=raw;
#endif
        if(write){
#if TEST
            if(tracing)begin=Stopwatch.GetTimestamp();
#endif
            try{v.Set(result/100f,IntPtr.Zero);}
            catch{
#if TEST
                if(tracing)Timing.Enqueue($"{DateTime.Now:HH:mm:ss.fff} pid={pid} SET_FAILED {raw*100:F2}% -> {result}%");
#endif
                sessions.Remove(tag);rule.Saved=saved;throw;
            }
#if TEST
            if(tracing){
                end=Stopwatch.GetTimestamp();
                try{v.Get(out observed);confirmed=Stopwatch.GetTimestamp();}
                catch(COMException){observed=float.NaN;}
            }
#endif
            if(reason!=null){
                log.Insert(0,new[]{key,DateTime.Now.ToString("HH:mm:ss")+"    "+value+Lang.Arrow+result+"%    ",reason});
                if(log.Count>300)log.RemoveAt(300);
            }
        }
#if TEST
        long notified=0;
        if(tracing&&subscriptions.TryGetValue(tag,out var sub)&&sub.Sink is TimedSink sink)
            notified=sink.Take(detected,raw);
        if(tracing&&(first||write||prior!=value)){
            if(first){
                DrainArrivals();
                if(!string.IsNullOrEmpty(instance)&&starts.TryGetValue(instance,out long at)){
                    if(at<=detected)notified=at;
                    starts.Remove(instance);
                }
            }
            if(first)stream.TraceId=++traceId;
            double ms=1000.0/Stopwatch.Frequency;
            string timing=write
                ? $"setStartMs={(begin-detected)*ms:F3} setEndMs={(end-detected)*ms:F3} readback={observed*100:F2}%"
                  +(confirmed==0?" GET_FAILED":$" readbackMs={(confirmed-detected)*ms:F3}")
                : "no-write";
            if(notified>0){
                timing+=$" notification={(first?"created":"volume")} detectMs={(detected-notified)*ms:F3}";
                if(confirmed>0&&Math.Abs(observed-result/100f)<0.00001f)
                    timing+=$" totalMs={(confirmed-notified)*ms:F3}";
            }else timing+=" notification=unmatched";
            Timing.Enqueue($"{DateTime.Now:HH:mm:ss.fff} pid={pid} session={stream.TraceId} first={first} saved={saved} input={raw*100:F2}% mute={mute} target={result}% reason={reason??"-"} initialGetMs={(detected-entered)*ms:F3} {timing} device={o.Name}");
        }
#endif
        if(saved!=rule.Saved){
            if(stored==null)settings.Rules.Add(rule);
            Dirty();
        }
        if(cmd!=null&&cmd.Route&&!system&&file!=""){
            try{Native.Route(pid,cmd.Target);}catch(Exception e){Fault(e,Lang.CouldNotChangeOutput);}
        }
        if(!rows.TryGetValue(key,out var old)||(!old.Active&&state==1))
            rows[key]=new Row{Key=key,Id=o.Id,Name=name,Alias=system||file==""?null:settings.DisplayName(key,null),
                File=file,Pid=pid,SystemSound=system,Active=state==1,Level=result,Normal=stream.Normal,Muted=mute!=0,Dimmed=stream.Dimmed,Rule=rule.Copy(),Locked=!system&&file==""};
        Subscribe(tag,ref session,control,v,paused?100:rule.Cap,traceSession);
        if(metering&&mute==0){
            var tap=PeakSource.TryOpen(key,control);
            if(tap!=null){
                taps.Add(tap);
                if(session!=null){heldSessions.Add(session);session=null;}
            }
        }
    }
    bool saveFailed;
    void Save(){
        if(saveAt<0)return;
        try{SettingsStore.Save(path,settings);saveAt=-1;saveFailed=false;}
        catch(Exception e){saveFailed=true;Fault(e,Lang.SaveFailed);saveAt=clock.ElapsedMilliseconds+2000;}
    }
    void Tick(bool exiting){
        ReleaseTaps();
        metering=!exiting&&Volatile.Read(ref viewers)>0;
        fastScan=metering;checkCaps=false;
        if(!metering&&Levels.Count>0)Levels=new Dictionary<string,Peaks>();
        while(queue.TryDequeue(out var fn))try{fn();}catch(Exception e){Fault(e,Lang.ChangeFailed);}
        int focus=Native.Focus();
        if(focus!=self&&focus!=0&&foreground!=focus){
            foreground=focus;
            // Cover a newly focused game while its first audio session is opening.
            focusGuardUntil=clock.ElapsedMilliseconds+1000;
        }
        if(Interlocked.Exchange(ref created,0)!=0)focusGuardUntil=clock.ElapsedMilliseconds+StreamState.ResetGuardMs;
        if(clock.ElapsedMilliseconds<focusGuardUntil)fastScan=true;
        if(!exiting&&clock.ElapsedMilliseconds>=next)try{Discover();}catch(Exception e){Fault(e,Lang.CheckingDevices);}
        var rows=new Dictionary<string,Row>();var live=new HashSet<string>();
        foreach(var o in outputs.Values.ToArray()){
            try{Scan(o,rows,live,exiting);}
            catch(Exception e){Fault(e,Lang.Reconnecting);Drop(o);next=clock.ElapsedMilliseconds+400;}
        }
        pending.Clear();
        foreach(var id in subscriptions.Keys.Where(k=>!live.Contains(k)).ToArray())Unsubscribe(id);
#if TEST
        Registered=subscriptions.Count;FastForTest=fastScan;Scans++;
#endif
#if TEST
        if(!arrivals.IsEmpty)DrainArrivals();
#endif
        if(exiting||clock.ElapsedMilliseconds>=saveAt)Save();
        foreach(var id in sessions.Keys.Where(k=>!live.Contains(k)).ToArray())sessions.Remove(id);
        foreach(var id in identities.Keys.Where(k=>!live.Contains(k)).ToArray())identities.Remove(id);
        View=new Snapshot{Processed=processed,Saving=saveAt>=0,SaveFailed=saveFailed,Rows=rows.Values.ToList(),Settings=settings.Copy(),Paused=paused,History=log.ToList(),
            Error=clock.ElapsedMilliseconds<errorUntil?error:outputs.Count==0?Lang.WaitingForOutput:""};
    }
    internal volatile bool FirstScanComplete;
    public void Run(){
        long sampleAt=0;
        try{
            while(!stop){
                try{
                    Tick(false);
                    FirstScanComplete=true;
                    long start=clock.ElapsedMilliseconds;
                    long scanAt=start+(fastScan?FastMs:IdleMs);
                    if(saveAt>=0)scanAt=Math.Min(scanAt,saveAt);
                    // Notifications, edits and meter requests interrupt the wait immediately.
                    // Between full scans, check only the foreground PID and cached volume limits.
                    long probeAt=fastScan?long.MaxValue:start+ProbeMs;
                    while(!stop){
                        long now=clock.ElapsedMilliseconds;
                        if(now>=scanAt)break;
                        if(now>=probeAt){
                            int focus=Native.Focus();
                            if(focus!=self&&focus!=0&&focus!=foreground)break;
                            if(checkCaps&&LimitExceeded())break;
                            probeAt=now+ProbeMs;
                        }
                        if(metering&&now>=sampleAt){Sample();sampleAt=now+33;}
                        long until=Math.Min(probeAt,metering?Math.Min(sampleAt,scanAt):scanAt);
                        if(wake.WaitOne((int)Math.Max(0,until-clock.ElapsedMilliseconds)))break;
                    }
                }catch(Exception e){Fault(e,Lang.Retrying);wake.WaitOne(80);}
            }
            Tick(true);
        }finally{
            ReleaseTaps();
            foreach(var tag in subscriptions.Keys.ToArray())Unsubscribe(tag);
            Save();foreach(var o in outputs.Values.ToArray())Drop(o);
#if TEST
            lock(arrivals){stop=true;}
            DrainArrivals();
#endif
        }
    }
}
