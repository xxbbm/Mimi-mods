using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

internal sealed partial class Setup
{
    static string screenshots;
    static void Verify(bool pass,string msg)
    {
        if(!pass) throw new Exception(msg);
    }

    static async Task<Setup> ShowTest(string profile)
    {
        var setup=new Setup(profile,Path.Combine(profile,"setup-test.txt"));
        var w=setup.window;
        string version=typeof(Setup).Assembly.GetName().Version.ToString();
        Verify(setup.Find<TextBlock>("ReleaseTag").Text=="v"+version,"installer version label");
        Verify(setup.Find<TextBlock>("SettingsRelease").Text=="Mimi-mods   "+version,"settings version label");
        w.ShowInTaskbar=false;w.ShowActivated=false;
        w.WindowStartupLocation=WindowStartupLocation.Manual;
        w.Left=SystemParameters.VirtualScreenLeft-w.Width-28;w.Top=SystemParameters.VirtualScreenTop;
        // Display a typical location. These tests never call the installer or create a shortcut.
        setup.automatic=false;setup.folder=@"D:\Mimi-mods";setup.UpdatePath();
        w.Show();
        await Task.Delay(135);
        return setup;
    }
    void Press(string name)
    {
        var b=Button(name);
        Verify(b.IsVisible && b.IsEnabled,name+" unavailable");
        b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    }
    async Task Take(string name,int high=1)
    {
        await Task.Delay(AnimateUI?380:45);
        window.UpdateLayout();
        var surface=Find<Grid>("Surface");
        if(PanelOpen && !InSettings)
        {
            var a=Area("Tour");
            var shape=Find<System.Windows.Shapes.Path>("Spotlight").Data.Bounds;
            Verify(!a.IntersectsWith(shape) && a.Top>=17 && a.Bottom<=599 && a.Right<=539,
                "Tour covers a control: "+name+" "+a+" / "+shape);
        }
        if(String.IsNullOrWhiteSpace(screenshots))return;
        var content=high==1?(FrameworkElement)surface:(FrameworkElement)window.Content;
        var bmp=new RenderTargetBitmap((int)Math.Round(content.ActualWidth*high),(int)Math.Round(content.ActualHeight*high),
            96*high,96*high,PixelFormats.Pbgra32);
        bmp.Render(content);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using(var file=File.Create(Path.Combine(screenshots,name+".png")))png.Save(file);
    }

    static async Task RunTests(string path)
    {
        string fresh=Path.Combine(path,"new");
        var a=await ShowTest(fresh);
        Verify(a.PanelOpen&&!a.InSettings&&a.guideIndex==0&&!a.Button("Go").IsDefault,"first visit");
        await a.Take("setup-guide-1");
        await a.Take("welcome",2);
        a.Press("Next");await a.Take("setup-guide-2");
        a.Press("Previous");
        Verify(a.guideIndex==0,"back");
        a.Press("Next");
        a.window.Close();
        var b=await ShowTest(fresh);
        Verify(b.PanelOpen && b.guideIndex==1,"unfinished guide resumes");
        b.Press("Next");await b.Take("setup-guide-3");
        b.Press("Next");
        Verify(!b.PanelOpen && b.stop==null && !b.done && b.preferences.Get("setupGuide")=="complete" &&
            b.preferences.Get("guide")==null,"complete does not install or skip the launcher tour");
        await b.Take("installer",2);
        b.Press("Settings");await b.Take("setup-settings");
        b.Press("NightSwitch");await Task.Delay(675);await b.Take("setup-settings-night");
        b.Press("English");await b.Take("setup-settings-en");
        Verify(b.Label("Action").Text=="Install"&&b.Label("Title").Text=="Install Mimi-mods","English controls");
        b.Press("Replay");await b.Take("setup-guide-en");
        b.Press("Next");await b.Take("setup-path-en");
        b.Press("Next");await b.Take("setup-start-en");
        b.Press("Skip");b.Press("Settings");b.Press("Traditional");b.Press("Replay");
        Verify(b.Label("TourHeadline").Text.Contains("遊戲"),"traditional text");
        await b.Take("setup-guide-tw");
        b.Press("Skip");b.Press("Settings");b.Press("MotionSwitch");
        bool animation=b.motion;b.Press("PrefsClose");b.window.Close();
        var c=await ShowTest(fresh);
        Verify(!c.PanelOpen && c.night && c.language==1 && c.motion==animation,"settings remain after restart");
        c.Press("Settings");c.Press("Simplified");c.Press("PrefsClose");
        c.Press("Theme");await Task.Delay(615);c.Extra.IsChecked=true;
        await c.Take("both",2);
        c.State(true);
        c.stop=new CancellationTokenSource();
        c.Progress(950000000L,Downloader.Total(true),"正在下载求生之路 2 模组");
        await c.Take("progress",2);
        c.Press("Settings");
        Verify(!c.Button("Replay").IsEnabled, "do not change install flow during download");
        c.Press("English");c.Press("PrefsClose");
        Verify(c.Label("Status").Text=="Downloading Left 4 Dead 2 mods","translate progress");
        c.Progress(951000000L,Downloader.Total(true),"备用线路 4 · 求生之路 2 模组  ·  8.2 MB/s");
        Verify(c.Label("Status").Text=="Mirror 4 · Left 4 Dead 2 mods  ·  8.2 MB/s","translated mirror speed");
        c.Press("Settings");c.Press("Simplified");c.Press("PrefsClose");
        c.stop.Dispose();c.stop=null;c.Find<CheckBox>("Shortcut").IsChecked=false;
        c.Complete();await c.Take("success",2);
        c.Press("Settings");c.Press("Replay");c.Press("Skip");
        Verify(c.done && c.Label("Action").Text=="打开 Mimi-mods" && c.Find<Border>("Activity").IsVisible,"completion view preserved");
        c.window.Close();
        var d=await ShowTest(Path.Combine(path,"skip"));
        d.Press("Skip");
        Verify(d.preferences.Get("guide")=="skipped" && !d.PanelOpen && d.preferences.Get("setupGuide")=="skipped","skip shared");
        d.window.Close();
        var e=await ShowTest(Path.Combine(path,"skip"));
        Verify(!e.PanelOpen,"no repeated welcome");
        e.Press("Settings");e.Press("Replay");
        Verify(e.PanelOpen && !e.InSettings && e.guideIndex==0,"replay after skip");
        e.window.Close();
        Console.WriteLine("PASS Setup tour, click gating, no write, resume, skip, replay, 3 locales, theme, progress and re-launch");
    }

    [STAThread]
    internal static int GuideTestMain(string[] args)
    {
        if(args.Length>0&&!String.IsNullOrEmpty(args[0]))screenshots=Directory.CreateDirectory(args[0]).FullName;
        string path=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"Mimi-Setup-"+Guid.NewGuid().ToString("N"))).FullName;
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        app.Startup+=async delegate {
            try{await RunTests(path);app.Shutdown(0);}
            catch(Exception e){Console.Error.WriteLine(e);app.Shutdown(1);}
        };
        return app.Run();
    }
}
internal static class GuideTests
{
    [STAThread] public static int Main(string[] args){return Setup.GuideTestMain(args);}
}
