#if TEST
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Threading;
partial class Check {
    static void LanguageTest(string dir){
        var app=new Program{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var path=Path.Combine(dir,"test.xml");
        Assert(!Lang.UseEnglish(0,"ja")&&Lang.UseEnglish(0,"fr")&&Lang.UseEnglish(0,"en")&&
               !Lang.UseEnglish(1,"en")&&Lang.UseEnglish(2,"ja"),"Windows fallback and overrides");
        var e=new Engine(path);
        e.Edit(p=>{p.Language=1;p.Rules.Add(new Rule{Key="demo",App="音楽",Device="Monitor",Memory=true,Saved=7,Cap=20});});
        e.ApplyTestEdits();
        string xml=File.ReadAllText(path);
        File.WriteAllText(path,xml.Replace("<Language>1</Language>",""));
        Assert(Preferences.Read(path).Language==0,"1.0 settings default to automatic");
        File.WriteAllText(path,xml.Replace("<Language>1</Language>","<Language>3</Language>"));
        try{Preferences.Read(path);throw new Exception("invalid language accepted");}catch(InvalidDataException){}
        File.WriteAllText(path,xml);
        Lang.Mode=1;UI.Palette(0);
        Action<Button> click=b=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Action<Window,string> choose=(w,name)=>{
            w.UpdateLayout();
            click(Children(w).OfType<Button>().First(b=>AutomationProperties.GetName(b)==name));
            w.UpdateLayout();
        };
        var first=new Welcome(e,dir);
        first.Show();choose(first,"English");
        Assert(first.Title.Contains("Getting started")&&Lang.Mode==1,"English preview does not commit");
        Shot(first,"SetupEN",false);
        click(first.NextButton);Shot(first,"GuideEN",false);
        click(first.BackButton);choose(first,"日本語");first.Close();
        Assert(!e.View.Settings.GuideSeen&&e.View.Settings.Language==1,"cancel retains preferences");
        var guide=new Welcome(e,dir);
        guide.Dispatcher.BeginInvoke(new Action(()=>{
            choose(guide,"English");click(guide.NextButton);click(guide.StartButton);
        }),DispatcherPriority.ApplicationIdle);
        Assert(guide.ShowDialog()==true,"guide completed");
        e.ApplyTestEdits();
        Assert(Preferences.Read(path).Language==2,"guide language saved");
        Lang.Mode=new Engine(path).View.Settings.Language;
        var system=new Rule{Key="test|system",App="システム サウンド"};
        string reason=nameof(Lang.RestoredVolume);
        Assert(system.AppLabel=="System sounds"&&Lang.Reason(reason)=="Restored volume","English system and history");
        var w1=new Options(e){Width=740,Height=475};
        w1.Show();
        foreach(int mode in new[]{1,0,2}){
            choose(w1,Lang.Choices[mode]);
            e.ApplyTestEdits();app.TestAppearance(e.View.Settings,w1);w1.Sync();w1.UpdateLayout();
            var saved=Preferences.Read(path);
            if(mode==1)Assert(system.AppLabel=="システム サウンド"&&Lang.Reason(reason)=="記憶を復元","Japanese system and history");
            Assert(saved.Language==mode&&Lang.Mode==mode&&w1.Title.Contains(Lang.Settings)&&
                saved.Get("demo").Saved==7&&saved.Get("demo").Cap==20,"live switch and preservation "+mode);
        }
        for(int i=0;i<8;i++){
            w1.Navigate(i);w1.UpdateLayout();
            foreach(var t in Children(w1).OfType<TextBlock>().Where(t=>t.IsVisible)){
                if(t.Text.Length>1&&t.TextWrapping==TextWrapping.NoWrap&&t.ActualWidth>0&&t.DesiredSize.Width-t.Margin.Left-t.Margin.Right>t.ActualWidth+2)
                    Console.WriteLine("check width "+i+" "+t.Text);
            }
            Shot(w1,"SettingsEN"+i,false);
        }
        w1.Close();Console.WriteLine("OK all settings pages");
    }
}
#endif
