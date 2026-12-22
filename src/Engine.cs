using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;
using System.ComponentModel;

namespace Azul {
class Item {
    public string Name, Publisher="", Source, Location="", Picture="", Size="Sin dato", Command="", Msi="", Package="", Data="", ProcessName="";
    public int Score;
    public string DataSize="";
    public string DisplaySize { get { return DataSize==""?Size:Size+"\r\nDatos: "+DataSize; } }
    public string Temp="";
    public bool Spotify;
    public string AccountFolder="";
    public RegistryHive Hive;
    public RegistryView View;
    public string RegistryId="";
    public bool Browser, KnownCaches, CacheOnly;
    public bool CanReset { get { return (!CacheOnly && Data.Length>0) || Package.Length>0; } }
    public bool CanRemove { get { return Command.Length>0 || Msi.Length>0 || Package.Length>0; } }
}
static class Engine {
    internal static readonly string[] Actions={"Limpiar caché","Restaurar","Desinstalar"};
    internal static string Format(long bytes) {
        string[] units={"B","KiB","MiB","GiB","TiB"}; double value=bytes; int unit=0;
        while(value>=1024 && unit<units.Length-1){value/=1024;unit++;}
        return value.ToString(unit==0?"N0":"0.##")+" "+units[unit];
    }
    internal static int Match(string name,string query) {
        name=name.ToLowerInvariant();query=query.ToLowerInvariant();
        if(name==query)return 100;
        if(name.StartsWith(query,StringComparison.Ordinal))return 95;
        if(name.Contains(query))return 90;
        if(query.Length<3 || query.Length>64)return 0;
        foreach(string word in Regex.Split(name,@"[^\p{L}\p{N}]+")){
            if(Math.Abs(word.Length-query.Length)>2 || word.Length<3)continue;
            int[] prev=Enumerable.Range(0,query.Length+1).ToArray();
            for(int row=1;row<=word.Length;row++){
                int diag=prev[0];prev[0]=row;
                for(int col=1;col<=query.Length;col++){
                    int old=prev[col];
                    prev[col]=Math.Min(Math.Min(prev[col]+1,prev[col-1]+1),diag+(word[row-1]==query[col-1]?0:1));diag=old;
                }
            }
            int distance=prev[query.Length];
            if(distance<= (query.Length>=6?2:1))return 80-distance*8;
        }
        return 0;
    }
    static bool Local(string path){return path!=null && Regex.IsMatch(path,@"^[A-Za-z]:\\") && Path.GetFullPath(path)==path;}
    internal static void SafePath(string path){
        if(!Local(path))throw new IOException("Ruta local no válida.");
        for(string part=path;part!=null;part=Path.GetDirectoryName(part))
            if((File.GetAttributes(part)&FileAttributes.ReparsePoint)!=0)throw new IOException("Enlace omitido.");
    }
    static string Val(RegistryKey key,string field){return Convert.ToString(key.GetValue(field,"")).Trim();}
    static string Exe(string text,out string args){
        args="";Match found=Regex.Match(text.Trim(),"^(?:\"([A-Za-z]:[^\"]+?\\.exe)\"|([A-Za-z]:.+?\\.exe))(?=\\s|$)(.*)$",RegexOptions.IgnoreCase);
        if(!found.Success)return "";
        string path=found.Groups[1].Success?found.Groups[1].Value:found.Groups[2].Value;
        args=found.Groups[3].Value.Trim();return Local(path)?path:"";
    }
    internal static void Rules(Item app){
        string rel="",proc="";bool roaming=false;
        if(Regex.IsMatch(app.Name,@"\AMozilla Firefox(?: \(.+\))?\z",RegexOptions.IgnoreCase)
            && app.Publisher.StartsWith("Mozilla",StringComparison.OrdinalIgnoreCase)){
            string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if(Local(local)){
                app.Data=Path.Combine(local,@"Mozilla\Firefox");app.ProcessName="firefox";app.KnownCaches=true;app.CacheOnly=true;
            }
            return;
        }
        switch(app.Name.ToLowerInvariant()){
        case "spotify":
        case "spotify music": if(!String.Equals(app.Publisher,"Spotify AB",StringComparison.OrdinalIgnoreCase))return;
            rel="Spotify";proc="Spotify";app.Spotify=true;break;
        case "google chrome": if(app.Publisher!="Google LLC")return; rel=@"Google\Chrome\User Data";proc="chrome";break;
        case "microsoft edge": if(app.Publisher!="Microsoft Corporation")return;rel=@"Microsoft\Edge\User Data";proc="msedge";break;
        case "brave": if(!app.Publisher.StartsWith("Brave Software",StringComparison.OrdinalIgnoreCase))return;rel=@"BraveSoftware\Brave-Browser\User Data";proc="brave";break;
        case "discord":
        case "discord ptb":
        case "discord canary":
            if(!app.Publisher.StartsWith("Discord",StringComparison.OrdinalIgnoreCase))return;
            proc=app.Name.Replace(" ","");rel=proc.ToLowerInvariant();roaming=true;break;
        case "microsoft visual studio code":
        case "microsoft visual studio code (user)": if(app.Publisher!="Microsoft Corporation")return;rel="Code";proc="Code";roaming=true;break;
        default:return;
        }
        string parent=Environment.GetFolderPath(roaming?Environment.SpecialFolder.ApplicationData:Environment.SpecialFolder.LocalApplicationData);
        if(!Local(parent))return;
        app.Data=Path.Combine(parent,rel);app.ProcessName=proc;app.Browser=!roaming && !app.Spotify;app.KnownCaches=true;
        string roamingRoot=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if(app.Spotify && Local(roamingRoot))app.AccountFolder=Path.Combine(roamingRoot,"Spotify","Users");
    }
    internal static int Installed(string query,Action<Item> add,CancellationToken stop){
        int inaccessible=0;
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
        foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32}){
            try{using(var parent=RegistryKey.OpenBaseKey(hive,view))
            using(var uninstall=parent.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall")){
                if(uninstall==null)continue;
                foreach(string id in uninstall.GetSubKeyNames()){
                    stop.ThrowIfCancellationRequested();
                    try {using(var key=uninstall.OpenSubKey(id)){
                        if(key==null || Val(key,"SystemComponent")=="1")continue;
                        var app=new Item{Name=Val(key,"DisplayName"),Publisher=Val(key,"Publisher"),Source="Instalado",Location=Val(key,"InstallLocation").Trim('"'),Command=Val(key,"UninstallString")};
                        app.Score=Match(app.Name,query);if(app.Score==0)continue;
                        if(!seen.Add(hive+"|"+id+"|"+app.Command+"|"+app.Location))continue;
                        Guid guid;
                        if(Val(key,"WindowsInstaller")=="1" && Guid.TryParse(id,out guid))app.Msi=guid.ToString("B");
                        long size;if(long.TryParse(Val(key,"EstimatedSize"),out size)&&size>0&&size<long.MaxValue/1024)app.Size="Estimado: "+Format(size*1024);
                        app.Picture=Regex.Replace(Val(key,"DisplayIcon"),@",\s*-?\d+$","").Trim('"');
                        string args;string exe=Exe(app.Command,out args);
                        Rules(app);
                        bool spotifyUninstaller=app.Spotify && app.AccountFolder!="" && String.Equals(exe,Path.Combine(Path.GetDirectoryName(app.AccountFolder),"Spotify.exe"),StringComparison.OrdinalIgnoreCase) && String.Equals(args,"/uninstall",StringComparison.OrdinalIgnoreCase);
                        if(exe=="" || (!spotifyUninstaller && !Regex.IsMatch(Path.GetFileName(exe),@"^(unins|uninst|uninstall|setup|installer|update|maintenancetool)",RegexOptions.IgnoreCase)) || !File.Exists(exe))app.Command="";
                        app.Hive=hive;app.View=view;app.RegistryId=id;add(app);
                    }}catch(UnauthorizedAccessException){}catch(IOException){}catch(System.Security.SecurityException){}
                }
            }}catch(UnauthorizedAccessException){inaccessible++;}catch(System.Security.SecurityException){inaccessible++;}catch(IOException){inaccessible++;}
        }
        return inaccessible;
    }
    static ProcessStartInfo PS(string script,string package){
        string head="$ErrorActionPreference='Stop';[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false);";
        var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),"-NoProfile -NonInteractive -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(head+script)));
        info.UseShellExecute=false;info.CreateNoWindow=true;info.RedirectStandardOutput=true;info.StandardOutputEncoding=Encoding.UTF8;
        info.EnvironmentVariables["AZUL_PACKAGE"]=package;return info;
    }
    internal static void Packages(string query,Action<Item> add,CancellationToken stop){
        string script=@"Get-AppxPackage -PackageTypeFilter Main | Where-Object {!$_.NonRemovable -and !$_.IsFramework} | ForEach-Object { $p=$_; $m=Get-AppxPackageManifest $p -ErrorAction SilentlyContinue; $n=[string]$m.Package.Properties.DisplayName; if(!$n -or $n -like 'ms-resource:*'){$n=$p.Name}; [Console]::WriteLine(($n,$p.Name,$p.PackageFullName,$p.InstallLocation,$p.PackageFamilyName -join [char]9)) }";
        using(var process=Process.Start(PS(script,"")))
        using(stop.Register(delegate{try{process.Kill();}catch{}})){
            string line;while((line=process.StandardOutput.ReadLine())!=null){
                string[] cells=line.Split('\t');if(cells.Length!=5)continue;
                int score=Math.Max(Match(cells[0],query),Match(cells[1],query));if(score==0)continue;
                var app=new Item{Name=cells[0],Package=cells[2],Location=cells[3],Source="Paquete Windows",Score=score};
                app.Spotify=String.Equals(cells[4],"SpotifyAB.SpotifyMusic_zpdnekdrzrea0",StringComparison.OrdinalIgnoreCase);
                string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if(Local(local) && Regex.IsMatch(cells[4],@"\A[A-Za-z0-9.-]+_[a-z0-9]+\z"))
                    app.Temp=Path.Combine(local,"Packages",cells[4],"TempState");
                add(app);
            }
            process.WaitForExit();stop.ThrowIfCancellationRequested();
            if(process.ExitCode!=0)throw new IOException("Windows no pudo leer el catálogo de paquetes.");
        }
    }
    internal static void Disk(string root,string query,Action<Item> add,CancellationToken stop,Action<string> status,int depth=Int32.MaxValue,HashSet<string> scanned=null){
        if(query.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))query=query.Substring(0,query.Length-4).Trim();
        if(query.Length<2)return;
        var pending=new Stack<KeyValuePair<string,int>>();pending.Push(new KeyValuePair<string,int>(root,depth));int count=0,skipped=0;
        while(pending.Count>0){
            stop.ThrowIfCancellationRequested();var step=pending.Pop();string dir=step.Key;
            try{
                if(Discovery.SkipDirectory(dir) || (File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0){skipped++;continue;}
                if(++count%128==1)status("Explorando "+dir+"  ·  Carpetas omitidas: "+skipped);
                if(scanned==null || scanned.Add(dir))foreach(string file in Directory.EnumerateFiles(dir,"*.exe")){
                    stop.ThrowIfCancellationRequested();if(!Path.GetExtension(file).Equals(".exe",StringComparison.OrdinalIgnoreCase))continue;
                    string name=Path.GetFileNameWithoutExtension(file);int score=Match(name,query);if(score==0)continue;
                    var info=new FileInfo(file);if((info.Attributes&FileAttributes.ReparsePoint)!=0)continue;
                    add(new Item{Name=name,Score=score,Location=file,Picture=file,Source="Ejecutable",Size=Format(info.Length)+" (archivo)"});
                }
                if(step.Value>0)foreach(string child in Directory.EnumerateDirectories(dir).OrderByDescending(x=>x,StringComparer.OrdinalIgnoreCase))pending.Push(new KeyValuePair<string,int>(child,step.Value-1));
            }catch(IOException){skipped++;}catch(UnauthorizedAccessException){skipped++;}catch(System.Security.SecurityException){skipped++;}
        }
    }
    internal static void Measure(Item app,CancellationToken stop,bool refresh=false){
        if((!refresh && app.Size!="Sin dato") || !Local(app.Location) || !Directory.Exists(app.Location) || Path.GetDirectoryName(app.Location)==null)return;
        foreach(var special in new[]{Environment.SpecialFolder.Windows,Environment.SpecialFolder.System,Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolder.ApplicationData,Environment.SpecialFolder.UserProfile})
            if(String.Equals(app.Location.TrimEnd('\\'),Environment.GetFolderPath(special),StringComparison.OrdinalIgnoreCase))return;
        long size=0;bool partial=false;var dirs=new Stack<string>();dirs.Push(app.Location);
        var budget=Stopwatch.StartNew();
        try{SafePath(app.Location);}catch{return;}
        while(dirs.Count>0 && (!refresh || budget.ElapsedMilliseconds<650)){
            stop.ThrowIfCancellationRequested();var dir=new DirectoryInfo(dirs.Pop());
            try{if((dir.Attributes&FileAttributes.ReparsePoint)!=0){partial=true;continue;}
                foreach(var child in dir.EnumerateFileSystemInfos()){
                    stop.ThrowIfCancellationRequested();
                    if(refresh && budget.ElapsedMilliseconds>=650){partial=true;break;}
                    if((child.Attributes&FileAttributes.ReparsePoint)!=0){partial=true;continue;}
                    if(child is DirectoryInfo)dirs.Push(child.FullName);else size+=((FileInfo)child).Length;
                }
            }catch(IOException){partial=true;}catch(UnauthorizedAccessException){partial=true;}
        }
        partial|=dirs.Count>0;
        if(partial && size==0 && app.Size.StartsWith("Estimado: "))return;
        app.Size=partial?"Al menos "+Format(size)+" (parcial)":Format(size)+" (carpeta)";
    }
    internal static string MeasureData(Item app,CancellationToken stop){
        var roots=new List<string>();
        string data=app.Data;
        if(app.Package!="" && Local(app.Temp) && Path.GetFileName(app.Temp)=="TempState")data=Path.GetDirectoryName(app.Temp);
        foreach(string path in new[]{data,app.AccountFolder}){
            if(!Local(path) || Path.GetDirectoryName(path)==null)continue;
            if(!roots.Any(root=>path.Equals(root,StringComparison.OrdinalIgnoreCase)||path.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase)))roots.Add(path);
        }
        if(roots.Count==0)return "";
        var clock=Stopwatch.StartNew();long bytes=0;bool partial=false,seen=false;
        var pending=new Stack<string>(roots);
        while(pending.Count>0 && clock.ElapsedMilliseconds<650){
            stop.ThrowIfCancellationRequested();
            string path=pending.Pop();
            try{
                FileAttributes attrs=File.GetAttributes(path);
                SafePath(path);
                if((attrs&FileAttributes.ReparsePoint)!=0 || (attrs&FileAttributes.Directory)==0){partial=true;continue;}
                seen=true;
                foreach(var child in new DirectoryInfo(path).EnumerateFileSystemInfos()){
                    stop.ThrowIfCancellationRequested();
                    if(clock.ElapsedMilliseconds>=650){partial=true;break;}
                    if((child.Attributes&FileAttributes.ReparsePoint)!=0){partial=true;continue;}
                    if(child is DirectoryInfo)pending.Push(child.FullName);
                    else bytes+=((FileInfo)child).Length;
                }
            }catch(DirectoryNotFoundException){}catch(FileNotFoundException){}
            catch(UnauthorizedAccessException){partial=true;}catch(System.Security.SecurityException){partial=true;}
            catch(IOException){partial=true;}catch(ArgumentException){partial=true;}
        }
        partial|=pending.Count>0;
        return partial?(seen?"≥ "+Format(bytes):"No medido"):Format(bytes);
    }
    static readonly string[] CacheFolders={
        "Cache","Code Cache","GPUCache","Media Cache","ShaderCache","GrShaderCache","GraphiteDawnCache","DawnGraphiteCache",
        "DawnWebGPUCache","DawnCache","WebGPUCache","GPUShaderCache","VideoDecodeStatsCache",
        @"Network\Cache"
    };
    static IEnumerable<string> AppCacheFolders(string basePath,bool editor){
        foreach(string rel in CacheFolders)yield return Path.Combine(basePath,rel);
        if(editor)yield return Path.Combine(basePath,"CachedData");
    }
    static readonly HashSet<string> PrivateCacheNames=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
        "Cookies","Preferences","Secure Preferences","Local State","Login Data","Web Data","History","Bookmarks","Bookmarks.bak",
        "Session","Sessions","Session Storage","Local Storage","IndexedDB","CacheStorage","Service Worker","Storage","User",
        "Accounts","Account","Token","Tokens","Credentials","credential","settings","settings.json","settings.db",
        "SingletonLock","LOCK","CURRENT","Downloads","Offline","Backups","Workspaces","Extensions",
        "Cookies-journal","Login Data-journal","History-journal","Web Data-journal","Preferences.json","session.json","tokens.json"
    };
    static bool PrivateCacheEntry(string path){
        var name=Path.GetFileName(path);
        return PrivateCacheNames.Contains(name) || Regex.IsMatch(name,
            @"\A(?:Cookies|Login Data|Web Data|History)(?: For Account)?[-.](?:journal|wal|shm)\z",RegexOptions.IgnoreCase);
    }
    internal static List<string> Roots(Item app,bool reset){
        var roots=new List<string>();
        if(!reset && app.Temp!=""){if(Directory.Exists(app.Temp)){SafePath(app.Temp);roots.Add(app.Temp);}return roots;}
        if(reset && app.Spotify && Directory.Exists(app.AccountFolder)){SafePath(app.AccountFolder);roots.Add(app.AccountFolder);}
        if(app.Data=="" || !Directory.Exists(app.Data))return roots;SafePath(app.Data);
        if(!reset && app.KnownCaches){
            var candidates=new List<string>();
            if(app.ProcessName=="firefox"){
                string firefoxProfiles=Path.Combine(app.Data,"Profiles");
                if(Directory.Exists(firefoxProfiles)){
                    SafePath(firefoxProfiles);
                    foreach(string profile in Directory.EnumerateDirectories(firefoxProfiles))
                        foreach(string rel in new[]{"cache2","startupCache","shader-cache"})candidates.Add(Path.Combine(profile,rel));
                }
            }else if(app.Browser){
                candidates.AddRange(CacheFolders.Where(rel=>rel!="Cache" && rel!="Code Cache" && rel!="Media Cache").Select(rel=>Path.Combine(app.Data,rel)));
                foreach(string profile in Directory.EnumerateDirectories(app.Data).Where(path=>
                    Regex.IsMatch(Path.GetFileName(path),@"\A(?:Default|Guest Profile|System Profile|Profile [0-9]+)\z",RegexOptions.IgnoreCase)))
                    candidates.AddRange(AppCacheFolders(profile,false));
            }else{
                candidates.AddRange(AppCacheFolders(app.Spotify?Path.Combine(app.Data,"Browser"):app.Data,app.ProcessName=="Code"));
            }
            return candidates.Distinct(StringComparer.OrdinalIgnoreCase).Where(Directory.Exists).ToList();
        }
        if(app.Spotify){
            foreach(string rel in reset?new[]{@"Browser\Cache\Cache_Data","Data","Storage"}:new[]{@"Browser\Cache\Cache_Data"}){
                var path=Path.Combine(app.Data,rel);if(Directory.Exists(path)){SafePath(path);roots.Add(path);}
            }
            return roots;
        }
        if(reset){roots.Add(app.Data);return roots;}
        string[] profiles=app.Browser?Directory.GetDirectories(app.Data).Where(path=>Regex.IsMatch(Path.GetFileName(path),@"^(Default|Profile [1-9][0-9]*)$")).ToArray():new[]{app.Data};
        foreach(string profile in profiles){
            string cache=Path.Combine(profile,@"Cache\Cache_Data");if(Directory.Exists(cache)){SafePath(cache);roots.Add(cache);}
        }
        return roots;
    }
    static bool Running(string name){
        var processes=Process.GetProcessesByName(name);foreach(var process in processes)process.Dispose();return processes.Length>0;
    }
    internal static string Clean(Item app,bool reset,CancellationToken stop,bool simulate=false,Outcome report=null){
        if(report==null)report=new Outcome{Job=new Job{App=app,Requested=reset?1:0}};
        report.State="Omitida";
        if(reset && app.CacheOnly)return report.Diagnostic="Solo hay una regla de caché; no se restablecen los perfiles.";
        if(app.Data=="" && app.Temp=="")return report.Diagnostic="Sin regla de datos identificada.";
        if(!simulate && app.ProcessName!="" && Running(app.ProcessName))return report.Diagnostic="La aplicación está abierta. Ciérrala antes de limpiar o restablecer.";
        report.Counted=true;
        var roots=Roots(app,reset);
        int ignored=0;
        bool safeCache=!reset && app.KnownCaches;
        foreach(string root in roots){
            var pending=new Stack<string>();pending.Push(root);
            while(pending.Count>0){
                stop.ThrowIfCancellationRequested();string dir=pending.Pop();
                if(!report.Job.Allows(dir) || (safeCache && !String.Equals(root,dir,StringComparison.OrdinalIgnoreCase) && PrivateCacheEntry(dir))){report.Protected++;if(simulate && report.Exclusions.Count<12)report.Exclusions.Add(dir);continue;}
                try{
                    SafePath(dir);
                    foreach(string file in Directory.EnumerateFiles(dir)){
                        stop.ThrowIfCancellationRequested();
                        if(!reset && !safeCache && app.Temp=="" && !Regex.IsMatch(Path.GetFileName(file),@"\A[0-9a-f]{16}_[01s]\z")){ignored++;continue;}
                        if(!report.Job.Allows(file) || (safeCache && PrivateCacheEntry(file))){report.Protected++;if(simulate && report.Exclusions.Count<12)report.Exclusions.Add(file);continue;}
                        try{report.Bytes+=Guard.ProcessFile(file,simulate);report.Files++;if(simulate && report.Candidates.Count<50)report.Candidates.Add(file);}catch(Exception ex){report.Skip(file,ex);}
                    }
                    if(reset || safeCache || app.Temp!="")foreach(string child in Directory.EnumerateDirectories(dir))pending.Push(child);
                }catch(OperationCanceledException){throw;}catch(Exception ex){report.Skip(dir,ex);}
            }
        }
        report.State=report.Skipped>0?(report.Files>0?"Parcial":"Omitida"):report.Files>0?"Completada":"Sin cambios";
        if(report.Files==0)report.Diagnostic=roots.Count==0?"No se encontraron carpetas reconocidas para esta acción.":report.Skipped>0?"No se pudo procesar el contenido de las carpetas reconocidas. Revisa las incidencias.":report.Protected>0?"Solo se encontraron archivos o carpetas protegidos.":ignored>0?"Se encontraron archivos, pero ninguno coincide con la regla de limpieza.":"Las carpetas reconocidas no contienen archivos para esta acción.";
        return (simulate?"Archivos candidatos: ":"Archivos eliminados: ")+report.Files+" ("+Format(report.Bytes)+"). Omitidos: "+report.Skipped+"."+(report.Diagnostic==""?"":" "+report.Diagnostic);
    }
    static int PackageAction(Item app,bool remove){
        string script="$p=@(Get-AppxPackage | Where-Object {$_.PackageFullName -ceq $env:AZUL_PACKAGE -and !$_.IsFramework -and !$_.NonRemovable}); if($p.Count -ne 1){throw 'Paquete no disponible'}; "+
          (remove?"Remove-AppxPackage -Package $p[0].PackageFullName; if(@(Get-AppxPackage | Where-Object {$_.PackageFamilyName -eq $p[0].PackageFamilyName}).Count){exit 23}":"Reset-AppxPackage -Package $p[0].PackageFullName");
        using(var process=Process.Start(PS(script,app.Package))){process.StandardOutput.ReadToEnd();process.WaitForExit();return process.ExitCode;}
    }
    static bool StillRegistered(Item app){
        if(String.IsNullOrEmpty(app.RegistryId))return false;
        try{
            using(var baseKey=RegistryKey.OpenBaseKey(app.Hive,app.View))
            using(var catalog=baseKey.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall"))
            using(var entry=catalog==null?null:catalog.OpenSubKey(app.RegistryId))
                return entry!=null && String.Equals(Val(entry,"DisplayName"),app.Name,StringComparison.OrdinalIgnoreCase);
        }catch(UnauthorizedAccessException){return false;}catch(System.Security.SecurityException){return false;}catch(IOException){return false;}
    }
    internal static bool RegistrationGone(Item app){
        if(String.IsNullOrEmpty(app.RegistryId))return false;
        try{
            using(var baseKey=RegistryKey.OpenBaseKey(app.Hive,app.View))
            using(var catalog=baseKey.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall"))
                if(catalog!=null)using(var key=catalog.OpenSubKey(app.RegistryId))return key==null;
        }catch(System.Security.SecurityException){}catch(UnauthorizedAccessException){}catch(IOException){}
        return false;
    }
    internal static string FallbackSummary(string name,bool registered,string state,string detail){
        var install=registered?name+" sigue instalado.":"No se confirmó la desinstalación de "+name+".";
        if(state=="Sin cambios")return install+" Restablecimiento sin cambios: no había archivos que borrar. Espacio liberado: 0 B.";
        if(state=="Omitida")return install+" No se completó el restablecimiento: "+detail;
        if(state=="Parcial")return install+" Restablecimiento parcial. "+detail;
        if(state=="Alternativa" || state=="Completada")return install+" Se aplicó el restablecimiento como alternativa. "+detail;
        return install+" Falló el restablecimiento como alternativa. "+detail;
    }
    internal static string Run(Outcome report,CancellationToken stop){
        Item app=report.Job.App;int action=report.Job.Effective;report.State="Fallida";
        if(report.Simulation){
            if(action==0 || (action==1 && app.Package=="")){
                string note=Clean(app,action==1,stop,true,report);
                if(report.State=="Completada")report.State="Simulada";
                return note;
            }
            report.State="Solo plan";return "Operación delegada a Windows o al desinstalador. La simulación no la ejecuta y su tamaño es desconocido.";
        }
        if(action==0)return Clean(app,false,stop,false,report);
        string prefix="";bool packageStillRegistered=false;
        if(action==2 && app.CanRemove){
            int code;
            try{
                if(app.Package!="")code=PackageAction(app,true);
                else{
                    string args="",exe=app.Msi!=""?Path.Combine(Environment.SystemDirectory,"msiexec.exe"):Exe(app.Command,out args);
                    if(app.Msi!="")args="/x "+app.Msi+" /norestart";
                    SafePath(exe);
                    using(var process=Process.Start(new ProcessStartInfo(exe,args){UseShellExecute=true})){process.WaitForExit();code=process.ExitCode;}
                }
            }catch(Win32Exception error){if(error.NativeErrorCode==1223){report.State="Cancelada";return "Cancelado en Windows.";}prefix=error.Message+" ";code=-1;}
            catch(IOException error){prefix=error.Message+" ";code=-1;}
            catch(UnauthorizedAccessException error){prefix=error.Message+" ";code=-1;}
            if(code==0){
                bool gone=app.Package!="" || RegistrationGone(app);
                report.State=gone?"Desinstalada":"Por verificar";
                return gone?"Windows ya no registra esta instalación.":"El desinstalador terminó con código 0. La retirada del registro sigue sin confirmar.";
            }
            if(app.Package!="" && code==23)packageStillRegistered=true;
            if(code==3010 || code==1641){report.State="Reinicio";return "Windows solicita reiniciar para terminar.";}
            if(code==1602){report.State="Cancelada";return "Cancelado en el desinstalador.";}
            prefix+="Falló la desinstalación ("+code+"). ";
        }
        if(!app.CanReset)return prefix+"Restauración no disponible.";
        stop.ThrowIfCancellationRequested();
        if(app.Package!=""){
            bool ok=PackageAction(app,false)==0;
            report.State=ok?(action==2?"Alternativa":"Completada"):"Fallida";
            string note=ok?"Windows restableció el paquete para tu cuenta; no informó cuánto espacio liberó.":"Windows no pudo restablecer el paquete.";
            return action==2?prefix+FallbackSummary(app.Name,packageStillRegistered,report.State,note):note;
        }
        string result=Clean(app,true,stop,false,report);
        if(action!=2)return result;
        if(report.State=="Completada")report.State="Alternativa";
        return prefix+FallbackSummary(app.Name,StillRegistered(app),report.State,result);
    }
}
static class Guard {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr security,uint mode,uint flags,IntPtr template);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern uint GetFinalPathNameByHandle(SafeFileHandle file,StringBuilder name,uint capacity,uint flags);
    [StructLayout(LayoutKind.Sequential)]
    struct Info{
        public uint Attr;public System.Runtime.InteropServices.ComTypes.FILETIME Created,Access,Written;
        public uint Volume,SizeHi,SizeLo,Links,IdHi,IdLo;
    }
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool GetFileInformationByHandle(SafeFileHandle file,out Info info);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool SetFileInformationByHandle(SafeFileHandle file,int kind,ref byte disposition,uint size);
    internal static long ProcessFile(string path,bool simulate){
        using(var file=CreateFile(path,0x10080,0,IntPtr.Zero,3,0x00200000,IntPtr.Zero)){
            if(file.IsInvalid)throw new Win32Exception();
            var name=new StringBuilder(32768);Info info;
            if(GetFinalPathNameByHandle(file,name,(uint)name.Capacity,0)==0 || name.ToString()!=@"\\?\"+path || !GetFileInformationByHandle(file,out info) || info.Links!=1 || (info.Attr&0x1415)!=0)throw new IOException("Archivo protegido.");
            byte disposition=1;if(!simulate && !SetFileInformationByHandle(file,4,ref disposition,1))throw new Win32Exception();
            return ((long)info.SizeHi<<32)|info.SizeLo;
        }
    }
}
}
