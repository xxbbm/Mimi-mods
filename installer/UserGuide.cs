using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using PathShape = System.Windows.Shapes.Path;

internal sealed partial class Setup
{
    readonly InterfacePreferences preferences;
    readonly Dictionary<string, string[]> messages = new Dictionary<string, string[]>();
    readonly Dictionary<string, string> currentText = new Dictionary<string, string>();
    readonly List<Action> localized = new List<Action>();
    readonly string[] localeCodes = { "zh-CN", "zh-TW", "en" };
    readonly string[] localeNames = { "Simplified", "Traditional", "English" };
    int language, guideIndex;
    bool motion, firstTour, viewingSetup;
    bool AnimateUI { get { return motion && SystemParameters.ClientAreaAnimation; } }
    bool PanelOpen { get { return Find<Canvas>("HelpLayer").Visibility == Visibility.Visible; } }
    bool InSettings { get { return Find<Border>("Preferences").Visibility == Visibility.Visible; } }
    string L(string source)
    {
        if (language == 0 || String.IsNullOrEmpty(source)) return source;
        int rate = source.LastIndexOf("  ·  ",StringComparison.Ordinal);
        if (rate > 0 && source.EndsWith("B/s",StringComparison.Ordinal))
            return L(source.Substring(0,rate)) + source.Substring(rate);
        string[] row;
        if (messages.TryGetValue(source, out row)) return row[language];
        if(source.StartsWith("启动器和 12 款模组  ·  ",StringComparison.Ordinal))
            return L("启动器和 12 款模组")+source.Substring("启动器和 12 款模组".Length);
        foreach (var prefix in new[] { "正在检查已有的", "正在检查离线文件 ", "正在安装", "正在下载",
                                        "正在检查", "已找到", "安装到 ", "备用线路 ", "官网 · ", "GitHub · " })
            if (source.Length>prefix.Length && source.StartsWith(prefix,StringComparison.Ordinal))
            {
                var suffix = source.Substring(prefix.Length);
                if (prefix=="备用线路 ")
                {
                    int pos=suffix.IndexOf(" · ",StringComparison.Ordinal);
                    if(pos>=0) suffix=suffix.Substring(0,pos+3)+L(suffix.Substring(pos+3));
                }
                else if (!prefix.EndsWith(" ",StringComparison.Ordinal) || prefix.EndsWith(" · ",StringComparison.Ordinal)) suffix=L(suffix);
                return L(prefix).TrimEnd()+(language==2||prefix.EndsWith(" ",StringComparison.Ordinal)?" ":"")+suffix;
            }
        foreach(string template in new[] { "这里已有不同版本的 {0}。请换一个文件夹，或先把原文件移走。",
            "这里空间不足，还需约 {0} 的可用空间。请点「更改位置」换一个盘。" })
        {
            int split=template.IndexOf("{0}",StringComparison.Ordinal);
            string before=template.Substring(0,split),after=template.Substring(split+3);
            if(source.StartsWith(before,StringComparison.Ordinal)&&source.EndsWith(after,StringComparison.Ordinal))
                return String.Format(L(template),source.Substring(before.Length,source.Length-before.Length-after.Length));
        }
        return source;
    }

    void SetLabel(string name,string value)
    {
        currentText[name]=value;
        Label(name).Text=L(value);
    }

    void BindLanguage(FrameworkElement element)
    {
        if (element == null) return;
        var block=element as TextBlock;
        var item=element as ContentControl;
        string value=(block!=null ? block.Text : item!=null ? item.Content as string : null);
        if (value!=null && messages.ContainsKey(value) && !currentText.ContainsKey(element.Name))
        {
            if (block!=null) localized.Add(()=>block.Text=L(value));
            else localized.Add(()=>item.Content=L(value));
        }
        var title=element.ToolTip as string;
        if(title!=null && messages.ContainsKey(title)) localized.Add(()=>element.ToolTip=L(title));
        string caption=AutomationProperties.GetName(element);
        if(!String.IsNullOrEmpty(caption) && messages.ContainsKey(caption) && element.Name!="Go")
            localized.Add(()=>AutomationProperties.SetName(element,L(caption)));
        foreach (object child in LogicalTreeHelper.GetChildren(element))
            if (child is FrameworkElement) BindLanguage((FrameworkElement)child);
    }

