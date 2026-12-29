using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

// One verified pre-Mimi copy for Input.ini / addonlist.txt. The in-app "undo"
// may rotate through many backups. Never replay a backup over a later user edit.
internal sealed class ConfigSnapshot
{
    const string Format="Mimi.Config/1";
    readonly string file, record, backups;
    string first, last, encoded, savedRecord, committedHash;
    readonly Dictionary<string,string> copies=new Dictionary<string,string>(OwnedFiles.Eq);

    internal ConfigSnapshot(string file, string orderFolder=null)
    {
        this.file=OwnedFiles.Check(file);
        backups=orderFolder;
        record=backups==null ? file+".mimi-original" : Path.Combine(backups,"mimi-original");
        if(!File.Exists(OwnedFiles.Check(record))) return;
        savedRecord=Encoding.UTF8.GetString(OwnedFiles.Read(record,8*1024*1024));
        var lines=savedRecord.Split('\n');
        if(lines.Length<4 || lines[0]!=Format || !Regex.IsMatch(lines[2],"^[A-F0-9]{64}$")) Invalid();
        first=lines[1]; last=lines[2]; encoded=lines[3];
        byte[] original=Convert.FromBase64String(encoded);
        if(original.Length>4194304 || (first=="-" ? original.Length!=0 : Hash(original)!=first)) Invalid();
        foreach(var entry in lines.Skip(4))
        {
            var a=entry.Split('|');
            if(a.Length!=2 || !Regex.IsMatch(a[1],"^[A-F0-9]{64}$") ||
                (backups==null ? a[0]!="keys" : !Regex.IsMatch(a[0],@"^addonlist-[a-f0-9]{32}\.bak$"))) Invalid();
            copies.Add(a[0],a[1]);
        }
    }

    void Invalid() { throw new InvalidDataException("设置备份异常，请先保留这个文件。\n"+record); }

    static string Hash(byte[] data)
    {
        using(var s=new MemoryStream(data))return Package.Hash(s);
    }

    internal void Record(bool existed, byte[] before, byte[] after, string backup)
    {
        var current=existed?Hash(before):"-";
        if(first==null || (current!=last && current!=first))
        {
            // A newer manual edit becomes the baseline for this new save.
            first=current;
            encoded=Convert.ToBase64String(before);
        }
        last=Hash(after);
        if(backup!=null)
        {
            string name=backups==null?"keys":Path.GetFileName(backup);
            copies[name]=Hash(before);
        }
        var next=String.Join("\n",new[]{Format,first,last,encoded}
            .Concat(copies.Select(x=>x.Key+"|"+x.Value)));
        OwnedFiles.AtomicText(record,next);
        committedHash=Hash(Encoding.UTF8.GetBytes(next));
    }

    // A failed Input.ini replacement must not lose an earlier, verified history.
    internal void CancelIfUnchanged(bool existed,byte[] before)
    {
        if(committedHash==null || OwnedFiles.Hash(file)!=(existed?Hash(before):"-") ||
            OwnedFiles.Hash(record)!=committedHash)return;
        if(savedRecord==null)OwnedFiles.Delete(record,committedHash);
        else OwnedFiles.AtomicText(record,savedRecord);
    }

    internal bool Restore(bool apply, ISet<string> retained)
    {
        if(first==null) return false;
        var now=OwnedFiles.Hash(file);
        if(now!=last && now!=first)
        {
            // Keep a user's newer configuration intact, including their backup.
            retained.Add(file);
            retained.Add(record);
            return false;
        }
        if(!apply) return true;
        var receiptHash=OwnedFiles.Hash(record);
        if(now!=first)
        {
            if(first=="-") OwnedFiles.Delete(file,last);
            else
            {
                string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
                using(var output=File.Open(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    byte[] bytes=Convert.FromBase64String(encoded);
                    output.Write(bytes,0,bytes.Length);
                    output.Flush(true);
                }
                try
                {
                    Package.Check(OwnedFiles.Hash(file)==last && OwnedFiles.Hash(tmp)==first,"恢复前配置有变化。");
                    File.Replace(tmp,file,null);
                }
                finally { if(File.Exists(tmp)) File.Delete(tmp); }
            }
        }
        Package.Check(OwnedFiles.Hash(file)==first,"配置恢复校验失败。");
        foreach(var item in copies)
        {
            string f=backups==null?file+".mmsjdy-keys.bak":OwnedFiles.Child(backups,item.Key);
            if(!File.Exists(f)) continue;
            if(OwnedFiles.Hash(f)==item.Value) OwnedFiles.Delete(f,item.Value);
            else retained.Add(f);
        }
        OwnedFiles.Delete(record,receiptHash);
        return true;
    }
}
