using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Azul;
class QARegression {
  static int failed;
  static string root;
  static void Test(string name,Func<bool> test){try{if(test()){Console.WriteLine("PASS "+name);return;}Console.WriteLine("FAIL "+name);}catch(Exception ex){Console.WriteLine("FAIL "+name+" :: "+ex.GetBaseException().Message);}failed++;}
  static Outcome Run(Item item,int action,bool dry=false,string keep=null,CancellationToken stop=default(CancellationToken)){
    var job=new Job{App=item,Requested=action};if(keep!=null)job.Keep.Add(keep);
    var row=new Outcome{Job=job,Simulation=dry};row.Note=Engine.Run(row,stop);return row;
  }
  static Item Fixture(string name){
    var home=Directory.CreateDirectory(Path.Combine(root,name)).FullName;
    if(Path.GetDirectoryName(home)!=root)throw new IOException("fixture outside root");
    var cache=Directory.CreateDirectory(Path.Combine(home,@"Default\Cache\Cache_Data")).FullName;
    File.WriteAllText(Path.Combine(cache,"1234567890abcdef_0"),"abc");
    File.WriteAllText(Path.Combine(cache,"Cookies"),"private");
    File.WriteAllText(Path.Combine(home,@"Default\Bookmarks"),"book");
    File.WriteAllText(Path.Combine(home,@"Default\Preferences"),"settings");
    return new Item{Name=name,Data=home,Browser=true,Location=home,Source="Instalado",Score=100};
  }
  static bool Has(Item app,string name){return File.Exists(Path.Combine(app.Data,@"Default\",name));}
  static int Main(string[] args){
    root=Directory.CreateDirectory(Path.Combine(Path.GetFullPath("qa-fixtures"),Guid.NewGuid().ToString("N"))).FullName;
    Test("preview_50_no_write",()=>{
      var app=Fixture("preview");for(int i=0;i<55;i++)File.WriteAllText(Path.Combine(app.Data,@"Default\Cache\Cache_Data",i.ToString("x16")+"_1"),"x");
      var r=Run(app,0,true);return r.Files==56&&r.Candidates.Count==50&&r.Bytes==58&&Has(app,@"Cache\Cache_Data\1234567890abcdef_0")&&Has(app,"Preferences");
    });
    Test("clean_only_recognized_cache",()=>{
      var app=Fixture("clean");var r=Run(app,0);
      return r.State=="Completada"&&r.Files==1&&r.Bytes==3&&!Has(app,@"Cache\Cache_Data\1234567890abcdef_0")&&Has(app,@"Cache\Cache_Data\Cookies")&&Has(app,"Bookmarks")&&Has(app,"Preferences");
    });
    Test("restore_protect_bookmarks",()=>{
      var app=Fixture("restore");var dry=Run(app,1,true,Job.Marks);var r=Run(app,1,false,Job.Marks);
      return r.State=="Completada"&&r.Files==3&&r.Protected==1&&dry.Exclusions.Count==1&&Has(app,"Bookmarks")&&!Has(app,"Preferences");
    });
    Test("failed_fake_uninstaller_runs_fallback_and_labels_it",()=>{
      var app=Fixture("fallback");app.Command="\""+args[0]+"\" 7";
      var r=Run(app,2);return r.State=="Alternativa"&&r.Note.Contains("Falló la desinstalación (7)")&&r.Note.Contains("No se confirmó la desinstalación")&&!Has(app,"Preferences");
    });
    Test("uninstaller_cancel_does_not_restore",()=>{
      var app=Fixture("cancel");app.Command="\""+args[0]+"\" 1602";var r=Run(app,2);
      return r.State=="Cancelada"&&Has(app,"Preferences");
    });
    Test("zero_exit_not_claimed_as_verified_uninstall",()=>{
      var app=Fixture("zero");app.Command="\""+args[0]+"\" 0";var r=Run(app,2);
      return r.State=="Por verificar"&&Has(app,"Preferences");
    });
    Test("keep_account_downgrades_uninstall_to_clean",()=>{
      var app=Fixture("account");app.Command="\""+args[0]+"\" 7";var r=Run(app,2,false,Job.Account);
      return r.Job.Effective==0&&r.State=="Completada"&&r.Files==1&&Has(app,"Preferences");
    });
    Test("windows_package_simulation_does_not_launch_package_action",()=>{
      var r=Run(new Item{Name="FakePackage",Package="NoPackageFixture"},2,true);
      return r.State=="Solo plan"&&!r.Counted;
    });
    Test("disk_search_can_cancel_and_filter_matches",()=>{
      var hits=new List<Item>();File.WriteAllText(Path.Combine(root,"CaseTest.exe"),"fake");
      try{Engine.Disk(root,"CaseTest.exe",hits.Add,new CancellationToken(true),delegate{});return false;}catch(OperationCanceledException){}
      Engine.Disk(root,"CaseTest.exe",hits.Add,CancellationToken.None,delegate{});
      return hits.Count==1&&new Filter{Origin=3,Affinity=2}.Accept(hits[0])&&!new Filter{Actionable=true}.Accept(hits[0]);
    });
    Test("different_locations_are_distinct_and_invalid_ignored",()=>{
      var first=Fixture("route-one");var second=Fixture("route-two");
      File.WriteAllText(Path.Combine(first.Data,"fixture-route.exe"),"one");
      File.WriteAllText(Path.Combine(second.Data,"fixture-route.exe"),"two");
      var rows=new List<Item>();Engine.Disk(root,"fixture-route",rows.Add,CancellationToken.None,delegate{});
      return rows.Count==2 && Discovery.Locations(rows[0],rows).Length==2 && Discovery.Locations(new Item{Name="Missing",Location=Path.Combine(root,"missing.exe")},rows).Length==0;
    });
    Test("fallback_reports_empty_scope_without_claiming_success",()=>{
      var empty=Directory.CreateDirectory(Path.Combine(root,"Empty")).FullName;
      var app=new Item{Name="Navegador de prueba",Source="Instalado",Data=empty};
      app.Command="\""+args[0]+"\" 93";
      var r=Run(app,2);
      return r.State=="Sin cambios"&&r.Note.Contains("93")&&r.Note.Contains("no había archivos que borrar")&&r.Note.Contains("0 B");
    });
    Test("fallback_statement_distinguishes_verified_registration",()=>{
      var verified=Engine.FallbackSummary("Navegador de prueba",true,"Sin cambios","");
      var unverified=Engine.FallbackSummary("Navegador de prueba",false,"Omitida","El navegador está abierto.");
      return verified.StartsWith("Navegador de prueba sigue instalado.")&&unverified.Contains("No se confirmó")&&unverified.Contains("está abierto");
    });
    Test("discord_cache_all_formats_but_not_credentials_or_offline_data",()=>{
      var home=Directory.CreateDirectory(Path.Combine(root,"DiscordFixture")).FullName;
      var names=new[]{@"Cache\Cache_Data\f_001230",@"Cache\Cache_Data\data_4",@"Cache\Cache_Data\index",
          @"Code Cache\js\nested\asset.custom",@"GPUCache\entry.db",@"Network\Cache\fresh"};
      var kept=new[]{@"Cache\Cache_Data\Cookies",@"Cache\Tokens\account.json",@"Cache\Local Storage\record",
          @"Service Worker\CacheStorage\offline",@"Local Storage\leveldb\001.ldb",@"Preferences",@"Cache\settings.json"};
      foreach(var relative in names.Concat(kept)){
          var target=Path.Combine(home,relative);Directory.CreateDirectory(Path.GetDirectoryName(target));File.WriteAllText(target,"xyz");
      }
      var app=new Item{Name="Discord",Data=home,KnownCaches=true};
      var dry=Run(app,0,true,Job.Account);
      if(dry.Files!=names.Length||dry.Bytes!=3*names.Length||names.Any(x=>!File.Exists(Path.Combine(home,x))))return false;
      var result=Run(app,0,false,Job.Account);
      return result.Files==names.Length && names.All(x=>!File.Exists(Path.Combine(home,x)))&&kept.All(x=>File.Exists(Path.Combine(home,x)));
    });
    Test("known_browser_checks_multiple_profiles_and_explains_zero",()=>{
      var app=Fixture("browser-caches");app.KnownCaches=true;
      var second=Directory.CreateDirectory(Path.Combine(app.Data,@"Profile 2\Code Cache\js")).FullName;
      File.WriteAllText(Path.Combine(second,"any_format"),"one");
      var clean=Run(app,0);
      var empty=Run(app,0,true);
      var missing=Run(new Item{Data=Path.Combine(root,"nonexistent"),KnownCaches=true},0,true);
      return clean.Files==2 && empty.Diagnostic.Contains("protegidos") && missing.Diagnostic.Contains("No se encontraron carpetas") && Has(app,"Preferences") && Has(app,"Bookmarks");
    });
    Console.WriteLine("FAILURES "+failed);return failed;
  }
}