    void RefreshLanguage(bool animated)
    {
        foreach (var apply in localized) apply();
        foreach (var row in currentText) Label(row.Key).Text=L(row.Value);
        window.Title=L("安装 Mimi-mods");
        Label("Folder").Margin=new Thickness(language==2?98:79,0,90,0);
        for(int i=0;i<localeNames.Length;i++)
        {
            var key=Button(localeNames[i]);
            key.SetResourceReference(Control.ForegroundProperty,language==i ? "Link" : "Muted");
            key.FontWeight=language==i ? FontWeights.SemiBold : FontWeights.Normal;
            AutomationProperties.SetItemStatus(key,language==i ? L("已选") : "");
        }
        var indicator=Find<Border>("LanguageThumb");
        var offset=(TranslateTransform)indicator.RenderTransform;
        double x=indicator.ActualWidth*language;
        Slide(offset,x,animated);
        RefreshToggles(false);
        if(stop!=null)
        {
            Button("Replay").IsEnabled=false;
            Label("ReplayLine").Text=L("暂停后可重看教程");
        }
        else Button("Replay").IsEnabled=true;
    }
    void SelectLanguage(int index)
    {
        language=index;
        preferences.Set("language",localeCodes[index]);
        RefreshLanguage(true);
    }

    void InitializeGuide()
    {
        using (var reader=new StringReader(Read("Setup.Strings")))
        {
            string line;
            while ((line=reader.ReadLine())!=null)
            {
                var columns=line.Replace("\\n","\n").Split('|');
                if(columns.Length==3)messages[columns[0]]=columns;
            }
        }
        language=Math.Max(0,Array.IndexOf(localeCodes,preferences.Get("language")));
        night=preferences.Get("setupNight")=="on";
        motion=preferences.Get("motion")!="off" && SystemParameters.ClientAreaAnimation;
        BindLanguage(Find<Grid>("Surface"));
        ApplyTheme(night);RefreshLanguage(false);
        for (int i=0;i<localeNames.Length;i++)
        {
            int index=i;
            Button(localeNames[i]).Click+=delegate{SelectLanguage(index);};
        }
        Button("Settings").Click+=delegate{ShowSettings();};
        Button("PrefsClose").Click+=delegate{HidePanels();};
        Button("PrefsCredits").Click+=delegate{ShowTerms();};
        Button("NightSwitch").Click+=delegate{Theme();};
        Button("MotionSwitch").Click+=delegate{
            motion=!motion;
            preferences.Set("motion",motion?"on":"off");
            RefreshToggles(true);
        };
        Button("Replay").Click+=delegate{if(stop==null)ShowGuide(false);};
        Button("Skip").Click+=delegate{EndGuide(true);};
        Button("Previous").Click+=delegate{if(guideIndex>0)GuidePage(guideIndex-1);};
        Button("Next").Click+=delegate{
            if(guideIndex==2)EndGuide(false);else GuidePage(guideIndex+1);
        };
        var layer=Find<Canvas>("HelpLayer");
        layer.PreviewMouseDown+=delegate(object sender,MouseButtonEventArgs e)
        {
            if(e.ClickCount>1){e.Handled=true;return;}
            if(InSettings && ReferenceEquals(e.OriginalSource,layer)){e.Handled=true;HidePanels();}
        };
        window.PreviewKeyDown+=delegate(object sender,KeyEventArgs e)
        {
            if(!PanelOpen)return;
            if(e.Key==Key.Escape){e.Handled=true;if(InSettings)HidePanels();}
            if((e.Key==Key.Enter||e.Key==Key.Space)&&(e.IsRepeat||!(Keyboard.FocusedElement is Button)))
                e.Handled=true;
        };
        window.Loaded+=delegate
        {
            var state=preferences.Get("setupGuide");
            if (state=="started"||state=="step1"||state=="step2"||
                (state==null && !File.Exists(lastFolderFile) && !InstallLocation.Started(folder))) ShowGuide(true);
        };
    }

