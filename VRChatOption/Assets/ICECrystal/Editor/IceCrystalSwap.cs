using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace IceCrystalTools {
 public sealed class IceCrystalSwap : EditorWindow {
   internal const string SlotName="ModelSlot";
   internal static readonly string[] Roles={"Rim","RimEdge","Bridge","Shoulder","ShoulderTrim","Hinge","Pin","Temple","Modern","Relief","NoseArm","NoseMetal","NosePad","Screw","ScrewHole","LensL","LensR"};
   static readonly string[] Names={"left","right"};
   static readonly string[] Keys={"ICFitShort","ICFitLong"};
   GameObject source,model;
   string result;
   [MenuItem("Tools/ICE CRYSTAL/モデル換装")]
   static void Open() => GetWindow<IceCrystalSwap>("ICE CRYSTAL モデル換装");
   void OnEnable(){
     if(!source) source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ICECrystal/Ready/ICE_CRYSTAL_Ready.prefab");
   }
   void OnGUI(){
     EditorGUILayout.HelpBox("対応FBXに、現在の配色・伸縮・ヒンジ設定を移し、新しいPrefabを保存します。元のPrefabは変更しません。",MessageType.Info);
     source=(GameObject)EditorGUILayout.ObjectField("設定済みPrefab",source,typeof(GameObject),false);
     model=(GameObject)EditorGUILayout.ObjectField("換装先FBX",model,typeof(GameObject),false);
     using(new EditorGUI.DisabledScope(!source||!model||EditorApplication.isPlaying)){
       if(GUILayout.Button("換装したPrefabを別名保存")){
         try{
           var src=AssetDatabase.GetAssetPath(source);
           var dir=Path.GetDirectoryName(src).Replace('\\','/');
           var path=AssetDatabase.GenerateUniqueAssetPath(dir+"/"+source.name+"_Swap.prefab");
           var item=Swap(source,model,path);
           EditorGUIUtility.PingObject(item);
           result="保存しました: "+path;
         }catch(Exception e){ result=e.Message; }
       }
     }
     if(!string.IsNullOrEmpty(result)) EditorGUILayout.HelpBox(result,MessageType.None);
   }
   static void Check(bool condition,string message){
     if(!condition) throw new InvalidOperationException(message);
   }
   internal static Transform Find(GameObject root,string name){
      var matches=root.GetComponentsInChildren<Transform>(true).Where(t=>t.name==name).ToArray();
      Check(matches.Length==1,"部品名を一意に特定できません: "+name);
      return matches[0];
   }
   static Renderer[] Renderers(GameObject root) => root.GetComponentsInChildren<Renderer>(true).Where(r=>r is MeshRenderer||r is SkinnedMeshRenderer).ToArray();
   static Renderer Surface(GameObject root,string name){
      var r=Find(root,name).GetComponent<Renderer>();
      Check(r,"モデルに必要な部品がありません: "+name);
      return r;
   }
   internal static float Size(GameObject root){
     var renderers=Renderers(root);
     Check(renderers.Length>0,"メッシュがありません。");
     var b=renderers[0].bounds;
     foreach(var r in renderers) b.Encapsulate(r.bounds);
     var lensL=Surface(root,"IC_glasses_lens_left").bounds.center;
     var lensR=Surface(root,"IC_glasses_lens_right").bounds.center;
     var nose=(lensL+lensR)*.5f;
     Check(lensR.x-lensL.x>.05f && Mathf.Abs(lensR.y-lensL.y)<.01f && Mathf.Abs(lensR.z-lensL.z)<.01f
         && Surface(root,"IC_glasses_vine_left2").bounds.center.z<nose.z-.015f
         && Surface(root,"IC_glasses_vine_right2").bounds.center.z<nose.z-.015f,
         "正面の向き、左右、または実寸が想定と異なります。書き出し時の軸と単位を確認してください。");
     Check(b.size.x>=.125f && b.size.x<=.165f && b.size.y>.015f && b.size.y<.065f && b.size.z>.06f && b.size.z<.18f,
         "換装先が基準サイズの範囲外です: 幅 "+(b.size.x*1000).ToString("F1")+" mm。自動縮尺はしません。");
     return b.size.x;
   }
   internal static void Mount(GameObject model,Transform slot){
     // Normalize the origin to the bridge surface center without scaling the FBX.
     model.transform.SetParent(slot,false);
     var center=Surface(model,"IC_glasses_bridge").bounds.center;
     model.transform.localPosition-=slot.InverseTransformPoint(center);
   }
   static Dictionary<string,Material> Materials(GameObject model){
     var map=new Dictionary<string,Material>();
     foreach(var r in Renderers(model)) foreach(var mat in r.sharedMaterials){
       Check(mat && mat.name.StartsWith("IC_",StringComparison.Ordinal) && Roles.Contains(mat.name.Substring(3)),
         "部位ラベルが不明です: "+r.name+" / "+(mat?mat.name:"マテリアルなし"));
       if(map.TryGetValue(mat.name,out var prev)) Check(prev==mat,"同名の別マテリアルがあります: "+mat.name);
       map[mat.name]=mat;
     }
     Check(map.Count==Roles.Length,"17部位のマテリアルが揃っていません。");
     return map;
   }
   static int Shape(SkinnedMeshRenderer r,string name){
     Check(r && r.sharedMesh,"伸縮用メッシュが見つかりません。");
     for(int i=0;i<r.sharedMesh.blendShapeCount;i++){
       string actual=r.sharedMesh.GetBlendShapeName(i);
       if(actual==name||actual.EndsWith("."+name,StringComparison.Ordinal)) return i;
     }
     throw new InvalidOperationException("伸縮用ブレンドシェイプがありません: "+r.name+" / "+name);
   }
   static Quaternion Pose(Transform neutral,Transform part,Transform o,Transform f){
     Check(neutral.parent==part.parent && o.parent==part.parent && f.parent==part.parent,"ヒンジ参照の階層が不正です。");
     return part.localRotation;
   }
   static void CopyFit(GameObject source,GameObject target){
     foreach(var side in Names){
       var a=Surface(source,"IC_glasses_vine_"+side+"2") as SkinnedMeshRenderer;
       var b=Surface(target,"IC_glasses_vine_"+side+"2") as SkinnedMeshRenderer;
       foreach(var k in Keys) b.SetBlendShapeWeight(Shape(b,k),a.GetBlendShapeWeight(Shape(a,k)));
       string prefix="ICFit_"+side+"_";
       var from=Find(source,"HingePivot_"+side);var to=Find(target,"HingePivot_"+side);
       var n=Find(source,prefix+"Neutral"); var o=Find(source,prefix+"Out"); var f=Find(source,prefix+"Fold");
       var nn=Find(target,prefix+"Neutral"); var oo=Find(target,prefix+"Out"); var ff=Find(target,prefix+"Fold");
       var q=Pose(n,from,o,f); Pose(nn,to,oo,ff);
       Check(a.transform.parent==from && b.transform.parent==to,"耳当てとヒンジの親子関係が一致しません。");
       float d=Quaternion.Angle(n.localRotation,q);
       float maxOut=Quaternion.Angle(n.localRotation,o.localRotation);
       float maxFold=Quaternion.Angle(n.localRotation,f.localRotation);
       Check(maxOut>0.1f&&maxFold>0.1f,"元のヒンジ参照の角度が無効です。");
       float outT=Mathf.Clamp01(d/maxOut), foldT=Mathf.Clamp01(d/maxFold);
       if(d<.08f) to.localRotation=nn.localRotation;
       else if(Quaternion.Angle(q,Quaternion.Slerp(n.localRotation,o.localRotation,outT))<.15f)
         to.localRotation=Quaternion.Slerp(nn.localRotation,oo.localRotation,outT);
       else {
         Check(Quaternion.Angle(q,Quaternion.Slerp(n.localRotation,f.localRotation,foldT))<.15f,"非対応のヒンジ角度です。調整パネルで設定してください。");
         to.localRotation=Quaternion.Slerp(nn.localRotation,ff.localRotation,foldT);
       }
       PrefabUtility.RecordPrefabInstancePropertyModifications(b);
       PrefabUtility.RecordPrefabInstancePropertyModifications(to);
     }
   }
   public static GameObject Swap(GameObject source,GameObject model,string path){
     var sourcePath=AssetDatabase.GetAssetPath(source);
     var modelPath=AssetDatabase.GetAssetPath(model);
     Check(PrefabUtility.GetPrefabAssetType(source)==PrefabAssetType.Regular && !string.IsNullOrEmpty(sourcePath)&&sourcePath.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase),"設定済みPrefabを指定してください。");
     Check(PrefabUtility.GetPrefabAssetType(model)==PrefabAssetType.Model && !string.IsNullOrEmpty(modelPath)&&modelPath.EndsWith(".fbx",StringComparison.OrdinalIgnoreCase),"プロジェクト内の対応FBXを指定してください。");
     Check(AssetDatabase.LoadMainAssetAtPath(path)==null,"既存ファイルは上書きしません。");
     var root=PrefabUtility.LoadPrefabContents(sourcePath);
     try{
       var slot=root.transform.Find(SlotName);
       Check(slot && slot.childCount==1,"設定済みPrefabにModelSlotとそのモデルが必要です。");
       var old=slot.GetChild(0).gameObject;
       var colors=Materials(old);
       var imported=(GameObject)PrefabUtility.InstantiatePrefab(model,root.scene);
       Size(imported); Materials(imported);
       Mount(imported,slot);
       foreach(var r in Renderers(imported)){
         r.sharedMaterials=r.sharedMaterials.Select(m=>colors[m.name]).ToArray();
         PrefabUtility.RecordPrefabInstancePropertyModifications(r);
       }
       CopyFit(old,imported);
       PrefabUtility.RecordPrefabInstancePropertyModifications(imported.transform);
       UnityEngine.Object.DestroyImmediate(old);
       var saved=PrefabUtility.SaveAsPrefabAsset(root,path);
       Check(saved,"Prefabを保存できませんでした。");
       return saved;
     }finally{PrefabUtility.UnloadPrefabContents(root);}
   }
 }
}

