using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

internal partial class Studio
{
    internal sealed partial class DesktopWindow
    {
        global::Manager.MenuSettings menuSettings;
        int menuRevision;

        static string MenuLabel(string id)
        {
            return KeyText(BindKeys.ById[id]);
        }

        string[] MenuGameKeys()
        {
            // A separate read-only snapshot also catches in-game edits made since
            // startup. Never touch the binding editor's current model or backup.
            try
            {
                var input = testMode ? new InputStore(Path.Combine(settings, "Input.ini")) : InputStore.Open();
                if (!File.Exists(input.PathName)) return null;
                return input.Model.Actions.SelectMany(a => a.Keys)
                    .Select(key => key.Split('+').Last())
                    .Intersect(global::Manager.MenuSettings.Allowed).ToArray();
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (InvalidOperationException) { }
            catch (ArgumentException) { }
            // An inaccessible or nonstandard Input.ini must not prevent MM edits.
            return null;
        }

        async Task<object> MenuCommand(Request r)
        {
            var game = back;
            Package.Check(game != null, "请先选择游戏目录。");
            if (r.action == "menuRead")
            {
                menuSettings = null;
                string[] mapped = null;
                var state = await Task.Run(() => {
                    var currentSettings = new global::Manager.MenuSettings(game);
                    if (currentSettings.GuideReady) mapped = MenuGameKeys();
                    return currentSettings;
                });
                Package.Check(game == back, "游戏目录发生变化，请重新选择。");
                menuSettings = state;
                return new
                {
                    number = ++menuRevision,
                    found = state.HostFound,
                    ready = state.HostReady,
                    shortcuts = state.GuideReady,
                    keys = state.Keys.Select(MenuLabel).ToArray(),
                    sizes = state.Sizes,
                    allowed = global::Manager.MenuSettings.Allowed.Select(MenuLabel).ToArray(),
                    mapped = mapped != null,
                    stock = (mapped ?? global::Manager.MenuSettings.Stock).Select(MenuLabel).ToArray()
                };
            }

            var current = menuSettings;
            Package.Check(current != null && current.Game == game && r.number == menuRevision &&
                r.names != null && r.names.Length == (current.GuideReady ? 3 : 0),
                "游戏内设置已在其他地方更改，请重新打开设置后再试。");
            var keys = r.names.Select(label => global::Manager.MenuSettings.Allowed
                .FirstOrDefault(id => MenuLabel(id) == label)).ToArray();
            await Task.Run(() => current.Save(keys,r.selected));
            menuSettings = null;
            return true;
        }
    }
}
