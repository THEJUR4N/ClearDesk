using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Azul {
class Job {
    public Item App;
    public int Requested;
    public int? SavedEffective;
    public readonly List<string> Keep=new List<string>();
    public const string Account="Perfil e inicio de sesión";
    public const string Offline="Canciones y pódcasts descargados";
    public const string Marks="Marcadores locales";
    public const string Editor="Configuración, atajos y fragmentos (User)";
    public const string Drafts="Copias de archivos sin guardar (Backups)";
    public IEnumerable<string> Options {
        get{
            if(App.Spotify)return new[]{Account,Offline};
            if(App.Browser)return new[]{Account,Marks};
            if(App.ProcessName=="Code")return new[]{Editor,Drafts};
            if(App.CanReset)return new[]{Account};
            return new string[0];
        }
    }
    public bool Limit {
        get{
            if(Keep.Count==0)return false;
            if(Requested==2 || App.Package!="")return true;
            if(App.Spotify && Keep.Contains(Offline))return true;
            return Keep.Contains(Account) && !App.Spotify;
        }
    }
    public int Effective {get{return SavedEffective??(Limit?0:Requested);}}
    public bool Allows(string path){
        string name=Path.GetFileName(path);
        if(App.Spotify){
            if(Keep.Contains(Offline) && new[]{"Storage","Data"}.Any(dir=>Under(path,Path.Combine(App.Data,dir))))return false;
            if(App.AccountFolder!="" && (Keep.Contains(Account)||Keep.Contains(Offline)) && Under(path,App.AccountFolder))return false;
        }
        if(Keep.Contains(Marks) && (name.Equals("Bookmarks",StringComparison.OrdinalIgnoreCase)||name.Equals("Bookmarks.bak",StringComparison.OrdinalIgnoreCase)))return false;
        if(Keep.Contains(Editor)&&Under(path,Path.Combine(App.Data,"User")))return false;
        if(Keep.Contains(Drafts)&&Under(path,Path.Combine(App.Data,"Backups")))return false;
        return true;
    }
    static bool Under(string path,string root){return path.Equals(root,StringComparison.OrdinalIgnoreCase)||path.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase);}
    public string Scope(){
        string extra=Keep.Count>0?"\r\nProtección elegida: "+String.Join(", ",Keep):"";
        if(App.Spotify && Keep.Contains(Offline))extra+=". También se protege el perfil asociado.";
        return (Limit && Requested!=0?"La protección cambia esta acción a limpieza mínima.\r\n":"")+Window.Describe(App,Effective)+extra;
    }
}
class Outcome {
    public Job Job;
    public string State="Pendiente",Note="",LogId,Diagnostic="";
    public DateTime LogTime;
    public long Bytes;
    public int Files,Skipped,Protected;
    public bool Counted;
    public bool Simulation,Historical;
    public readonly List<string> Issues=new List<string>();
    public readonly List<string> Candidates=new List<string>();
    public readonly List<string> Exclusions=new List<string>();
    public void Skip(string path,Exception issue){
        Skipped++;if(Issues.Count<12)Issues.Add(path+"  —  "+issue.GetBaseException().Message);
    }
    public string Detail(){return "Solicitado: "+Engine.Actions[Job.Requested]+"\r\n"+(Historical?"Acción efectiva: "+Engine.Actions[Job.Effective]:Job.Scope())+"\r\n\r\n"+Note+(Counted?"\r\n"+Files+(Simulation?" archivos candidatos · ":" archivos eliminados · ")+Skipped+" incidencias · "+Protected+" exclusiones por protección.":"")+
        (Issues.Count>0?"\r\n\r\nPrimeras incidencias\r\n"+String.Join("\r\n",Issues):"");}
}
}
