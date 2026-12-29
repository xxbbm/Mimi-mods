using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

internal partial class Studio
{
    // Do not use L4Clean here. A game-wide cleanup also offers to remove external
    // add-ons. Software removal is limited to valid, per-installation receipts.
    internal static class LeftRemoval
    {
        const string Patch=".usb-l4d2-2580";
        const string Items=".mmsjdy-l4mods";
        const string Menu=".mmsjdy-l4menu-3678945376";
        const string Star=".mmsjdy-starry-m16.txt";

        internal static bool Recorded(string root)
        {
            root=OwnedFiles.Check(root);
            if(!Directory.Exists(root))return false;
            bool found=false;
            foreach(string name in new[]{Patch,Items,Menu,Star})
            {
                var item=OwnedFiles.Child(root,name);
                if(File.Exists(item) || Directory.Exists(item))found=true;
            }
            foreach(string dir in Directory.EnumerateDirectories(root,Patch+"-restored-*"))
            {
                OwnedFiles.Check(dir);
                found=true;
            }
            return found;
        }

        internal static void CheckGame(string root)
        {
            foreach(var name in L4Pack.GameFiles)OwnedFiles.Child(root,name);
            OwnedFiles.Child(root,"left4dead2.exe");
            OwnedFiles.Child(root,Patch+@"\backup.txt");
            if(!L4Pack.Game(root))throw new IOException("无法确认求生之路 2 的游戏目录。\n"+root);
        }

        internal static void Restore(string root, bool apply, ISet<string> retained)
        {
            root=OwnedFiles.Check(root);
            if(!Recorded(root)) return;
            using(var gate=new Mutex(false,@"Local\MMSJDY_L4D2_ChooseMod"))
            {
                bool held=false;
                try
                {
                    try{held=gate.WaitOne(0);}catch(AbandonedMutexException){held=true;}
                    if(!held) throw new IOException("求生之路 2 模组正在更改，请稍后重试。");
                    Uninstall(root,apply,retained);
                }
                finally{if(held)gate.ReleaseMutex();}
            }
        }