    void Slide(TranslateTransform offset,double x,bool animate)
    {
        double from=offset.X;
        offset.BeginAnimation(TranslateTransform.XProperty,null);
        offset.X=x;
        if(AnimateUI && animate && Math.Abs(x-from)>.1)
            offset.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(from,x,TimeSpan.FromMilliseconds(270)){
                EasingFunction=new BackEase{Amplitude=.6,EasingMode=EasingMode.EaseOut},
                FillBehavior=FillBehavior.Stop
            });
    }
    void RefreshToggles(bool animate)
    {
        SetSwitch("Night",night,animate);
        SetSwitch("Motion",motion,animate);
    }

    void SetSwitch(string id,bool active,bool animate)
    {
        var track=Find<Border>(id+"Track");
        var thumb=(TranslateTransform)track.Child.RenderTransform;
        if(active)track.Background=Brush(night?"#82A6FF":"#3565E5");
        else track.SetResourceReference(Border.BackgroundProperty,"TrackColor");
        Slide(thumb,active?17:0,animate);
        AutomationProperties.SetItemStatus(Button(id+"Switch"),L(active?"已开启":"已关闭"));
    }

    void OpenPanel(bool settings)
    {
        var layer=Find<Canvas>("HelpLayer");
        var body=Find<Grid>("SetupBody");
        // The highlighted area remains a picture of the live screen. Only the
        // guide's own controls receive pointer, tab and default-button input.
        body.IsHitTestVisible=false;
        KeyboardNavigation.SetTabNavigation(body,KeyboardNavigationMode.None);
        Button("Go").IsDefault=false;
        layer.Visibility=Visibility.Visible;
        Find<Border>("Preferences").Visibility=settings?Visibility.Visible:Visibility.Collapsed;
        Find<Border>("Tour").Visibility=settings?Visibility.Collapsed:Visibility.Visible;
        var shade=Find<PathShape>("Shade");
        shade.Fill=Brush(night?"#94050912":settings?"#390E182D":"#540D1529");
        shade.Data=new RectangleGeometry(new Rect(17,17,522,582),18,18);
        Find<PathShape>("Spotlight").Data=null;
        Keyboard.Focus(layer);
        layer.UpdateLayout();
    }
    void HidePanels()
    {
        var body=Find<Grid>("SetupBody");
        Find<Canvas>("HelpLayer").Visibility=Visibility.Collapsed;
        Find<Border>("Preferences").Visibility=Visibility.Collapsed;
        Find<Border>("Tour").Visibility=Visibility.Collapsed;
        if(viewingSetup)
        {
            viewingSetup=false;
            Find<StackPanel>("Choices").Visibility=Visibility.Collapsed;
            Find<Border>("Activity").Visibility=Visibility.Visible;
            Label("Action").Text=L("打开 Mimi-mods");
        }
        body.IsHitTestVisible=true;
        KeyboardNavigation.SetTabNavigation(body,KeyboardNavigationMode.Continue);
        Button("Go").IsDefault=stop==null;
        Button("Settings").Focus();
    }

    void Appear(Border card)
    {
        if(!AnimateUI)return;
        var offset=new TranslateTransform();
        card.RenderTransform=offset;
        offset.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(9,0,TimeSpan.FromMilliseconds(270)){
            EasingFunction=new BackEase{Amplitude=.55,EasingMode=EasingMode.EaseOut}
        });
        card.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.2,1,TimeSpan.FromMilliseconds(165)));
    }

    void ShowSettings()
    {
        if (PanelOpen || changing) return;
        OpenPanel(true);
        RefreshLanguage(false);
        Appear(Find<Border>("Preferences"));
    }

    void ShowGuide(bool first)
    {
        if (stop!=null || changing) return;
        firstTour=first;
        var step=first ? preferences.Get("setupGuide") : null;
        if(done)
        {
            viewingSetup=true;
            Find<StackPanel>("Choices").Visibility=Visibility.Visible;
            Find<Border>("Activity").Visibility=Visibility.Collapsed;
            Label("Action").Text=L("开始安装");
        }
        OpenPanel(false);
        GuidePage(step=="step2"?2:step=="step1"?1:0);
    }

    void EndGuide(bool skipped)
    {
        preferences.Set("setupGuide",skipped?"skipped":"complete");
        // An explicit skip during initial setup also skips the launcher's
        // introduction. Tool-specific lessons can still be opened independently.
        if(firstTour && skipped && preferences.Get("guide")==null)
            preferences.Set("guide","skipped");
        HidePanels();
    }

    Rect Area(string name)
    {
        var el=Find<FrameworkElement>(name);
        return new Rect(el.TranslatePoint(new Point(),Find<Canvas>("HelpLayer")),el.RenderSize);
    }

    void GuidePage(int index)
    {
        guideIndex=index;
        if(firstTour)preferences.Set("setupGuide",index==0?"started":"step"+index);
        var titles=new[]{"先选要玩的游戏","确认安装位置","点一下就能安装"};
        var notes=new[]{
            "后室已经选好。也玩求生之路 2，就打开下面的开关。它会多下 2.77 GB，以后也能补装。",
            "优先装到 D 盘，自动创建文件夹和桌面快捷方式。想换盘，点「更改位置」。",
            "点「开始安装」，下载不顺时会自动换线路。安装好后打开 Mimi-mods，再选择想用的模组。"
        };
        if(index==2 && !viewingSetup && currentText.ContainsKey("Action") && currentText["Action"]!="开始安装")
        {
            titles[2]="继续安装或检查文件";
            notes[2]="这里会接着上次的进度下载，也会检查已安装的文件。完成后打开 Mimi-mods 选择模组。";
        }
        Label("TourHeadline").Text=L(titles[index]);
        Label("TourText").Text=L(notes[index]);
        Label("TourCount").Text=(index+1)+" / 3";
        Button("Next").Content=L(index==2?"知道了":"下一步");
        Button("Previous").Visibility=index==0?Visibility.Collapsed:Visibility.Visible;
        var stack=Find<StackPanel>("StepDots");
        string accent=night?"#82A6FF":"#3565E5";
        for(int i=0;i<3;i++)
        {
            var dot=(Border)stack.Children[i];
            dot.Width=i==index?16:5;
            if(i<index)dot.Background=Brush(night?"#566E9B":"#A1B9F6");
            else if(i==index)dot.Background=Brush(accent);
            else dot.SetResourceReference(Border.BackgroundProperty,"Line");
        }
        var layer=Find<Canvas>("HelpLayer");
        var card=Find<Border>("Tour");
        card.Width=390;
        layer.UpdateLayout();
        Rect bounds=Area(index==0?"GameOptions":index==1?"PathOptions":"Go");
        if(index==1)bounds.Union(Area("ShortcutOptions"));
        bounds.Inflate(5,5);
        var ring=Find<PathShape>("Spotlight");
        var previous=ring.Data as RectangleGeometry;
        var focus=new RectangleGeometry(bounds,17,17);
        var backdrop=new GeometryGroup{FillRule=FillRule.EvenOdd};
        backdrop.Children.Add(new RectangleGeometry(new Rect(17,17,522,582),18,18));
        backdrop.Children.Add(focus);
        Find<PathShape>("Shade").Data=backdrop;
        ring.Data=focus;
        ring.Stroke=Brush(accent);
        if(AnimateUI && previous!=null)
            focus.BeginAnimation(RectangleGeometry.RectProperty,new RectAnimation(previous.Rect,bounds,TimeSpan.FromMilliseconds(300)){
                EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},
                FillBehavior=FillBehavior.Stop
            });
        double height=card.ActualHeight;
        Canvas.SetLeft(card,519-card.Width);
        double y=index==0?bounds.Bottom+11:bounds.Top-height-15;
        if(y+height>591 && index==0)
        {
            // Keep the cut-out visible even with wider system font metrics.
            card.Width=474;
            layer.UpdateLayout();
            Canvas.SetLeft(card,519-card.Width);
        }
        Canvas.SetTop(card,Math.Max(24,y));
        AutomationProperties.SetName(card,Label("TourCount").Text+"  "+Label("TourHeadline").Text);
        AutomationProperties.SetHelpText(card,Label("TourText").Text);
        if(Keyboard.FocusedElement==null||!Button("Previous").IsVisible&&Button("Previous").IsFocused)
            Keyboard.Focus(layer);
        Appear(card);
    }
}
