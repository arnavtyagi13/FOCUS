using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

/// <summary>Bounded JSON files with durable atomic replacement. Callers serialize mutations.</summary>
internal static class LocalJsonStore {
    internal static Dictionary<string,object> Read(string path,int maxCharacters=1048576){
        if(Directory.Exists(path))throw new InvalidDataException("Expected a data file at "+Path.GetFileName(path)+", but found a directory.");
        if(!File.Exists(path))return null;
        try{
            using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                if(stream.Length>(long)maxCharacters*4)throw new InvalidDataException("File exceeds its storage limit.");
                using(var reader=new StreamReader(stream,new UTF8Encoding(false,true),true)){
                    var value=new JavaScriptSerializer{MaxJsonLength=maxCharacters}.DeserializeObject(reader.ReadToEnd()) as Dictionary<string,object>;
                    if(value==null)throw new InvalidDataException("Expected a JSON object.");
                    return value;
                }
            }
        }catch(ArgumentException error){throw new InvalidDataException("Invalid JSON in "+Path.GetFileName(path)+". Restore a verified backup; the file was not reset.",error);}
    }
    internal static void Write(string path,object value,int maxCharacters=1048576,bool durable=false){
        string text=new JavaScriptSerializer{MaxJsonLength=maxCharacters}.Serialize(value);
        Directory.CreateDirectory(Path.GetDirectoryName(path));string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                byte[] bytes=new UTF8Encoding(false,true).GetBytes(text);stream.Write(bytes,0,bytes.Length);stream.Flush(durable);
            }
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal static string Backup(string path){
        string directory=Path.Combine(Path.GetDirectoryName(path),"backups");Directory.CreateDirectory(directory);
        string backup=Path.Combine(directory,Path.GetFileNameWithoutExtension(path)+"-"+Guid.NewGuid().ToString("N")+".json");
        using(var source=File.OpenRead(path))using(var copy=new FileStream(backup,FileMode.CreateNew,FileAccess.Write,FileShare.None)){source.CopyTo(copy);copy.Flush(true);}
        using(var sha=SHA256.Create())using(var source=File.OpenRead(path))using(var copy=File.OpenRead(backup)){
            if(!Convert.ToBase64String(sha.ComputeHash(source)).Equals(Convert.ToBase64String(sha.ComputeHash(copy)),StringComparison.Ordinal))throw new IOException("Data backup verification failed; migration was not applied.");
        }
        return backup;
    }
}
