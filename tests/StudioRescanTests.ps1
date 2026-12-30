# PowerShell 7. Exercise the actual selection methods in memory, with no WPF or game directory.
param([string]$StudioPath = (Join-Path $PSScriptRoot '..\src\UI\Studio.cs'))
$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $StudioPath).ProviderPath)
function Get-StudioSelectionMethod([string]$Name) {
    $matches = [regex]::Matches($source, "(?ms)^    private [^\r\n]* $Name\([^\r\n]*\)\r?\n    \{.*?^    \}")
    if ($matches.Count -ne 1) { throw "Expected one Studio.$Name method" }
    return $matches[0].Value
}
$selection = Get-StudioSelectionMethod 'Selected'
$refresh = Get-StudioSelectionMethod 'RefreshState'
$locate = (Get-StudioSelectionMethod 'Locate').Replace('async void Locate(', 'async Task Locate(')
$typeName = 'StudioRescan_' + [guid]::NewGuid().ToString('N')
$sourceCode = @"
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
public class $typeName
{
    class Manager {
        public string Root;
        public bool Pending, CanRestore, Update;
        public string[] Installed;
        public HashSet<string> Detected() { return new HashSet<string>(Installed); }
        public bool NeedsScriptUpdate(HashSet<string> ids) { return Update; }
    }
    static class Finder {
        public static Manager Next;
        public static Manager Find(string dir) { return Next ?? throw new InvalidOperationException(); }
    }
    static class Package { public static string[] MenuGroup = { "guide", "gaia", "hostpanel" }; }
    class Switch {
        public bool State;
        public void Set(bool value, bool animate = false) { State = value; }
    }
    class Module { public string Key; }
    class Row {
        public bool installed;
        public Switch toggle = new Switch();
        public Module spec = new Module();
    }
    class TextField { public string Text; }
    TextField location = new TextField();
    List<Row> mods = new List<Row>();
    Manager manager;
    bool busy, pending, canRestore, scriptUpdate;
    void Busy(bool value, string text) { busy = value; }
    void Counter() {}
    void UpdateMod(Row row) {}
    void Tip(TextField field, string text) {}
    void Say(string text, string color) {}
    void Alert(string title, string text) {}
    string ErrorText(Exception e) { return e.Message; }
$selection
$refresh
$locate

    void Check(string name, string before, string draft, string after, string expected,
        string root = "GAME", bool oldPending = false, bool nextPending = false, bool restore = false)
    {
        mods.Clear();
        foreach (string key in new[] { "chat", "fog", "font" })
            mods.Add(new Row { spec = new Module { Key = key } });
        manager = before == null ? null : new Manager { Root = "game", Pending = oldPending, Installed = before.Split() };
        RefreshState();
        foreach (Row mod in mods) mod.toggle.Set(draft.Split().Contains(mod.spec.Key));
        Finder.Next = new Manager { Root = root, Installed = after.Split(), Pending = nextPending, CanRestore = true, Update = true };
        if (restore) { manager = Finder.Next; RefreshState(); }
        else Locate(root).GetAwaiter().GetResult();
        if (String.Join(" ", Selected()) != expected || pending != nextPending || !canRestore || !scriptUpdate || busy ||
            mods.Any(r => r.installed != after.Split().Contains(r.spec.Key))) throw new Exception(name);
    }
    public static void Run() {
        var ui = new $typeName();
        ui.Check("add and remove", "chat fog", "chat font", "fog chat", "chat font");
        ui.Check("clear all", "chat fog", "", "chat fog", "");
        ui.Check("empty installation", "", "font", "", "font");
        ui.Check("other directory", "chat", "fog", "chat", "chat", root:"other");
        ui.Check("same count, different mods", "chat", "font", "fog", "fog");
        ui.Check("previously pending", "chat", "font", "chat", "chat", oldPending:true);
        ui.Check("interrupted now", "chat", "font", "chat", "chat", nextPending:true);
        ui.Check("restore", "chat", "", "chat", "chat", restore:true);
        ui.Check("first scan", null, "font", "chat", "chat font");
    }
}
"@
$suite = Add-Type -TypeDefinition $sourceCode -PassThru | Where-Object { $_.Name -eq $typeName }
$suite::Run()
Write-Output 'PASS Studio selection across nine scans and restores'
