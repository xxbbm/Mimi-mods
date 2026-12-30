using System;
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

        async Task<object> MenuCommand(Request r)
        {
            var game = back;
            Package.Check(game != null, "请先选择游戏目录。");
            if (r.action == "menuRead")
            {
                menuSettings = null;
                var state = await Task.Run(() => new global::Manager.MenuSettings(game));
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
                    stock = global::Manager.MenuSettings.Stock.Select(MenuLabel).ToArray()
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
