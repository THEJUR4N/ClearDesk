using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace Azul {
static class Discovery {
    public const string Order="Orden: 1. Escritorio  →  2. Descargas  →  3. Carpetas de programas\r\n4. Aplicaciones registradas  →  5. Paquetes de Windows  →  6. Resto de las unidades (opcional)";
    static readonly string[] ProgramRoots={Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs")};
    static string Known(string guid,string original){
        try{using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders")){
            var value=key==null?null:key.GetValue(guid) as string;return String.IsNullOrWhiteSpace(value)?original:Environment.ExpandEnvironmentVariables(value);
        }}catch{return original;}
    }
    public static IEnumerable<KeyValuePair<string,string[]>> Priority(){
        yield return new KeyValuePair<string,string[]>("1 de 6 · Escritorio",new[]{Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)});
        yield return new KeyValuePair<string,string[]>("2 de 6 · Descargas",new[]{Known("{374DE290-123F-4565-9164-39C4925E467B}",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"))});
        yield return new KeyValuePair<string,string[]>("3 de 6 · Carpetas de programas",ProgramRoots);
    }
    public static bool SkipDirectory(string path){
        string name=Path.GetFileName(path.TrimEnd('\\'));
        return new[]{"node_modules",".git","$Recycle.Bin","System Volume Information"}.Contains(name,StringComparer.OrdinalIgnoreCase)
            || path.TrimEnd('\\').Equals(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"WinSxS"),StringComparison.OrdinalIgnoreCase);
    }
    static string Normalize(string raw){
        if(String.IsNullOrWhiteSpace(raw))return null;
        try{
            string value=Environment.ExpandEnvironmentVariables(raw.Trim().Trim('"'));
            if(value.Length<3 || !Char.IsLetter(value[0]) || value[1]!=':' || value[2]!='\\')return null;
            string path=Path.GetFullPath(value);
            if(path.Length<=3 || (!File.Exists(path) && !Directory.Exists(path)))return null;
            Engine.SafePath(path);
            return path;
        }catch{return null;}
    }
    public static string NameOf(Item app){
        if(app.ProcessName!="")return app.ProcessName;
        if(app.Source=="Ejecutable")return Path.GetFileNameWithoutExtension(app.Location);
        var image=Normalize(app.Picture);
        return image!=null && image.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?Path.GetFileNameWithoutExtension(image):"";
    }
    public static string[] Locations(Item app,IEnumerable<Item> other){
        var values=new List<string>();
        if(app.Source!="Ejecutable")values.Add(app.Picture);
        values.Add(app.Location);
        string proc=NameOf(app);
        if(proc!=""){
            try{
                foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
                foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32}){
                    try{using(var baseKey=RegistryKey.OpenBaseKey(hive,view))
                        using(var key=baseKey.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\"+proc+".exe"))
                            if(key!=null)values.Add(Convert.ToString(key.GetValue("")));
                    }catch{}
                }
                if(app.ProcessName.Equals("chrome",StringComparison.OrdinalIgnoreCase))
                    foreach(string root in ProgramRoots.Take(2).Concat(new[]{Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)}))
                        if(!String.IsNullOrEmpty(root))values.Add(Path.Combine(root,@"Google\Chrome\Application\chrome.exe"));
                foreach(var row in other)
                    if(row.Source=="Ejecutable" && String.Equals(proc,NameOf(row),StringComparison.OrdinalIgnoreCase))
                        values.Add(row.Location);
            }catch{}
        }
        return values.Select(Normalize).Where(x=>x!=null).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
}