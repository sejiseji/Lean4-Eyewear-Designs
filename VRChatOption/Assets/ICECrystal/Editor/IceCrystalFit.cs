using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace IceCrystalTools {
    public sealed class IceCrystalFit : EditorWindow {
        const float Original = .7f;
        GameObject target;
        readonly IceMountAdjustment mounting = new IceMountAdjustment();
        readonly Side[] sides = { new Side(), new Side() };
        float fold;
        string error;
        static readonly string[] Names = { "left", "right" };
        static readonly string[] Labels = { "左", "右" };

        sealed class Side {
            public Transform Pivot, Neutral, Out, Fold;
            public SkinnedMeshRenderer Mesh;
            public int Short, Long;
            public float Length = Original, Open;
        }

        [MenuItem("Tools/ICE CRYSTAL/ツル調整")]
        static void ShowPanel() => GetWindow<IceCrystalFit>("ICE CRYSTAL ツル調整");
        void OnEnable() {
            Selection.selectionChanged += Repaint;
            Undo.undoRedoPerformed += Refresh;
        }
        void OnDisable() {
            Selection.selectionChanged -= Repaint;
            Undo.undoRedoPerformed -= Refresh;
            mounting.Cancel();
        }
        void Refresh() {
            mounting.ForgetAfterUndo();
            if (target) Read(target);
            Repaint();
        }
        static float Stage(float x, int i) => i == 0 ? Mathf.Clamp01(x / .52f) : Mathf.Clamp01((x - .37f) / .63f);
        static float Ease(float x) => x * x * (3 - 2 * x);
        static float Unease(float x) {
            float lo = 0, hi = 1;
            for (int i = 0; i < 18; i++) {
                float mid = (lo + hi) * .5f;
                if (Ease(mid) < x) lo = mid; else hi = mid;
            }
            return (lo + hi) * .5f;
        }
        void Read(GameObject obj) {
            mounting.Bind(IceMountAdjustment.Slot(obj));
            target = obj;
            error = null;
            if (!target || EditorUtility.IsPersistent(target)) {
                error = "Hierarchy に配置したモデルのルートを選んでください。";
                return;
            }
            var map = new Dictionary<string, Transform>();
            foreach (var t in target.GetComponentsInChildren<Transform>(true)) {
                if (!t.name.StartsWith("ICFit_") && !t.name.StartsWith("HingePivot_") && !t.name.StartsWith("IC_glasses_vine_")) continue;
                if (map.ContainsKey(t.name)) { error = "複数のモデルが選択範囲にあります。1体のルートを指定してください。"; return; }
                map.Add(t.name, t);
            }
            fold = 0;
            for (int i = 0; i < sides.Length; i++) {
                var s = sides[i];
                string n = Names[i], m = "ICFit_" + n + "_";
                if (!map.TryGetValue("HingePivot_" + n, out s.Pivot) ||
                    !map.TryGetValue(m + "Neutral", out s.Neutral) ||
                    !map.TryGetValue(m + "Out", out s.Out) ||
                    !map.TryGetValue(m + "Fold", out s.Fold) ||
                    !map.TryGetValue("IC_glasses_vine_" + n + "2", out var tip) ||
                    tip.parent != s.Pivot || s.Neutral.parent != s.Pivot.parent ||
                    s.Out.parent != s.Pivot.parent || s.Fold.parent != s.Pivot.parent) {
                    error = "可動版FBXのルートを指定してください。初期版の配色用FBXには可動データがありません。";
                    return;
                }
                s.Mesh = tip.GetComponent<SkinnedMeshRenderer>();
                if (!s.Mesh || !s.Mesh.sharedMesh) { error = "ブレンドシェイプを取り込めていません。"; return; }
                s.Short = FindShape(s.Mesh.sharedMesh, "ICFitShort");
                s.Long = FindShape(s.Mesh.sharedMesh, "ICFitLong");
                if (s.Short < 0 || s.Long < 0) { error = "伸縮用ブレンドシェイプがありません。"; return; }
                s.Length = Mathf.Clamp01(Original - Original * s.Mesh.GetBlendShapeWeight(s.Short) / 100f
                    + (1 - Original) * s.Mesh.GetBlendShapeWeight(s.Long) / 100f);
                Quaternion q = s.Pivot.localRotation;
                float dist = Quaternion.Angle(s.Neutral.localRotation, q);
                s.Open = 0;
                if (dist > .05f) {
                    float outFraction = Mathf.Clamp01(dist / 10f);
                    if (Quaternion.Angle(q, Quaternion.Slerp(s.Neutral.localRotation, s.Out.localRotation, outFraction)) < .1f)
                        s.Open = outFraction * 10f;
                    else {
                        float amount = Unease(Mathf.Clamp01(dist / (i == 0 ? 87f : 74f)));
                        fold = Mathf.Max(fold, i == 0 ? amount * .52f : .37f + amount * .63f);
                    }
                }
            }
        }
        static int FindShape(Mesh mesh, string name) {
            for (int i = 0; i < mesh.blendShapeCount; i++) {
                string actual = mesh.GetBlendShapeName(i);
                if (actual == name || actual.EndsWith("." + name, System.StringComparison.Ordinal)) return i;
            }
            return -1;
        }
        void Apply() {
            if (!target || error != null) return;
            var changed = new List<Object>();
            foreach (var s in sides) { changed.Add(s.Pivot); changed.Add(s.Mesh); }
            Undo.RecordObjects(changed.ToArray(), "ICE CRYSTAL ツル調整");
            for (int i = 0; i < sides.Length; i++) {
                var s = sides[i];
                s.Mesh.SetBlendShapeWeight(s.Short, 100 * Mathf.Max(0, Original - s.Length) / Original);
                s.Mesh.SetBlendShapeWeight(s.Long, 100 * Mathf.Max(0, s.Length - Original) / (1 - Original));
                Quaternion start = Quaternion.Slerp(s.Neutral.localRotation, s.Out.localRotation, s.Open / 10);
                Quaternion end = Quaternion.Slerp(s.Neutral.localRotation, s.Fold.localRotation, Ease(Stage(fold, i)));
                s.Pivot.localRotation = fold == 0 ? start : end;
                PrefabUtility.RecordPrefabInstancePropertyModifications(s.Pivot);
                PrefabUtility.RecordPrefabInstancePropertyModifications(s.Mesh);
            }
            EditorSceneManager.MarkSceneDirty(target.scene);
            SceneView.RepaintAll();
        }
        void OnGUI() {
            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying)) {
                var obj = (GameObject)EditorGUILayout.ObjectField("対象モデル", target, typeof(GameObject), true);
                if (obj != target) Read(obj);
                if (GUILayout.Button("Hierarchy の選択を使う")) Read(Selection.activeGameObject);
                if (!target || error != null) {
                    EditorGUILayout.HelpBox(error ?? "可動版のモデルをシーンに配置し、ルートを指定します。", MessageType.Info);
                    return;
                }
                mounting.Draw(target);
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("左右の耳掛けの前後位置",EditorStyles.boldLabel);
                for (int i = 0; i < sides.Length; i++)
                    sides[i].Length = EditorGUILayout.Slider(Labels[i] + "の伸縮", sides[i].Length * 100, 0, 100) * .01f;
                fold = EditorGUILayout.Slider("左右連動の折りたたみ", fold, 0, 1);
                using (new EditorGUI.DisabledScope(fold > 0)) {
                    for (int i = 0; i < sides.Length; i++)
                        sides[i].Open = EditorGUILayout.Slider(Labels[i] + "の外開き（度）", sides[i].Open, 0, 10);
                }
                if (GUILayout.Button("選択モデルに反映")) Apply();
                if (GUILayout.Button("標準に戻して反映（伸縮70%、外開き0°）")) {
                    fold = 0;
                    foreach (var s in sides) { s.Length = Original; s.Open = 0; }
                    Apply();
                }
                EditorGUILayout.HelpBox("折りたたみでは左→右の順で動きます。外開きは折りたたみ0のとき有効です。", MessageType.None);
            }
        }
    }
}
