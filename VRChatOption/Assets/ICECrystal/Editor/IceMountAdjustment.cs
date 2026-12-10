using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace IceCrystalTools {
 internal sealed class IceMountAdjustment {
   Transform mount;
   Quaternion baseRotation;
   Vector3 baseScale;
   float pitch, scale;
   bool pending;
   internal static Transform Slot(GameObject selected) {
     if(!selected || EditorUtility.IsPersistent(selected)) return null;
     for(var t=selected.transform;t;t=t.parent){
       var slot=t.Find("ModelSlot");
       if(slot && slot.childCount==1 &&
           slot.GetChild(0).GetComponentsInChildren<Transform>(true)
              .AnyName("IC_glasses_bridge"))
         return slot;
     }
     return null;
   }
   internal void Bind(Transform next) {
     if(mount==next)return;
     Cancel();mount=next;ReadBaseline();
   }
   void ReadBaseline() {
     if(!mount)return;
     baseRotation=mount.localRotation;baseScale=mount.localScale;
   }
   internal void ForgetAfterUndo() {
     pitch=scale=0;pending=false;ReadBaseline();
   }
   internal bool Preview(float adjustPitch,float adjustScale) {
     if(!mount || !mount.gameObject.scene.IsValid()) return false;
     if(!pending) ReadBaseline();
     pitch=Mathf.Clamp(adjustPitch,-30,30);
     scale=Mathf.Clamp(adjustScale,-.1f,.1f);
     var v=baseScale+Vector3.one*scale;
     if (Mathf.Min(v.x,Mathf.Min(v.y,v.z))<=.001f) {
       Cancel(); return false;
     }
     pending=pitch!=0 || scale!=0;
     mount.localRotation=pitch==0 ? baseRotation : Quaternion.Euler(baseRotation.eulerAngles+Vector3.right*pitch);
     mount.localScale=v;
     SceneView.RepaintAll();
     return true;
   }
   internal void Confirm() {
     if(!mount || !pending)return;
     var newRotation=mount.localRotation;var newScale=mount.localScale;
     mount.localRotation=baseRotation;mount.localScale=baseScale;
     Undo.RegisterCompleteObjectUndo(mount,"ICE CRYSTAL 装着調整を確定");
     mount.localRotation=newRotation;mount.localScale=newScale;
     PrefabUtility.RecordPrefabInstancePropertyModifications(mount);
     EditorSceneManager.MarkSceneDirty(mount.gameObject.scene);
     ForgetAfterUndo();SceneView.RepaintAll();
   }
   internal void Cancel() {
     if(mount && pending){mount.localRotation=baseRotation;mount.localScale=baseScale;SceneView.RepaintAll();}
     pitch=scale=0;pending=false;
   }
   internal void Draw(GameObject selected) {
     Bind(Slot(selected));
     if(!mount)return;
     EditorGUILayout.Space();
     EditorGUILayout.LabelField("メガネ全体の装着調整",EditorStyles.boldLabel);
     EditorGUI.BeginChangeCheck();
     float nextPitch=EditorGUILayout.Slider("上下の傾き X（度）",pitch,-30,30);
     float nextScale=EditorGUILayout.Slider("全体サイズの差分",scale,-.1f,.1f);
     if(EditorGUI.EndChangeCheck()) Preview(nextPitch,nextScale);
     using(new EditorGUI.DisabledScope(!pending)){
       EditorGUILayout.BeginHorizontal();
       if(GUILayout.Button("装着調整を確定")) Confirm();
       if(GUILayout.Button("プレビューを取り消す")) Cancel();
       EditorGUILayout.EndHorizontal();
     }
   }
 }
 internal static class IceMountSearch {
   internal static bool AnyName(this Transform[] list,string name){
     foreach(var t in list) if(t.name==name)return true;
     return false;
   }
 }
}

