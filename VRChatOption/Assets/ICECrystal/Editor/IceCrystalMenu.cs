using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace IceCrystalTools {
 internal static class IceCrystalMenu {
   const string MA="nadena.dev.modular_avatar.core.";
   const string Label="メガネを外す";
   const string Carrier="ICE Crystal Menu";
   const BindingFlags Any=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
   static Type TypeNamed(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType(name,false)).FirstOrDefault(t=>t!=null);
   static void Set(object o,string n,object v){
     var f=o.GetType().GetField(n,Any);
     if(f!=null){f.SetValue(o,v);return;}
     var p=o.GetType().GetProperty(n,Any);
     if(p!=null && p.CanWrite){p.SetValue(o,v);return;}
     throw new InvalidOperationException("Modular Avatarの項目を設定できません: "+n);
   }
   static object Get(object o,string n){
     var f=o.GetType().GetField(n,Any);
     var p=o.GetType().GetProperty(n,Any);
     return f!=null?f.GetValue(o):p?.GetValue(o);
   }
   [MenuItem("Tools/ICE CRYSTAL/VRChatの着脱メニューを追加")]
   static void AddSelected(){
     try {
       var carrier=Install(Selection.activeGameObject);
       Selection.activeGameObject=carrier;
     }catch(Exception e){EditorUtility.DisplayDialog("着脱メニュー",e.GetBaseException().Message,"閉じる");}
   }
   internal static GameObject Install(GameObject selected){
     var slot=IceMountAdjustment.Slot(selected);
     if(!slot)throw new InvalidOperationException("HierarchyでICE CRYSTALの設定済みPrefabを選択してください。");
     var descriptor=TypeNamed("VRC.SDK3.Avatars.Components.VRCAvatarDescriptor");
     var itemType=TypeNamed(MA+"ModularAvatarMenuItem");
     var installer=TypeNamed(MA+"ModularAvatarMenuInstaller");
     var toggleType=TypeNamed(MA+"ModularAvatarObjectToggle");
     var refType=TypeNamed(MA+"AvatarObjectReference");
     var targetType=TypeNamed(MA+"ToggledObject");
     if(descriptor==null||itemType==null||installer==null||toggleType==null||refType==null||targetType==null)
       throw new InvalidOperationException("着脱メニューにはVRChat SDK – AvatarsとModular Avatarが必要です。");
     if(!slot.GetComponentInParent(descriptor,true))
       throw new InvalidOperationException("メガネPrefabをアバターのHead配下に置いてから実行してください。");
     var parent=slot.parent;
     var existing=parent.Find(Carrier);
     if(existing){
       if(existing.GetComponent(itemType)&&existing.GetComponent(installer)&&existing.GetComponent(toggleType))return existing.gameObject;
       throw new InvalidOperationException("同じ名前の別オブジェクトがあります。");
     }
     Undo.IncrementCurrentGroup();
     var group=Undo.GetCurrentGroup();
     Undo.SetCurrentGroupName("ICE CRYSTAL 着脱メニュー追加");
     try{
       var carrier=new GameObject(Carrier);
       Undo.RegisterCreatedObjectUndo(carrier,"ICE CRYSTAL 着脱メニュー追加");
       Undo.SetTransformParent(carrier.transform,parent,"ICE CRYSTAL 着脱メニュー追加");
       carrier.transform.localPosition=Vector3.zero;carrier.transform.localRotation=Quaternion.identity;carrier.transform.localScale=Vector3.one;
       var item=Undo.AddComponent(carrier,itemType);
       var control=Get(item,"PortableControl") ?? Get(item,"Control");
       if(control==null){
         var member=itemType.GetField("Control",Any);
         if(member==null) throw new InvalidOperationException("対応するModular Avatarのメニュー設定が見つかりません。");
         control=Activator.CreateInstance(member.FieldType);
         Set(item,"Control",control);
       }
       var upper=control.GetType().GetProperty("Type",Any)!=null;
       string typeKey=upper?"Type":"type";
       var typeField=control.GetType().GetField(typeKey,Any);
       var typeProp=control.GetType().GetProperty(typeKey,Any);
       var typeEnum=typeField?.FieldType??typeProp?.PropertyType;
       if(typeEnum==null)throw new InvalidOperationException("Modular Avatarのメニュー形式が未対応です。");
       Set(control,typeKey,Enum.Parse(typeEnum,"Toggle"));
       Set(control,upper?"Value":"value",1f);
       Set(item,"label",Label);Set(item,"isDefault",false);Set(item,"isSaved",false);Set(item,"isSynced",true);Set(item,"automaticValue",true);
       Undo.AddComponent(carrier,installer);
       var toggle=Undo.AddComponent(carrier,toggleType);
       var reference=Activator.CreateInstance(refType);
       refType.GetMethod("Set",new[]{typeof(GameObject)}).Invoke(reference,new object[]{slot.gameObject});
       var entry=Activator.CreateInstance(targetType);
       Set(entry,"Object",reference);Set(entry,"Active",false);
       ((IList)Get(toggle,"Objects")).Add(entry);
       if(!slot.gameObject.activeSelf){Undo.RecordObject(slot.gameObject,"初期状態でメガネを表示");slot.gameObject.SetActive(true);}
       EditorUtility.SetDirty(item);EditorUtility.SetDirty(toggle);
       EditorSceneManager.MarkSceneDirty(parent.gameObject.scene);
       Undo.CollapseUndoOperations(group);
       return carrier;
     }catch{Undo.RevertAllDownToGroup(group);throw;}
   }
 }
}
