using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;

static class Startup {
    const string NameKey="VolumeMemoryMixer";
    internal static void Migrate(string folder,string exe){
        if(string.IsNullOrWhiteSpace(folder))return;
        string legacy=Path.Combine(folder,"StellaGuardMix.lnk");
        string current=Path.Combine(folder,NameKey+".lnk");
        if(File.Exists(current)){
            if(!String.Equals(Path.GetFileName(exe),NameKey+".exe",StringComparison.OrdinalIgnoreCase))return;
            // Only retarget a shortcut created by VMM. Never enable startup implicitly.
            dynamic owner=null,shortcut=null;
            try{
                owner=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
                shortcut=owner.CreateShortcut(current);
                string target=shortcut.TargetPath;
                if(!String.Equals(Path.GetFileName(target),NameKey+".exe",StringComparison.OrdinalIgnoreCase)
                    ||(string)shortcut.Arguments!="/tray"||!OwnedDescription((string)shortcut.Description)
                    ||String.Equals(target,exe,StringComparison.OrdinalIgnoreCase))return;
                shortcut.TargetPath=exe;shortcut.IconLocation=exe+",0";
                shortcut.WorkingDirectory=Path.GetDirectoryName(exe);
                shortcut.Save();
            }finally{
                if(shortcut!=null)Marshal.FinalReleaseComObject((object)shortcut);
                if(owner!=null)Marshal.FinalReleaseComObject((object)owner);
            }
            return;
        }
        if(!File.Exists(legacy))return;
        string original=Path.Combine(Path.GetDirectoryName(exe),"StellaGuardMix.exe");
        dynamic shell=null,link=null;
        try{
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            link=shell.CreateShortcut(legacy);
            if(!String.Equals((string)link.TargetPath,original,StringComparison.OrdinalIgnoreCase)
                ||(string)link.Arguments!="/tray")return;
            link.TargetPath=exe;link.IconLocation=exe+",0";
            link.Description=Description;
            link.Save();
        }finally{
            if(link!=null)Marshal.FinalReleaseComObject((object)link);
            if(shell!=null)Marshal.FinalReleaseComObject((object)shell);
        }
        File.Move(legacy,current);
    }
    const string EnglishDescription="Run Volume Memory Mixer in the system tray";
    static string Description=>Lang.English?EnglishDescription:Program.NameText+"をトレイに常駐";
    static bool OwnedDescription(string text)=>text==EnglishDescription||text==Program.NameText+"をトレイに常駐"||text==Program.NameText+" をトレイに常駐";
    internal static bool StartupLink(string folder,string exe,bool? enabled) {
        if(String.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            throw new DirectoryNotFoundException(Lang.StartupFolderNotFound);
        string path=Path.Combine(folder,NameKey+".lnk");
        bool exists=File.Exists(path);
        if(!exists && enabled!=true) return false;
        dynamic shell=null,link=null;
        try {
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            link=shell.CreateShortcut(path);
            if(exists){
                string target=link.TargetPath;
                if(!String.Equals(Path.GetFileName(target),Path.GetFileName(exe),StringComparison.OrdinalIgnoreCase)
                    || (string)link.Arguments!="/tray")
                    throw new IOException(Lang.AnotherShortcutAlreadyExists+path);
                if(enabled==null) return String.Equals(target,exe,StringComparison.OrdinalIgnoreCase);
                if(enabled==false){File.Delete(path);return false;}
            }
            link.TargetPath=exe;
            link.Arguments="/tray";
            link.IconLocation=exe+",0";
            link.WorkingDirectory=Path.GetDirectoryName(exe);
            link.Description=Description;
            link.Save();
            if(!File.Exists(path)) throw new IOException(Lang.CouldNotSaveShortcut);
            return true;
        } finally {
            if(link!=null) Marshal.FinalReleaseComObject((object)link);
            if(shell!=null) Marshal.FinalReleaseComObject((object)shell);
        }
    }
}
