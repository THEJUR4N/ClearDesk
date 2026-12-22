using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;

namespace Azul {
class HistoryEntry {
    public string Id, Name, State, Batch, Diagnostic;
    public readonly Dictionary<string,long[]> Before=new Dictionary<string,long[]>(),After=new Dictionary<string,long[]>();
    public DateTime At;
    public int Requested, Effective, Files, Skipped, Protected;
    public long Bytes;
    public bool Counted;
}
class ActivityLog {
    internal const int Limit=1000;
    readonly string path;
    readonly List<HistoryEntry> entries=new List<HistoryEntry>();
    bool unreadable;
    public string Warning {get;private set;}
    public ActivityLog():this(DefaultPath()){}
    static string DefaultPath(){
        var folder=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return String.IsNullOrEmpty(folder)?"":Path.Combine(folder,"ClearDesk","historial.xml");
    }
    public ActivityLog(string path){
        this.path=path;Warning="";
        try{
            if(path=="")throw new IOException();
            using(var file=File.OpenRead(path))
            using(var reader=XmlReader.Create(file,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=2000000})){
                var doc=new XmlDocument{XmlResolver=null};
                doc.Load(reader);
                if(doc.DocumentElement==null || doc.DocumentElement.Name!="cleardesk-historial")throw new XmlException();
                foreach(XmlElement node in doc.DocumentElement.SelectNodes("operacion")){
                    DateTime at;int requested,effective;
                    if(node.GetAttribute("id")=="" || !DateTime.TryParseExact(node.GetAttribute("at"),"o",CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out at)
                       || !Int32.TryParse(node.GetAttribute("requested"),out requested) || !Int32.TryParse(node.GetAttribute("effective"),out effective)
                       || requested<0 || requested>=Engine.Actions.Length || effective<0 || effective>=Engine.Actions.Length)continue;
                    var entry=new HistoryEntry{Id=node.GetAttribute("id"),Name=node.GetAttribute("name"),State=node.GetAttribute("state"),Diagnostic=node.GetAttribute("diagnostic"),At=at,Batch=node.GetAttribute("batch"),
                        Requested=requested,Effective=effective,Files=(int)Math.Min(Int32.MaxValue,ReadNumber(node,"files")),
                        Bytes=ReadNumber(node,"bytes"),Skipped=(int)Math.Min(Int32.MaxValue,ReadNumber(node,"skipped")),
                        Protected=(int)Math.Min(Int32.MaxValue,ReadNumber(node,"protected")),Counted=node.GetAttribute("counted")=="1"};
                    foreach(XmlElement volume in node.SelectNodes("volumen")){
                        var drive=volume.GetAttribute("drive");
                        if(!IsDrive(drive))continue;
                        entry.Before[drive]=new[]{ReadNumber(volume,"before"),ReadNumber(volume,"oldCapacity")};
                        entry.After[drive]=new[]{ReadNumber(volume,"after"),ReadNumber(volume,"capacity")};
                    }
                    entries.Add(entry);
                    if(entries.Count==Limit)break;
                }
            }
        }catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
        catch(XmlException){WarnRead();}catch(IOException){WarnRead();}catch(UnauthorizedAccessException){WarnRead();}catch(System.Security.SecurityException){WarnRead();}
    }
    static long ReadNumber(XmlElement element,string key){long value;return Int64.TryParse(element.GetAttribute(key),out value)?Math.Max(0,value):0;}
    internal HistoryEntry[] Snapshot(){return entries.OrderByDescending(row=>row.At).ToArray();}
    static bool IsDrive(string name){return name.Length==3 && name[1]==':' && name[2]=='\\' && Char.IsLetter(name[0]);}
    internal HistoryEntry[] ForReport(HistoryEntry selected){
        return entries.Where(row=>row.Id==selected.Id || (!String.IsNullOrEmpty(selected.Batch)&&row.Batch==selected.Batch)).OrderBy(row=>row.At).ToArray();
    }
    internal void Record(IEnumerable<Outcome> results,Dictionary<string,long[]> before=null,Dictionary<string,long[]> after=null){
        bool modified=false;
        string batch=Guid.NewGuid().ToString("N");
        foreach(var result in results.Where(row=>!row.Simulation)){
            if(result.LogId==null){result.LogId=Guid.NewGuid().ToString("N");result.LogTime=DateTime.UtcNow;}
            var previous=entries.FindIndex(row=>row.Id==result.LogId);
            var entry=new HistoryEntry{Id=result.LogId,At=result.LogTime,Name=result.Job.App.Name,State=result.State,Diagnostic=result.Diagnostic,Batch=previous>=0?entries[previous].Batch:batch,
                Requested=result.Job.Requested,Effective=result.Job.Effective,Bytes=result.Bytes,Files=result.Files,
                Skipped=result.Skipped,Protected=result.Protected,Counted=result.Counted};
            var first=previous>=0?entries[previous].Before:before;
            var last=previous>=0&&after==null?entries[previous].After:after;
            if(first!=null&&last!=null)foreach(var drive in first.Keys.Where(key=>IsDrive(key)&&last.ContainsKey(key))){entry.Before[drive]=first[drive];entry.After[drive]=last[drive];}
            if(previous<0)entries.Insert(0,entry);else entries[previous]=entry;
            modified=true;
        }
        if(!modified)return;
        if(entries.Count>Limit)entries.RemoveRange(Limit,entries.Count-Limit);
        if(unreadable)return;
        string temp=null;
        try{
            if(path=="")throw new IOException();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            using(var writer=XmlWriter.Create(temp,new XmlWriterSettings{Indent=true,CheckCharacters=false})){
                writer.WriteStartElement("cleardesk-historial");
                foreach(var row in entries){
                    writer.WriteStartElement("operacion");
                    writer.WriteAttributeString("id",row.Id);
                    writer.WriteAttributeString("at",row.At.ToUniversalTime().ToString("o",CultureInfo.InvariantCulture));
                    writer.WriteAttributeString("batch",row.Batch??"");
                    writer.WriteAttributeString("name",ValidXml(row.Name));
                    writer.WriteAttributeString("state",ValidXml(row.State));
                    writer.WriteAttributeString("diagnostic",ValidXml(row.Diagnostic));
                    writer.WriteAttributeString("requested",row.Requested.ToString(CultureInfo.InvariantCulture));
                    writer.WriteAttributeString("effective",row.Effective.ToString(CultureInfo.InvariantCulture));
                    writer.WriteAttributeString("bytes",row.Bytes.ToString(CultureInfo.InvariantCulture));
                    writer.WriteAttributeString("files",row.Files.ToString(CultureInfo.InvariantCulture));
                    writer.WriteAttributeString("skipped",row.Skipped.ToString(CultureInfo.InvariantCulture));
                    writer.WriteAttributeString("protected",row.Protected.ToString(CultureInfo.InvariantCulture));
                    writer.WriteAttributeString("counted",row.Counted?"1":"0");
                    foreach(var drive in row.Before.Keys){
                        writer.WriteStartElement("volumen");writer.WriteAttributeString("drive",drive);
                        writer.WriteAttributeString("before",row.Before[drive][0].ToString(CultureInfo.InvariantCulture));
                        writer.WriteAttributeString("oldCapacity",row.Before[drive][1].ToString(CultureInfo.InvariantCulture));
                        writer.WriteAttributeString("after",row.After[drive][0].ToString(CultureInfo.InvariantCulture));
                        writer.WriteAttributeString("capacity",row.After[drive][1].ToString(CultureInfo.InvariantCulture));writer.WriteEndElement();
                    }
                    writer.WriteEndElement();
                }
                writer.WriteEndElement();
            }
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
            Warning="";
        }catch(IOException){WarnWrite();}catch(UnauthorizedAccessException){WarnWrite();}catch(System.Security.SecurityException){WarnWrite();}
        finally{if(temp!=null)try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}}
    }
    void WarnRead(){unreadable=true;Warning="No se pudo leer el historial guardado. Los nuevos resultados solo estarán disponibles en esta sesión; el archivo anterior se conservó.";}
    void WarnWrite(){Warning="No se pudo guardar el historial. Los resultados nuevos siguen disponibles en esta sesión.";}
    static string ValidXml(string input){
        return String.Concat((input??"").Take(256).Where(XmlConvert.IsXmlChar));
    }
}
}