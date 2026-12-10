using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace IceCrystalTools {
 public sealed class IceCrystalReliefSelector : EditorWindow {
   internal const string Root="Assets/ICECrystal/Reliefs";
   internal static readonly string[] IDs={"snow","cloud","cat","shiba","shima-enaga"};
   static readonly string[] Labels={"雪の結晶","雲","黒猫","柴犬","シマエナガ"};
   internal static readonly string[] Sides={"left","right"};
   GameObject target;
   int choice;
   string result;
   [MenuItem("Tools/ICE CRYSTAL/レリーフ切替")]
   static void Open()=>GetWindow<IceCrystalReliefSelector>("ICE CRYSTAL レリーフ");
   void OnGUI(){
     EditorGUILayout.HelpBox("左右のレリーフ形状だけを切り替えます。現在の「レリーフ」の色や、ツル・装着の調整は変えません。",MessageType.Info);
     var next=(GameObject)EditorGUILayout.ObjectField("メガネのPrefab／シーン上のルート",target,typeof(GameObject),true);
     if(next!=target)Select(next);
     if(GUILayout.Button("Hierarchy / Project の選択を使う"))Select(Selection.activeGameObject);
     choice=EditorGUILayout.Popup("レリーフ",choice,Labels);
     bool asset=target&&EditorUtility.IsPersistent(target);
     using(new EditorGUI.DisabledScope(!target||EditorApplication.isPlaying)){
       if(GUILayout.Button(asset?"別名のPrefabを保存":"シーン上のメガネに反映")){
         try{
           if(asset) {
             var src=AssetDatabase.GetAssetPath(target);
             string parent=Path.GetDirectoryName(src).Replace('\\','/');
             var dest=AssetDatabase.GenerateUniqueAssetPath(parent+"/"+target.name+"_"+IDs[choice]+".prefab");
             var output=Copy(target,IDs[choice],dest);
             EditorGUIUtility.PingObject(output);
             result="保存しました: "+dest;
           }else{
             Apply(target,IDs[choice],true);
             result=Labels[choice]+"に切り替えました。";
           }
         }catch(Exception e){result=e.Message;}
       }
     }
     if(!string.IsNullOrEmpty(result)) EditorGUILayout.HelpBox(result,MessageType.None);
   }
   void Select(GameObject next){
     target=next;result=null;
     if(!target)return;
     try{
       var filter=Filter(target,"left");
       for(int i=0;i<IDs.Length;i++)
         if(filter.sharedMesh==MeshAsset(IDs[i],"left")){choice=i;break;}
     }catch(InvalidOperationException){}
   }
   internal static Mesh MeshAsset(string id,string side) =>
       AssetDatabase.LoadAssetAtPath<Mesh>(Root+"/"+id+"_"+side+".asset");
   internal static MeshFilter Filter(GameObject target,string side) {
     if(!target) throw new InvalidOperationException("対応するメガネを選択してください。");
     var matches=Array.FindAll(target.GetComponentsInChildren<MeshFilter>(true),
                               f=>f.name=="IC_glasses_cross_accent_"+side);
     if(matches.Length!=1)
       throw new InvalidOperationException("レリーフ部品が一対あるICE CRYSTALのルートを選択してください。");
     var r=matches[0].GetComponent<MeshRenderer>();
     if(!r || r.sharedMaterials.Length!=1 || !r.sharedMaterial)
       throw new InvalidOperationException("レリーフの材質欄がこのメガネの規約と一致しません。");
     return matches[0];
   }
   internal static void Apply(GameObject target,string id,bool undo){
     if(!Array.Exists(IDs,i=>i==id))throw new ArgumentException("未対応のレリーフです。");
     var a=Filter(target,"left");var b=Filter(target,"right");
     var ma=MeshAsset(id,"left");var mb=MeshAsset(id,"right");
     if(!ma||!mb||ma.subMeshCount!=1||mb.subMeshCount!=1)
       throw new InvalidOperationException("左右のレリーフメッシュが揃っていません。");
     if(undo)Undo.RecordObjects(new UnityEngine.Object[]{a,b},"ICE CRYSTAL レリーフ切替");
     a.sharedMesh=ma;b.sharedMesh=mb;
     PrefabUtility.RecordPrefabInstancePropertyModifications(a);
     PrefabUtility.RecordPrefabInstancePropertyModifications(b);
     if(undo){EditorSceneManager.MarkSceneDirty(target.scene);SceneView.RepaintAll();}
   }
   internal static GameObject Copy(GameObject source,string id,string dest){
     string src=AssetDatabase.GetAssetPath(source);
     if(PrefabUtility.GetPrefabAssetType(source)!=PrefabAssetType.Regular||
        !src.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase))
       throw new InvalidOperationException("設定済みの通常Prefabを選択してください。");
     if(AssetDatabase.LoadMainAssetAtPath(dest))throw new InvalidOperationException("既存のPrefabには上書きしません。");
     var contents=PrefabUtility.LoadPrefabContents(src);
     try{
       Apply(contents,id,false);
       var saved=PrefabUtility.SaveAsPrefabAsset(contents,dest);
       if(!saved)throw new IOException("Prefabの保存に失敗しました。");
       return saved;
     }finally{PrefabUtility.UnloadPrefabContents(contents);}
   }
 }
}
