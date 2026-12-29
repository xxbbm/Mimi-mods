using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Forms = System.Windows.Forms;

// The native confirmation is also used when WebView2 is missing. The web bridge
// can open this window but cannot choose a path, confirm it, or invoke cleanup.
internal sealed class RemovalWindow : Window
{
    static RemovalWindow current;
    readonly Window host;
    readonly Func<bool> exit;
    readonly bool dark, preview;
    readonly string language, back, left;
    readonly Brush ink,muted,surface,card,accent,danger;
    readonly StackPanel content=new StackPanel();
    readonly TextBlock title, intro, list, note;
    readonly Button confirm, cancel, browse;
    readonly ProgressBar progress;
    RemovalPlan plan;
    bool running, ended, hostClosed;
    internal static bool Active {get{return current!=null;}}
    internal static bool Leaving;
    internal static bool FocusExisting()
    {
        if(current==null)return false;
        if(current.WindowState==WindowState.Minimized)current.WindowState=WindowState.Normal;
        current.Activate();
        return true;
    }

    internal static RemovalWindow Open(Window parent,Func<bool> exit,string back,string left,bool dark,bool preview=false,string language=null)
    {
        if(FocusExisting())return current;
        var w=new RemovalWindow(parent,exit,back,left,dark,preview,language);
        current=w;
        if(parent!=null)parent.IsEnabled=false;
        try {w.Show();w.Activate();}
        catch{current=null;if(parent!=null)parent.IsEnabled=true;throw;}
        return w;
    }

