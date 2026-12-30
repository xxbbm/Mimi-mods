using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

internal partial class Studio
{
    internal sealed partial class DesktopWindow
    {
        string leftRoot;
        L4Clean clean;
        int cleanVersion;
        LeftSnapshot leftSnapshot;

        sealed class LeftSnapshot
        {
            public string dir { get; set; }
            public string[] installed { get; set; }
            public string[] damaged { get; set; }
            public Dictionary<string,string> warnings { get; set; }
            public bool supported { get; set; }
            public bool patch { get; set; }
            public bool restorePatch { get; set; }
            public bool pack { get; set; }
            public string packIssue { get; set; }
            public int star { get; set; }
            public int menu { get; set; }
            public int[] defaults { get; set; }
            internal List<string> differences;
        }

        static bool OptionalPresent() { return PackWindow.HasOptional; }

        static LeftSnapshot LeftState(string root)
        {
            L4Pack.Validate(root,false);
            var st=new L4Star(root);
            var menu=L4Menu.State(root);
            var vault=new L4Mods(root);
            var state=new Dictionary<string,string[]>();
            var issues=new Dictionary<string,string>();
            var items=new List<string>();
            var missing=new List<string>();
            var diff=L4Pack.Differences(root);
            foreach (var id in L4Mods.order)
            {
                string[] status=vault.Status(id,st.problem.Length > 0 || st.version>0,st.ready);
                state.Add(id,status);
                if (status[0]=="1" || status[0]=="2") items.Add(id);
                if (status[0]=="2") missing.Add(id);
                if (status[0]=="3" || status[0]=="5" || status[0]=="2") issues.Add(id,status[1]);
            }
            int version=Int32.Parse(menu[0]);
            if (version>0) items.Add("menu");
            if (version<0 || menu[1]=="1") issues["menu"]=menu[2];
            if (version>0 && menu[1]=="1") missing.Add("menu");
            if (st.version>0 && st.owned)
            {
                items.Add("star");
                if (st.missing) missing.Add("star");
            }
            if (!String.IsNullOrEmpty(st.problem)) issues["star"]=st.problem;
            var optionalState = PackWindow.InspectOptional();
            return new LeftSnapshot {
                dir=root, installed=items.ToArray(), damaged=missing.ToArray(), warnings=issues, pack=optionalState.pack, packIssue=optionalState.packIssue,
                supported=L4Pack.Supported(root), patch=diff.Count==0, restorePatch=L4Pack.CanRestore(root),
                star=st.version>0 ? st.version-1 : 0, menu=version>0 ? version-1 : 1,
                defaults=L4Batch.Defaults(state,st.version,version), differences=diff
            };
        }

        Task<T> WithProgress<T>(Func<BackgroundWorker,T> run)
        {
            var result = new TaskCompletionSource<T>();
            var worker = new BackgroundWorker { WorkerReportsProgress=true };
            worker.ProgressChanged += (s,e) =>
                Send(new { kind="progress", percent=e.ProgressPercentage, line=e.UserState as string });
            worker.DoWork += (s,e) => e.Result=run(worker);
            worker.RunWorkerCompleted += (s,e) =>
            {
                worker.Dispose();
                if (e.Error != null) result.TrySetException(e.Error);
                else result.TrySetResult((T)e.Result);
            };
            worker.RunWorkerAsync();
            return result.Task;
        }

