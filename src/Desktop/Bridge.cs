using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Forms = System.Windows.Forms;

internal partial class Studio
{
    internal sealed partial class DesktopWindow
    {
        // Only typed, named operations are exposed. The page cannot pass a filename,
        // an executable, a shell command or a download URL to the host.
        sealed class Request
        {
            public int id { get; set; }
            public string action { get; set; }
            public string value { get; set; }
            public int number { get; set; }
            public int unit { get; set; }
            public bool flag { get; set; }
            public int[] selected { get; set; }
            public string[] names { get; set; }
            public string[][] rows { get; set; }
            public MacroData[] macros { get; set; }
            public int menu { get; set; }
            public int star { get; set; }
        }

        readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 1024 * 1024, RecursionLimit = 20 };
        void Send(object payload)
        {
            if (closed || browser == null || fallingBack) return;
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => Send(payload)));
                return;
            }
            try { if (browser.Source == Address) browser.PostWebMessageAsJson(json.Serialize(payload)); }
            catch (Exception e) { DesktopRuntime.Diagnostics(settings, e); }
        }

        void Message(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (e.Source != Address || browser.Source != Address || closed || fallingBack) return;
            string raw = e.WebMessageAsJson;
            if (raw == null || raw.Length > json.MaxJsonLength) return;
            Request r;
            try { r = json.Deserialize<Request>(raw); }
            catch { return; }
            if (r == null || String.IsNullOrEmpty(r.action) || r.action.Length > 40) return;
            // Native dialogs and installation work run outside WebView2's event callback.
            Dispatcher.BeginInvoke(new Action(() => Dispatch(r)));
        }

        void Report(int percent)
        {
            Send(new { kind = "progress", percent = Math.Max(0,Math.Min(100,percent)) });
        }

        async void Dispatch(Request r)
        {
            if (closed || fallingBack || (!loaded && r.action != "hello")) return;
            if (RemovalWindow.Active && r.action!="panic") return;
            switch (r.action)
            {
                case "askRemove": RequestRemoval(); return;
                case "minimize": Park(); return;
                case "maximize":
                    WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
                    return;
                case "quit":
                    if (!busy) { quit = true; Close(); } else Send(new { kind="wait" });
                    return;
                case "cancel": if (download != null) download.Cancel(); return;
                case "panic": StopMacros(); return;
                case "checkRelease": CheckRelease(r.id); return;
                case "openRelease": OpenRelease(r.id,r.value); return;
                case "preference":
                    if ((r.value=="language" || r.value=="guide" || r.value=="padGuide" || r.value=="macroGuide" || r.value=="motion") && r.names!=null && r.names.Length==1 &&
                        !new InterfacePreferences(settings).Set(r.value, r.names[0]))
                        Send(new { kind = "preferenceError" });
                    return;
                case "style": SetIcon(r.flag); FollowAudio(r.number == 1); return;
            }
            if (busy)
            {
                Send(new { id=r.id, error="另一项操作还没完成，请稍候。" });
                return;
            }
            busy = true;
            try
            {
                object data = await Execute(r);
                Send(new { id=r.id, data });
            }
            catch (OperationCanceledException) { Send(new { id=r.id, cancelled=true }); }
            catch (Exception ex)
            {
                if (r.action == "hello") { busy = false; Fallback(ex); return; }
                var text = ex.Message;
                if (ex is AggregateException) text = ex.GetBaseException().Message;
                Send(new { id=r.id, error=text });
            }
            finally { busy = false; }
        }

        async Task<object> Execute(Request r)
        {
            switch (r.action)
            {
                case "hello":
                    if (loaded) throw new InvalidOperationException();
                    deadline.Stop();
                    loaded = true;
                    timer.Start();
                    object keys = null;
                    string keyError = null;
                    if (testMode) keysFile = new InputStore(Path.Combine(settings, "Input.ini"));
                    try { keys = KeysState(); } catch (Exception ex) { keyError = ex.Message; }
                    var optionalState = PackWindow.InspectOptional();
                    var hello = new { keys, keyError, preferences = new InterfacePreferences(settings).Desktop(), mapping = PadState(), presets = Presets(false),
                        leftPresets = Presets(true), optional = optionalState.pack, packIssue = optionalState.packIssue };
                    if (!testMode) AutoLocate();
                    OnReady();
                    return hello;
                case "scanCrashes": case "saveCrashes": case "copyCrashes": case "showCrashes":
                    return await CrashCommand(r);
                case "downloadRelease": return await FetchRelease(r.value);
                case "backFolder":
                case "backScan":
                    backScanned = true;
                    string path = r.action == "backFolder" ? Choose(false) : back == null ? null : back.Root;
                    return await Task.Run(() => LocateBack(path));
                case "backPlan":
                    return await Task.Run(() => PrepareBack(r.selected));
                case "backApply":
                case "backRestore":
                    return await Task.Run(() => ChangeBack(r));
                case "keySave": case "keyRestore": case "keyReload": return EditBindings(r);
                case "menuRead": case "menuSave": return await MenuCommand(r);
                case "padSave": case "padStop": case "padState": case "driver": case "repair":
                case "macroSave": case "macroStop": case "macroExport": case "macroImport":
                    return await InputCommand(r);
                case "leftPackStatus": return PackWindow.InspectOptional();
                case "leftFolder": case "leftScan": case "leftDownload": case "leftApply":
                case "leftPatch": case "leftRestore": case "leftCleanPlan": case "leftClean":
                    return await LeftCommand(r);
                default: throw new InvalidOperationException("没有这项操作。");
            }
        }

        partial void OnReady();

        string Choose(bool left)
        {
            using (var dialog = new Forms.FolderBrowserDialog())
            {
                dialog.Description = left ? "选择 Left 4 Dead 2 安装目录" : "选择逃离后室安装目录或 Steam 游戏库";
                dialog.ShowNewFolderButton = false;
                dialog.SelectedPath = left ? leftRoot ?? "" : back == null ? "" : back.Root;
                if (dialog.ShowDialog(new NativeOwner(this)) != Forms.DialogResult.OK)
                    throw new OperationCanceledException();
                return dialog.SelectedPath;
            }
        }

        sealed class NativeOwner : Forms.IWin32Window
        {
            public IntPtr Handle { get; private set; }
            public NativeOwner(Window owner) { Handle = new System.Windows.Interop.WindowInteropHelper(owner).Handle; }
        }
    }
}