    string T(string cn,string tw,string en) {return language=="en"?en:language=="zh-TW"?tw:cn;}
    static Brush ColorOf(string value){var c=(SolidColorBrush)new BrushConverter().ConvertFromString(value);c.Freeze();return c;}
    TextBlock Text(string value,double size,Brush brush,bool strong=false)
    {
        return new TextBlock {Text=value,FontSize=size,Foreground=brush,FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,
            TextWrapping=TextWrapping.Wrap,LineHeight=Math.Round(size*1.6),LineStackingStrategy=LineStackingStrategy.BlockLineHeight};
    }
    Button ActionButton(string text,Brush color,Brush fill,bool important=false)
    {
        var button=new Button {Content=text,Foreground=color,Background=fill,Height=39,MinWidth=94,
            FontSize=13.5,FontWeight=important?FontWeights.SemiBold:FontWeights.Normal,Padding=new Thickness(17,0,17,0),
            Cursor=Cursors.Hand,HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center};
        var panel=new FrameworkElementFactory(typeof(Border));
        panel.SetValue(Border.CornerRadiusProperty,new CornerRadius(12));
        panel.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(BackgroundProperty));
        panel.SetValue(Border.PaddingProperty,new TemplateBindingExtension(PaddingProperty));
        var cp=new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);
        cp.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
        panel.AppendChild(cp);
        button.Template=new ControlTemplate(typeof(Button)){VisualTree=panel};
        button.MouseEnter+=delegate{button.Opacity=.82;};
        button.MouseLeave+=delegate{button.Opacity=1;};
        button.IsEnabledChanged+=delegate{button.Opacity=button.IsEnabled?1:.55;};
        return button;
    }

    internal RemovalWindow(Window parent,Func<bool> exit,string back,string left,bool dark,bool preview=false,string language=null)
    {
        this.host=parent;this.exit=exit;this.back=back;this.left=left;this.dark=dark;this.preview=preview;
        this.language=language??new InterfacePreferences(InterfacePreferences.Profile).Get("language");
        Title=T("卸载 Mimi-mods","解除安裝 Mimi-mods","Uninstall Mimi-mods");
        Width=Math.Min(462,SystemParameters.WorkArea.Width-18);
        MaxHeight=Math.Max(320,SystemParameters.WorkArea.Height-26);
        FontFamily=new FontFamily("Microsoft YaHei UI, Segoe UI");
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
        Background=Brushes.Transparent;SizeToContent=SizeToContent.Height;UseLayoutRounding=true;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        if(parent!=null && parent.IsVisible && parent.WindowState==WindowState.Normal)
        {
            WindowStartupLocation=WindowStartupLocation.Manual;
            Left=parent.Left+(parent.ActualWidth-Width)/2;
            Top=parent.Top+Math.Max(0,(parent.ActualHeight-454)/2);
        }
        if(preview) {ShowInTaskbar=false;ShowActivated=false;}
        surface=ColorOf(dark?"#1A1D24":"#F4F5F7");
        card=ColorOf(dark?"#252A34":"#FFFFFF");
        ink=ColorOf(dark?"#F4F6FB":"#191D26");
        muted=ColorOf(dark?"#B0B8C9":"#596477");
        accent=ColorOf(dark?"#96B8FF":"#2757D7");
        danger=ColorOf(dark?"#BE384B":"#BD2C40");
        var frame=new Border {Background=surface,CornerRadius=new CornerRadius(21),BorderBrush=ColorOf(dark?"#464C5A":"#D7DCE5"),
            BorderThickness=new Thickness(1),Padding=new Thickness(25,21,25,22)};
        Content=frame;
        var all=new Grid();
        all.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        all.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        frame.Child=all;
        var scroll=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            MaxHeight=MaxHeight-104};
        all.Children.Add(scroll);
        var brand=Text("Mimi-mods     /     "+ReleaseUpdate.Current,12,muted,true);
        brand.MouseLeftButtonDown+=(s,a)=>{if(a.LeftButton==MouseButtonState.Pressed)DragMove();};
        content.Children.Add(brand);
        title=Text(T("卸载 Mimi-mods？","解除安裝 Mimi-mods？","Uninstall Mimi-mods?"),23,ink,true);
        title.Margin=new Thickness(0,9,0,4);
        content.Children.Add(title);
        intro=Text(T("请先退出游戏。确认后会关闭启动器，删除以下内容。","請先結束遊戲。確認後會關閉啟動器，刪除以下內容。","Close both games first. This will exit the launcher and remove the items below."),13,muted);
        content.Children.Add(intro);
        list=Text("",13,ink);list.LineHeight=23;
        var box=new Border{Background=card,CornerRadius=new CornerRadius(15),Padding=new Thickness(15,13,15,13),
            Margin=new Thickness(0,15,0,10),Child=list};
        content.Children.Add(box);
        browse=ActionButton(T("补充游戏目录…","新增遊戲目錄…","Add a game folder…"),accent,Brushes.Transparent);
        browse.HorizontalAlignment=HorizontalAlignment.Left;browse.Padding=new Thickness(0);
        browse.Height=27;browse.Click+=Choose;
        content.Children.Add(browse);
        note=Text("",12.5,muted);note.Margin=new Thickness(0,7,0,0);content.Children.Add(note);
        progress=new ProgressBar{Height=5,Minimum=0,Maximum=5,Foreground=accent,Background=card,
            Margin=new Thickness(0,15,0,4),Visibility=Visibility.Collapsed};
        content.Children.Add(progress);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,20,0,0)};
        Grid.SetRow(buttons,1);all.Children.Add(buttons);
        cancel=ActionButton(T("取消","取消","Cancel"),ink,card);
        cancel.Click+=delegate{if(!running)Close();};
        buttons.Children.Add(cancel);
        confirm=ActionButton(T("确认卸载","確認解除安裝","Uninstall"),Brushes.White,danger,true);
        AutomationProperties.SetAutomationId(confirm,"MimiConfirmRemoval");
        confirm.Margin=new Thickness(9,0,0,0);confirm.IsEnabled=false;
        confirm.Click+=Remove;
        buttons.Children.Add(confirm);
        PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape && !running){e.Handled=true;Close();}};
        Closing+=(s,e)=>{if(running)e.Cancel=true;};
        Closed+=delegate{
            if(current==this)current=null;
            if(host!=null && !hostClosed) {host.IsEnabled=true;host.Activate();}
        };
        Loaded+=Start;
    }

    async void Start(object sender,RoutedEventArgs args)
    {
        current=this;
        cancel.Focus();
        browse.IsEnabled=false;
        list.Text=T("正在查找安装记录…","正在尋找安裝記錄…","Looking for installation records…");
        if(SystemParameters.ClientAreaAnimation && (preview || new InterfacePreferences(InterfacePreferences.Profile).Get("motion")!="off"))
            content.BeginAnimation(OpacityProperty,new DoubleAnimation(.4,1,TimeSpan.FromMilliseconds(180)));
        try
        {
            if(!preview)plan=await Task.Run(()=>RemovalPlan.Current(back,left));
            if(!IsVisible)return;
            UpdateList();
            browse.IsEnabled=!preview;
            confirm.IsEnabled=!preview;
        }
        catch(Exception e){Failure(e);}
    }

    void UpdateList()
    {
        bool shared=plan!=null && plan.Shared;
        string path=plan!=null?plan.Folder:@"D:\Mimi-mods";
        var rows=new List<string>{T("启动器、模组包和桌面快捷方式","啟動器、模組包與桌面捷徑","Launcher, mod packs and desktop shortcut")};
        if(!shared)
        {
            rows.Add(T("设置、手柄映射、按键宏和缓存","設定、控制器對應、按鍵巨集與快取","Settings, controller mappings, macros and cache"));
            if(plan==null || plan.Back.Count+plan.Left.Count>0)
                rows.Add(T("移除本工具安装的模组，恢复已备份的原件","移除本工具安裝的模組，還原已備份的原檔","Remove managed mods and restore backed-up originals"));
            else rows.Add(T("未找到游戏内安装记录","找不到遊戲內的安裝記錄","No in-game installation records found"));
        }
        else browse.Visibility=Visibility.Collapsed;
        list.Text=String.Join("\n",rows);
        string paths=path;
        if(plan!=null)
            foreach(var p in plan.Back.Concat(plan.Left))paths+="\n"+p;
        list.Text+="\n\n"+paths;
        note.Text=shared?T("检测到另一个安装目录。将保留两份程序共用的设置和游戏模组。","偵測到另一個安裝目錄。保留共用設定與遊戲模組。","Another installation uses the same preferences and game mods. Those will stay."):
            T("保留游戏、存档、其他来源的模组和共享驱动。此操作无法撤销。","保留遊戲、存檔、其他來源的模組與共用驅動程式。此操作無法復原。","Games, saves, third-party mods and shared drivers stay. This cannot be undone.");
    }

    void Choose(object s,RoutedEventArgs e)
    {
        if(plan==null || running || preview)return;
        using(var dialog=new Forms.FolderBrowserDialog())
        {
            dialog.ShowNewFolderButton=false;
            dialog.Description=T("选择之前装过模组的游戏目录","選擇曾安裝模組的遊戲目錄","Select a game folder previously managed by Mimi-mods");
            if(dialog.ShowDialog()!=Forms.DialogResult.OK)return;
            try
            {
                var p=OwnedFiles.GameFolder(dialog.SelectedPath);
                if(p==null)throw new IOException();
                if(Studio.LeftRemoval.Recorded(p) && Studio.L4Pack.Game(p))plan.AddGame(dialog.SelectedPath,true);
                else
                {
                    var found=Finder.Find(p);
                    if(!Directory.Exists(Path.Combine(found.Root,".mmsjdy-mods-backups")))throw new IOException();
                    plan.AddGame(found.Root,false);
                }
                UpdateList();
            }
            catch(Exception){note.Text=T("没有找到安装记录，未添加此目录。","沒有找到安裝記錄，未新增此目錄。","No Mimi-mods records were found in this folder.");}
        }
    }

    void Failure(Exception ex)
    {
        running=false;ended=true;
        progress.Visibility=browse.Visibility=confirm.Visibility=Visibility.Collapsed;
        title.Text=T("卸载未完成","解除安裝未完成","Uninstall did not finish");
        intro.Text=T("启动器仍在原目录。解决下面的问题后，可以重新卸载。","啟動器仍在原目錄。解決以下問題後，可以重新解除安裝。","The launcher is still installed. Resolve the issue below and retry.");
        list.Text=ex.GetBaseException().Message;
        note.Text=T("请保留备份，避免直接删除游戏文件夹。","請保留備份，避免直接刪除遊戲資料夾。","Keep the backups and the game folder intact.");
        cancel.Content=T("关闭","關閉","Close");
        cancel.IsEnabled=true;cancel.Focus();
    }

    void Stage(int n)
    {
        progress.Value=n;
        var labels=new[]{
            T("检查文件和备份","檢查檔案與備份","Checking files and backups"),
            T("恢复游戏原件","還原遊戲原檔","Restoring original game files"),
            T("移除模组包","移除模組包","Removing mod packs"),
            T("清理设置和缓存","清理設定與快取","Clearing settings and cache"),
            T("正在收尾","正在完成","Finishing up")};
        list.Text=labels[n];
    }

    async void Remove(object sender,RoutedEventArgs args)
    {
        if(running || ended || preview || plan==null || !confirm.IsEnabled)return;
        running=true;
        cancel.IsEnabled=confirm.IsEnabled=false;
        browse.Visibility=Visibility.Collapsed;
        title.Text=T("正在卸载","正在解除安裝","Uninstalling");
        intro.Text=T("请保持窗口打开。","請保持視窗開啟。","Keep this window open.");
        note.Text="";
        progress.Visibility=Visibility.Visible;
        Stage(0);
        using(var gate=new Mutex(false,MimiInstall.InstallGate))
        {
            bool held=false;
            try
            {
                try{held=gate.WaitOne(0);}catch(AbandonedMutexException){held=true;}
                if(!held)throw new IOException(T("安装器正在运行，请先关闭。","安裝程式正在執行，請先關閉。","Close the running installer first."));
                await Task.Run(()=>{
                    // Recheck all installations inside the same lock used by Setup. A copy
                    // installed while the prompt was open must not lose its shared files.
                    var fresh=RemovalPlan.Current(back,left);
                    if(fresh.Shared!=plan.Shared || fresh.Registered!=plan.Registered || fresh.ImageHash!=plan.ImageHash ||
                        !fresh.Back.IsSubsetOf(plan.Back) || !fresh.Left.IsSubsetOf(plan.Left))
                        throw new IOException(T("安装位置发生了变化，请重新打开卸载窗口核对。","安裝位置已變動，請重新開啟解除安裝視窗確認。","Installations have changed. Reopen this window to review them."));
                    plan.Preflight();
                });
                using(var tail=await ExitCleanup.Prepare(plan,
                    T("Mimi-mods 已卸载。","Mimi-mods 已解除安裝。","Mimi-mods has been uninstalled."),
                    T("收尾未完成。关闭占用文件的程序，重新打开启动器后再试。","未完成最後步驟，請關閉占用檔案的程式再試。","Close programs using these files, then run uninstall again.")))
                {
                    if(host!=null)
                    {
                        Leaving=true;
                        try {hostClosed=exit();}finally{Leaving=false;}
                        if(!hostClosed)throw new IOException(T("请先完成当前操作。","請先完成目前操作。","Finish the current task first."));
                    }
                    Stage(1);
                    await Task.Run(()=>plan.Apply(n=>Dispatcher.Invoke(new Action(()=>Stage(n)))));
                    if(plan.Retained.Count>0)
                        MessageBox.Show(this,T("为保护更改，已保留以下文件或目录。","為保護已有變更，保留下列檔案或目錄。","The following changed or shared items were kept.")+
                            "\n\n"+String.Join("\n",plan.Retained.Take(7))+(plan.Retained.Count>7?"\n…":""),Title,MessageBoxButton.OK,MessageBoxImage.Information);
                    tail.Complete();
                }
                running=false;ended=true;Close();
            }
            catch(Exception ex){Failure(ex);}
            finally {if(held)gate.ReleaseMutex();}
        }
    }
}
