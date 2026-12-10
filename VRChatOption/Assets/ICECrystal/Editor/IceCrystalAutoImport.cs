using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace IceCrystalTools {
 public static class IceCrystalAutoImport {
   const string ProfilePath="Assets/ICECrystal/ICE_Crystal_Color.fbx.meta";
   const string Generated="Assets/ICECrystalGenerated";
   static string Arg(string name) {
     var args=Environment.GetCommandLineArgs();
     int index=Array.IndexOf(args,name);
     if(index<0||index+1>=args.Length||string.IsNullOrWhiteSpace(args[index+1]))
       throw new ArgumentException("Missing "+name);
     return args[index+1];
   }
   public static void Batch() { Debug.Log("ICE_AUTO_PREFAB "+Import(Arg("-iceFbx"),Arg("-iceTemplate"),Arg("-iceName"))); }
   public static string Import(string fbx,string template,string name){
     if(!Path.IsPathRooted(fbx)||!File.Exists(fbx)||!fbx.EndsWith(".fbx",StringComparison.OrdinalIgnoreCase))
       throw new ArgumentException("FBX file required");
     if(!Regex.IsMatch(name,@"^[a-zA-Z0-9][a-zA-Z0-9_-]{0,47}$"))throw new ArgumentException("Invalid output name.");
     if(!File.Exists(ProfilePath))throw new FileNotFoundException("Import ICE CRYSTAL Unity fitting package first.",ProfilePath);
     var ready=AssetDatabase.LoadAssetAtPath<GameObject>(template);
     if(!ready||PrefabUtility.GetPrefabAssetType(ready)!=PrefabAssetType.Regular)
       throw new ArgumentException("Compatible settings prefab not found: "+template);
     if(!AssetDatabase.IsValidFolder(Generated))AssetDatabase.CreateFolder("Assets","ICECrystalGenerated");
     string identity=AssetDatabase.CreateFolder(Generated,name);
     string dir=AssetDatabase.GUIDToAssetPath(identity);
     if(string.IsNullOrEmpty(dir))throw new IOException("Could not create a new project folder.");
     try {
       string model=dir+"/"+name+".fbx";
       string meta=File.ReadAllText(ProfilePath);
       if(!Regex.IsMatch(meta,@"(?m)^guid: [0-9a-f]{32}\r?$"))throw new InvalidDataException("Importer GUID not found.");
       meta=Regex.Replace(meta,@"(?m)^guid: [0-9a-f]{32}","guid: "+GUID.Generate());
       File.WriteAllText(model+".meta",meta);
       File.Copy(fbx,model,false);
       AssetDatabase.ImportAsset(model,ImportAssetOptions.ForceSynchronousImport);
       var asset=AssetDatabase.LoadAssetAtPath<GameObject>(model);
       if(!asset)throw new IOException("FBX importer did not create a model.");
       string dest=dir+"/"+name+".prefab";
       IceCrystalSwap.Swap(ready,asset,dest);
       AssetDatabase.SaveAssets();
       return dest;
     } catch {
       AssetDatabase.DeleteAsset(dir);
       throw;
     }
   }
 }
}
