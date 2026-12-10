using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace IceCrystalTools {
    public sealed class IceCrystalColors : EditorWindow {
        static readonly string[] Keys = {
            "Rim","RimEdge","Bridge","Shoulder","ShoulderTrim","Hinge","Pin","Temple","Modern","Relief",
            "NoseArm","NoseMetal","NosePad","Screw","ScrewHole","LensL","LensR"
        };
        static readonly string[] Labels = {
            "リム","リム面取り","ブリッジ","接合カバー","接合カバーの縁","ヒンジ","軸ピン","テンプル","耳当て（モダン）","レリーフ",
            "鼻あてアーム","鼻あて金具","鼻パッド","ネジ","ネジ穴","左レンズ","右レンズ"
        };
        static readonly string[] Names = {"寒色","暖色","Silver（旧版配色ベース）","Kurobuchi（旧版配色ベース）"};
        static readonly string[][] Palettes = {
          new[] {"303238","91A9B7","303238","365C79","91A9B7","909BAB","B0BAC6","91A9B7","2A4B65","B8DCEB","B0BAC6","90A3B4","CBDAE3","B0BAC6","303238","EEF7FF","EEF7FF"},
          new[] {"A43229","C58B70","A43229","C95E30","CB784C","B29E8F","D3B8A4","CB784C","9D371F","F1CBA0","E1E7E7","DC9479","E9B8A9","D3D9DC","80342D","FFF5EB","FFF5EB"},
          new[] {"CCCCCC","C9CFD4","CCCCCC","CCCCCC","E1E7E7","E1E7E7","D3D9DC","CCCCCC","40454D","E6E6E6","E1E7E7","CCCCCC","E6E6E6","D3D9DC","3E434D","E6E6E6","E6E6E6"},
          new[] {"0D0D0D","444954","0D0D0D","0D0D0D","E1E7E7","E1E7E7","D3D9DC","0D0D0D","0D0D0D","ECECEC","E1E7E7","E1E7E7","ECECEC","D3D9DC","0D0D0D","ECECEC","ECECEC"}
        };
        Color[] palette;
        int preset;
        Vector2 scroll;
        GameObject model;
        [MenuItem("Tools/ICE CRYSTAL/配色")]
        static void Open() => GetWindow<IceCrystalColors>("ICE CRYSTAL 配色");
        void ReadPreset(int n) {
            palette = new Color[Keys.Length];
            for (int i=0; i<Keys.Length; i++) {
                var alpha = i>=15 ? "1F" : i==12 ? "85" : "FF";
                ColorUtility.TryParseHtmlString("#"+Palettes[n][i]+alpha,out palette[i]);
            }
        }
        void OnGUI() {
            if (palette==null) ReadPreset(preset);
            model=(GameObject)EditorGUILayout.ObjectField("シーン上のメガネ", model, typeof(GameObject), true);
            if (GUILayout.Button("Hierarchyの選択を使用")) model=Selection.activeGameObject;
            EditorGUI.BeginChangeCheck();
            var next=EditorGUILayout.Popup("プリセット",preset,Names);
            if (EditorGUI.EndChangeCheck()) { preset=next; ReadPreset(preset); }
            scroll=EditorGUILayout.BeginScrollView(scroll);
            for (int i=0;i<Keys.Length;i++) palette[i]=EditorGUILayout.ColorField(new GUIContent(Labels[i]),palette[i],true,i==12 || i>=15,false);
            EditorGUILayout.EndScrollView();
            EditorGUILayout.HelpBox("適用ごとに専用のマテリアルを新規保存します。元の素材や他のメガネは変更しません。", MessageType.Info);
            using(new EditorGUI.DisabledScope(model==null || EditorUtility.IsPersistent(model))) {
                if (GUILayout.Button("新しいマテリアルを作って適用")) {
                    try { Apply(model,palette); }
                    catch(Exception e) { EditorUtility.DisplayDialog("適用できませんでした",e.Message,"閉じる"); }
                }
            }
        }
        static void Apply(GameObject target,Color[] colors) {
            var renderers=target.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
            if (renderers.Count(r=>r.name=="IC_glasses_bridge")!=1) throw new InvalidOperationException("対応するメガネ1つのルートを選択してください。");
            var plans=new int[renderers.Length][];
            var roles=new HashSet<int>();
            for (int i=0;i<renderers.Length;i++) {
                var src=renderers[i].sharedMaterials;
                plans[i]=new int[src.Length];
                if(src.Length==0) throw new InvalidOperationException("空のマテリアルスロットがあります。");
                for (int j=0;j<src.Length;j++) {
                    string name=src[j]==null ? "" : src[j].name;
                    int role=name.StartsWith("IC_",StringComparison.Ordinal) ? Array.IndexOf(Keys,name.Substring(3)) : -1;
                    if(role<0) throw new InvalidOperationException("対応するマテリアルがありません: "+renderers[i].name+" / "+name);
                    plans[i][j]=role; roles.Add(role);
                }
            }
            if(roles.Count!=Keys.Length) throw new InvalidOperationException("必要な部位が揃っていません。");
            var shader=Shader.Find("Standard");
            if (shader==null || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline!=null)
                throw new InvalidOperationException("UnityのBuilt-in Render Pipelineで使用してください。");
            var folder=AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder("Assets","ICECrystal_ColorSet"));
            if(string.IsNullOrEmpty(folder)) throw new InvalidOperationException("配色保存フォルダを作成できません。");
            var sets=new Material[Keys.Length];
            try {
                for(int i=0;i<sets.Length;i++) {
                    bool clear=i==12 || i>=15;
                    var key=Keys[i];
                    var m=new Material(shader) { name="IC_"+key, color=colors[i] };
                    bool metal=key=="Temple"||key=="Hinge"||key=="Pin"||key=="NoseArm"||key=="NoseMetal"||key=="Screw"||key=="ShoulderTrim"||key=="RimEdge";
                    m.SetFloat("_Metallic",metal ? .58f : 0);
                    m.SetFloat("_Glossiness",key=="Modern" ? .80f : clear ? .89f : .61f);
                    if(clear) {
                        m.SetFloat("_Mode",3);
                        m.SetOverrideTag("RenderType","Transparent");
                        m.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.One);
                        m.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                        m.SetInt("_ZWrite",0);
                        m.DisableKeyword("_ALPHATEST_ON");
                        m.DisableKeyword("_ALPHABLEND_ON");
                        m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                        m.renderQueue=key.StartsWith("Lens",StringComparison.Ordinal) ? 3100 : 3000;
                    }
                    AssetDatabase.CreateAsset(m,folder+"/"+m.name+".mat");
                    sets[i]=m;
                }
                AssetDatabase.SaveAssets();
            } catch {
                AssetDatabase.DeleteAsset(folder);
                throw;
            }
            Undo.RecordObjects(renderers,"Apply ICE CRYSTAL palette");
            for(int i=0;i<renderers.Length;i++) {
                var replacement=new Material[plans[i].Length];
                for(int j=0;j<replacement.Length;j++) replacement[j]=sets[plans[i][j]];
                renderers[i].sharedMaterials=replacement;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderers[i]);
            }
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<DefaultAsset>(folder));
        }
    }
}
