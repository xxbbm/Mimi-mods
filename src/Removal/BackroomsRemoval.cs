using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

internal sealed partial class Manager
{
    // The normal "remove mods" preview can recognize files by content alone.
    // A full uninstall instead reverses only journalled writes, including partial ones.
    internal void RemoveRecorded(bool apply, ISet<string> retained)
    {
        Guard();
        var history=OwnedFiles.Child(Root,History);
        if(!Directory.Exists(history)) return;
        var active=Journals("pending").Reverse().Concat(Journals("done").Reverse()).ToArray();
        var expected=new Dictionary<string,string>(Eq);
        var keep=new HashSet<string>(Eq);
        var shared=active.Length>0 && OtherMods();
        var records=new Dictionary<string,string>(Eq);
        var latest=new Dictionary<string,string>(Eq);
        foreach (var journal in active)
        {
            var dir=Path.GetDirectoryName(journal);
            CheckStep(dir);
            records.Add(journal,OwnedFiles.Hash(journal));
            var changes=Read(journal);
            bool partial=Path.GetFileName(journal)=="pending";
            for(int i=0;i<changes.Count;i++)
            {
                Change c=changes[i];
                string now;
                if(!expected.TryGetValue(c.A.Rel,out now))
                {
                    now=OwnedFiles.Hash(Target(c.A));
                    latest[c.A.Rel]=now;
                }
                if(now!=c.Next && !(partial && (now==c.Old || now=="-")))
                {
                    // A user edited a new mod, or removed it manually. Keep an edit;
                    // never overwrite it when an original is still in the backup.
                    if(c.Old!="-" || expected.ContainsKey(c.A.Rel))
                        throw new IOException("文件已更改，请先核对原件和备份。\n"+Target(c.A));
                    keep.Add(c.A.Rel);
                }
                if (shared && c.A.Shared && c.Old=="-") keep.Add(c.A.Rel);
                if(c.Old!="-" && !(partial && now==c.Old))
                    Package.Check(OwnedFiles.Hash(Saved(dir,i,"old"))==c.Old,
                        "后室备份缺失或已改变。\n"+Target(c.A));
                expected[c.A.Rel]=c.Old;
            }
        }
        // If an earlier step contains an actual original it must never be silently lost.
        foreach (string rel in keep)
        {
            if (expected[rel]!="-" && latest[rel]!=expected[rel])
                throw new IOException("后室原件需要手动核对。\n"+Safe(rel));
            if(latest[rel]!="-") retained.Add(Safe(rel));
        }
        if (!apply) return;
        foreach (var journal in active)
        {
            Package.Check(OwnedFiles.Hash(journal)==records[journal],"后室备份清单已变化，请重试。");
            Undo(journal,delegate { },keep);
        }
        // Delete only journal members with the expected slot and digest, never the whole tree.
        foreach(var journal in Journals("restored"))
        {
            var dir=Path.GetDirectoryName(journal);
            if(!IsStep(dir)) { retained.Add(dir); continue; }
            var hash=OwnedFiles.Hash(journal);
            // A restored journal can refer to retired script digests. It cannot
            // authorize pruning, but it no longer describes any pending writes.
            // Leave the entire step intact. Active receipts above are mandatory.
            List<Change> list;
            try { list=Read(journal); }
            catch(InvalidOperationException) { retained.Add(dir); continue; }
            for(int i=0;i<list.Count;i++)
            {
                Change c=list[i];
                foreach(var role in new[]{"new","reverted","old"})
                {
                    var path=Saved(dir,i,role);
                    if(!File.Exists(path)) continue;
                    var digest=role=="old"?c.Old:c.Next;
                    if(digest=="-" || OwnedFiles.Hash(path)!=digest ||
                        (role=="old" && OwnedFiles.Hash(Target(c.A))!=digest))
                    { retained.Add(path); continue; }
                    OwnedFiles.Delete(path,digest);
                }
                if (c.Old=="-" && !File.Exists(Target(c.A)))
                {
                    string stop=c.A.Rel.StartsWith("Binaries/Win64/",StringComparison.OrdinalIgnoreCase)
                        ? Safe("Binaries/Win64") : Safe("Content/Paks");
                    OwnedFiles.Trim(Target(c.A),stop);
                }
            }
            if(Directory.EnumerateFileSystemEntries(dir).All(p=>Eq.Equals(p,journal)))
            {
                OwnedFiles.Delete(journal,hash);
                OwnedFiles.Empty(dir);
            }
            else retained.Add(dir);
        }
        OwnedFiles.Empty(history);
        if(Directory.Exists(history)) retained.Add(history);
    }

    static bool IsStep(string dir)
    {
        return Regex.IsMatch(Path.GetFileName(dir),@"^step-\d{19}-[a-f0-9]{32}$");
    }

    static void CheckStep(string dir)
    {
        if(!IsStep(dir)) throw new IOException("无法识别的备份目录。\n"+dir);
        var flag=Path.Combine(dir,"pending");
        if(File.Exists(flag) && File.Exists(Path.Combine(dir,"done")) ||
            File.Exists(Path.Combine(dir,"restored")))
            throw new IOException("后室备份状态冲突，请保留原目录。\n"+dir);
    }
}
