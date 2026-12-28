using System;
using System.IO;
using System.Xml;

// Only the live settings file rotates. Manual imports/exports use Preferences directly.
internal static class SettingsStore {
    internal static void Migrate(string folder){
        string legacy=Path.Combine(Path.GetDirectoryName(folder),"StellaGuardMix");
        string file=Path.Combine(folder,"settings.xml");
        if(File.Exists(file)||File.Exists(file+".bak"))return;
        // Leave the old version's files intact for rollback. Never import diagnostic logs.
        string suffix="."+Guid.NewGuid().ToString("N")+".tmp";
        var names=new[]{"settings.xml","settings.xml.bak"};
        try{
            foreach(string name in names){
                string source=Path.Combine(legacy,name);
                try{File.GetAttributes(source);}
                catch(FileNotFoundException){continue;}
                catch(DirectoryNotFoundException){continue;}
                Directory.CreateDirectory(folder);
                string tmp=Path.Combine(folder,name)+suffix;
                File.Copy(source,tmp);
                File.SetAttributes(tmp,FileAttributes.Normal);
            }
            foreach(string name in names){
                string dest=Path.Combine(folder,name);
                if(File.Exists(dest+suffix))File.Move(dest+suffix,dest);
            }
        }finally{
            foreach(string name in names){
                string tmp=Path.Combine(folder,name)+suffix;
                if(File.Exists(tmp))File.Delete(tmp);
            }
        }
    }
    static Preferences Read(string file,out bool damaged){
        damaged=false;
        try{return Preferences.Read(file);}
        catch(FileNotFoundException){return null;}
        catch(DirectoryNotFoundException){return null;}
        catch(Exception ex) when(ex is XmlException||ex is InvalidDataException||
            (ex is InvalidOperationException && !(ex.InnerException is IOException))){
            damaged=true;
            return null;
        }
    }
    static string Archive(string file){
        return file+".corrupt-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N");
    }
    internal static Preferences Load(string file,out string notice){
        notice=null;
        string backup=file+".bak";
        var current=Read(file,out bool damaged);
        if(current!=null){
            try{
                if(Read(backup,out bool badBackup)==null)
                    current.Write(backup,badBackup?Archive(backup):null);
            }catch(Exception ex) when(ex is IOException||ex is UnauthorizedAccessException){
                notice=Lang.SettingsLoadedButAutomaticBackup+backup+"\n"+ex.Message;
            }
            return current;
        }
        var previous=Read(backup,out bool broken);
        if(previous==null){
            if(!damaged&&!broken)return new Preferences();
            throw new InvalidDataException(Lang.SettingsAndBackupAreUnreadable+file);
        }
        string archive=damaged?Archive(file):null;
        previous.Write(file,archive);
        notice=Lang.SettingsRestoredFromBackupCheck+
            (damaged?Lang.DamagedFileSavedTo+archive:Lang.RestoredTo+file);
        return previous;
    }
    internal static void Save(string file,Preferences value,Preferences beforeChange=null){
        string backup=file+".bak";
        var current=Read(file,out bool damaged);
        // Never rotate a corrupt file over a usable backup, even during a live edit.
        if(current!=null){value.Write(file,backup);return;}
        // With no usable primary, prepare the fallback before committing a replacement.
        if(beforeChange!=null){
            if(Read(backup,out bool bad)==null)beforeChange.Write(backup,bad?Archive(backup):null);
            value.Write(file,damaged?Archive(file):null);
            return;
        }
        value.Write(file,damaged?Archive(file):null);
        if(Read(backup,out bool broken)==null)value.Write(backup,broken?Archive(backup):null);
    }
}