        string ApplyLeft(Request r, BackgroundWorker worker)
        {
            var old = leftSnapshot;
            var scan = LeftState(leftRoot);
            Package.Check(old != null && scan.installed.SequenceEqual(old.installed)
                && scan.menu == old.menu && scan.star == old.star && scan.patch == old.patch,
                "安装记录已变化，请刷新后重新选择。");
            Package.Check(r.names != null && r.names.Length <= 93 && r.star >= 0 && r.star < 2
                && r.menu >= 0 && r.menu < 2, "模组清单无效。");
            var targets = new HashSet<string>(r.names);
            var remove = new HashSet<string>(old.installed.Except(targets));
            if (targets.Except(old.installed).Any() || scan.damaged.Intersect(targets).Any() || r.flag ||
                (targets.Contains("menu") && scan.menu!=r.menu) || (targets.Contains("star") && scan.star!=r.star))
                L4Mods.ValidatePayload();
            if (targets.Remove("star")) targets.Add("star" + (r.star + 1));
            if (targets.Remove("menu")) targets.Add("menu" + (r.menu + 1));
            Package.Check(targets.All(id => L4Mods.order.Contains(id) || id == "star1" || id == "star2"
                || id == "menu1" || id == "menu2"),"包含未收录的模组。");
            return L4Batch.Run(leftRoot,null,r.flag,worker,targets,remove);
        }

        async Task<object> LeftCommand(Request r)
        {
            leftScanned=true;
            if (r.action=="leftDownload")
            {
                using (var cts=new CancellationTokenSource())
                {
                    download=cts;
                    try
                    {
                        await Task.Run(() => Downloader.AddOptional((n,total,label) =>
                            Send(new { kind="progress", percent=100.0*n/total, line=label, bytes=n, total }),cts.Token));
                        return OptionalPresent();
                    }
                    finally { download=null; }
                }
            }
            if (r.action=="leftFolder" || r.action=="leftScan")
            {
                var path=r.action=="leftFolder" ? Choose(true) : leftRoot;
                var snapshot=await Task.Run(() =>
                {
                    if (String.IsNullOrEmpty(path)) path=L4Pack.Detect();
                    if (String.IsNullOrEmpty(path)) throw new IOException("请先选择求生之路 2 的游戏目录。");
                    if (!L4Pack.Game(path) && String.Equals(Path.GetFileName(path),"left4dead2",StringComparison.OrdinalIgnoreCase))
                        path=Path.GetDirectoryName(path);
                    if (!L4Pack.Game(path))
                    {
                        var common=Path.Combine(path,"steamapps","common","Left 4 Dead 2");
                        if (L4Pack.Game(common)) path=common;
                    }
                    return LeftState(Path.GetFullPath(path));
                });
                leftRoot=snapshot.dir;
                clean=null;
                return leftSnapshot=snapshot;
            }
            Package.Check(leftSnapshot!=null && !String.IsNullOrEmpty(leftRoot),"请重新选择游戏目录。");
            if (r.action=="leftCleanPlan")
            {
                clean=null;
                clean=await WithProgress(w => L4Clean.Plan(leftRoot,w));
                return new { items=clean.items.ToArray(), count=clean.items.Count, number=++cleanVersion,
                    size=L4Clean.Size(clean.bytes), protect=clean.protect.Count };
            }
            var pending=clean;
            clean=null;
            string note=await WithProgress(w =>
            {
                switch (r.action)
                {
                    case "leftApply": return ApplyLeft(r,w);
                    case "leftPatch":
                        L4Mods.ValidatePayload();
                        L4Pack.Install(leftRoot,leftSnapshot.differences);
                        return "已备份原文件并安装 DXVK 和 L4N。";
                    case "leftRestore":
                        L4Pack.Validate(leftRoot,true);
                        Package.Check(L4Pack.CanRestore(leftRoot),"未找到可用的补丁备份。");
                        L4Pack.Restore(leftRoot,false);
                        return "已还原补丁备份。";
                    case "leftClean":
                        Package.Check(pending!=null && r.number==cleanVersion &&
                            String.Equals(pending.root,Path.GetFullPath(leftRoot).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase),
                            "游戏目录或计划已改变，请重新扫描。");
                        return pending.Run(r.flag,w);
                    default: throw new InvalidOperationException("请重新选择操作。");
                }
            });
            leftSnapshot=await Task.Run(()=>LeftState(leftRoot));
            return new { state=leftSnapshot, note };
        }
    }
}
