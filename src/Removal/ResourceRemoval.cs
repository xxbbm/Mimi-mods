using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

internal sealed partial class RemovalPlan
{
    static readonly string[] Extras={"使用说明.txt","许可与署名.txt",@"联机排查\生成联机摘要.exe"};
    // Published offline builds, including their patch variants. None of these
    // hashes come from the user's folder or from a download during removal.
    static readonly HashSet<string> Legacy=new HashSet<string>{
        "3D91A3174C1C69E028393D0B96A139157C276EE1AC6DC775A13C9CA1CB708AE7",
        "8D80389A54B85DB9CC4605C0DD0BA7349A06D0A368399AB7B15412DDA48D53EF",
        "31B5B2138C46F698546163B872E0F7C8C7DCB8B00B601D8EA5E3D87CF5FE3905",
        "AB9B41271442921B29CBF25F75130B83C6A8B616CCA45973F903F0EA3A1FDDC2",
        "A8F001A7FCBD5B80192FE62327A3DDF9B83DB2934DDA3B208A6D6B61FA274A47",
        "A2704D931DAAAA59D9C902E70E41E7853842032437E83F54B0B35916F8B57193",
        "75C2CD4306333D866DE3240C05E628186255DEC8BE09AB40F5B738947816C30C",
        "E036D479460BC1CE64FF38D10780229A0E101A875300479DB25D9A7D8CB14ABA",
        "545D47594315CA97DB25F882177CF69E61BFFD01D97FC36CC6CD73D07EB97336",
        "755628ACC9B9241E874A876E5BF9D33EC7568057F02F7B012321928002D939F6"
    };
    static readonly HashSet<string> SetupHashes=new HashSet<string>{
        "1C0E5CF0E6BBC02F0FEDA1ED0B41D08EE116A9CC8C16D79846A6A3B0CF687F28",
        "172D08283A6146A6594F090499E83FE4D768FE78500928C17837FD0A44047A71",
        "24937B34EE288FB27EC1BFD4C2CF5B92462D961F047C3CB21AE331A015829050",
        "96B84244AFE4C1F1E7FEB940912D2D4B49530B31C2A1B498941A0C99EA21A608"
    };

    void Resource(string name,long size,string digest)
    {
        var f=OwnedFiles.Child(Folder,name);
        if(!File.Exists(f))return;
        if(new FileInfo(f).Length!=size || OwnedFiles.Hash(f)!=digest){Retained.Add(f);return;}
        OwnedFiles.Delete(f,digest);
    }

    void Partial(string name)
    {
        var path=OwnedFiles.Child(Folder,name+".downloading");
        var note=OwnedFiles.Check(path+".mimi");
        if(!File.Exists(path))return;
        string id;
        using(var f=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Delete))
        {
            id=MimiInstall.IdentityOf(f);
            if(id==null || !File.Exists(note) || new FileInfo(note).Length!=id.Length || File.ReadAllText(note)!=id)
            {Retained.Add(path);return;}
            File.Delete(OwnedFiles.Check(path));
        }
        MimiInstall.ForgetPart(path,id);
    }

    internal void RemoveResources()
    {
        foreach(var name in new[]{BackPack,LeftPack,MimiInstall.App}) Partial(name);
        Resource(BackPack,333161614L,"398F4A1A28221AF4CB4141306F25123AC053D8BEC0E914D847DFBFD91F01B569");
        Resource(LeftPack,2769116270L,"BE1B10E7762B5B9DC69770B4B636A71E0219B4552D238AC581C0F8E8CFA11AB5");
        string proof=OwnedFiles.Child(Folder,".mimi-package");
        string[] receipt=null;
        string proofHash=OwnedFiles.Hash(proof);
        if(File.Exists(proof) && new FileInfo(proof).Length<1024)
        {
            var rows=File.ReadAllLines(proof);
            if(rows.Length==4 && rows[0]=="Mimi.Offline/1" && rows.Skip(1).All(h=>Regex.IsMatch(h,"^[0-9A-F]{64}$")))
                receipt=rows;
            else Retained.Add(proof);
        }
        for(int i=0;i<Extras.Length;i++)
        {
            var file=OwnedFiles.Child(Folder,Extras[i]);
            if(!File.Exists(file))continue;
            string hash=OwnedFiles.Hash(file);
            if(Legacy.Contains(hash) || receipt!=null && receipt[i+1]==hash)
            {
                OwnedFiles.Delete(file,hash);
                if(i==2)OwnedFiles.Empty(Path.GetDirectoryName(file));
            }
            else if(receipt!=null)Retained.Add(file);
        }
        if(receipt!=null) OwnedFiles.Delete(proof,proofHash);
        foreach(var file in Directory.GetFiles(Folder,"Mimi-mods-Setup-*.exe"))
        {
            if(!Regex.IsMatch(Path.GetFileName(file),@"^Mimi-mods-Setup-\d{1,5}(?:\.\d{1,5}){1,3}\.exe$"))continue;
            var sidecar=OwnedFiles.Check(file+".mimi");
            var hash=OwnedFiles.Hash(file);
            var tagged=File.Exists(sidecar) && new FileInfo(sidecar).Length==64 && File.ReadAllText(sidecar)==hash;
            if(tagged || SetupHashes.Contains(hash))
            {
                OwnedFiles.Delete(file,hash);
                if(tagged)OwnedFiles.Delete(sidecar,OwnedFiles.Hash(sidecar));
            }
            else Retained.Add(file);
        }
    }
}