        static void Uninstall(string root,bool apply,ISet<string> retained)
        {
            CheckGame(root);
            var mods=new L4Mods(root);
            string data=OwnedFiles.Child(root,Items);
            var list=new List<string>();
            var names=new HashSet<string>(OwnedFiles.Eq);
            var extras=new HashSet<string>(OwnedFiles.Eq);
            foreach (string id in L4Mods.order)
            {
                var owned=mods.Read(id);
                if(owned==null) continue;
                var status=mods.Status(id,false,true);
                if(status[0]!="1" && status[0]!="2")throw new IOException(status[1]);
                foreach(var n in owned)
                {
                    if(n.EndsWith(".vpk",StringComparison.OrdinalIgnoreCase)) names.Add(Path.GetFileName(n));
                    if(n.StartsWith(@"bin\neko\",StringComparison.OrdinalIgnoreCase))extras.Add(n);
                }
                list.Add(id);
            }
            bool star=File.Exists(OwnedFiles.Child(root,Star));
            if(star)
            {
                var state=new L4Star(root);
                if(!state.owned || state.problem!="")throw new IOException("无法安全移除星月夜模组。\n"+state.problem);
                names.Add("codm星月夜替换m16.vpk");
            }
            bool menu=L4Menu.Read(root)!=null;
            if(menu)
            {
                var state=L4Menu.State(root);
                if(state[0]=="-1") throw new IOException(state[2]);
            }
            string patch=OwnedFiles.Child(root,Patch);
            if(Directory.Exists(patch)) ValidatePatch(root,patch);
            var order=OwnedFiles.Child(root,@"left4dead2\addonlist.txt");
            var backups=OwnedFiles.Child(data,"order-backups");
            var config=new ConfigSnapshot(order,backups);
            if(list.Count>0 || star || menu || Directory.Exists(patch) || Directory.Exists(backups))
                L4Pack.Validate(root,true);
            if (!apply) return;
            if(star) L4Star.Change(root,0);
            // The quick-rescue bot depends on the main add-on.
            foreach(string id in list.OrderBy(i=>i==L4Mods.Bot?0:i==L4Mods.Quick?2:1))
                L4Mods.Change(root,id,false);
            if(menu)L4Menu.Change(root,0);
            if(!config.Restore(true,retained) && names.Count>0 && File.Exists(order))
                RemoveRows(order,root,names,retained);
            if(Directory.Exists(patch)) L4Pack.Restore(root,false);
            foreach(var dir in Directory.GetDirectories(root,Patch+"-restored-*"))
            {
                if (!Regex.IsMatch(Path.GetFileName(dir),@"^\.usb-l4d2-2580-restored-\d{17}$")) continue;
                RemoveDuplicatePatch(root,dir,retained);
            }
            foreach(string rel in extras)OwnedFiles.Trim(OwnedFiles.Child(root,rel),Path.Combine(root,"bin"));
            OwnedFiles.Empty(backups);
            OwnedFiles.Empty(data);
            if(Directory.Exists(data)) retained.Add(data);
        }

        static string[][] PatchData(string dir)
        {
            var file=OwnedFiles.Child(dir,"backup.txt");
            var raw=Encoding.UTF8.GetString(OwnedFiles.Read(file,65536)).TrimStart('\uFEFF');
            var rows=raw.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(l=>l.Split('|')).ToArray();
            var seen=new HashSet<string>(OwnedFiles.Eq);
            if(rows.Length==0 || rows.Any(a=>a.Length!=2 || !L4Pack.files.ContainsKey(a[0]) ||
                !seen.Add(a[0]) || !Regex.IsMatch(a[1],@"^(-|[0-9A-F]{64})$")))
                throw new IOException("求生之路 2 的补丁备份记录无效。\n"+file);
            return rows;
        }

        static void ValidatePatch(string root,string dir)
        {
            foreach(var a in PatchData(dir))
            {
                string orig=OwnedFiles.Child(dir,a[0]);
                string live=OwnedFiles.Child(root,a[0]);
                string value=OwnedFiles.Hash(live);
                if(OwnedFiles.Hash(orig)!=a[1] || (value!="-" && value!=L4Pack.files[a[0]] && value!=a[1]))
                    throw new IOException("求生之路 2 原文件或补丁备份有变化，已停止还原。\n"+live);
            }
        }

        // Only discard a backup when the restored file is byte-for-byte identical.
        static void RemoveDuplicatePatch(string root,string dir,ISet<string> retained)
        {
            var file=OwnedFiles.Child(dir,"backup.txt");
            if(!File.Exists(file)){retained.Add(dir);return;}
            string[][] rows;
            try { rows=PatchData(dir); }catch(IOException){retained.Add(dir);return;}
            var fingerprint=OwnedFiles.Hash(file);
            foreach(var a in rows)
            {
                string original=OwnedFiles.Child(dir,a[0]),live=OwnedFiles.Child(root,a[0]);
                if(!File.Exists(original)) continue;
                if(a[1]=="-" || OwnedFiles.Hash(original)!=a[1] || OwnedFiles.Hash(live)!=a[1])
                {retained.Add(dir);return;}
            }
            foreach(var a in rows)
            {
                var f=OwnedFiles.Child(dir,a[0]);
                if(File.Exists(f))OwnedFiles.Delete(f,a[1]);
                OwnedFiles.Trim(f,dir);
            }
            if(Directory.EnumerateFileSystemEntries(dir).All(p=>OwnedFiles.Eq.Equals(p,file)))
            {
                OwnedFiles.Delete(file,fingerprint);
                OwnedFiles.Empty(dir);
            }
            else retained.Add(dir);
        }

        // Older releases did not save a before/after digest for addonlist.txt.
        // Remove only the rows of owned VPKs that actually disappeared.
        static void RemoveRows(string file,string root,HashSet<string> keys,ISet<string> retained)
        {
            if(retained.Contains(file))return;
            try
            {
                var hash=OwnedFiles.Hash(file);
                var raw=OwnedFiles.Read(file,4194304);
                var encoding=L4Order.Codec(raw);
                var text=encoding.GetString(raw);
                if(!raw.SequenceEqual(encoding.GetBytes(text))) {retained.Add(file);return;}
                string revised=Regex.Replace(text,"(?m)^[ \\t]*\"([^\"\\r\\n]+)\"[ \\t]+\"[01]\"[ \\t]*\\r?(?:\\n|$)",m=>{
                    var name=m.Groups[1].Value;
                    return keys.Contains(name) && !File.Exists(OwnedFiles.Child(root,@"left4dead2\addons\"+name))?"":m.Value;
                });
                if(revised==text)return;
                string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
                using(var stream=File.Open(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    byte[] bytes=encoding.GetBytes(revised);
                    stream.Write(bytes,0,bytes.Length);
                    stream.Flush(true);
                }
                try
                {
                    if(OwnedFiles.Hash(file)!=hash) {retained.Add(file);return;}
                    File.Replace(temp,file,null);
                }
                finally { if(File.Exists(temp))File.Delete(temp); }
            }
            catch (ArgumentException) { retained.Add(file); }
        }
    }
}
