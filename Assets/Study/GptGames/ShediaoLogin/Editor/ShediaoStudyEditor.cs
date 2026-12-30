using UnityEditor;
using UnityEngine;
using UnityEditor.SceneManagement;
using System.Collections.Generic;
using System.Linq;

namespace ShediaoLogin.Editor
{
    [CustomEditor(typeof(ShediaoStudy))]
    public sealed class ShediaoStudyEditor : UnityEditor.Editor
    {
        static readonly string[] Shots = { "1  原始构图", "2  人物", "3  仅衣装", "4  上身刺绣", "5  抬袖与披帛", "6  裙摆" };
        static readonly string[] Views = { "着色", "底色", "世界法线", "刺绣遮罩", "粗糙度", "织纹分区" };
        ShediaoStudy Study => (ShediaoStudy)target;

        [MenuItem("Tools/射雕登录界面/服装预览")]
        static void SelectStudy()
        {
            var study = Object.FindFirstObjectByType<ShediaoStudy>();
            if (!study && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene("Assets/Study/GptGames/ShediaoLogin/ShediaoLogin.unity");
                study = Object.FindFirstObjectByType<ShediaoStudy>();
            }
            if (study != null)
            {
                Selection.activeObject = study.gameObject;
                EditorGUIUtility.PingObject(study);
            }
            else
                Debug.Log("请先打开 ShediaoLogin.unity，再选择服装预览。");
        }

        void RecordChanges()
        {
            if (Application.isPlaying) return;
            var items = new List<Object> { Study, Study.transform, Study.Studio, Study.Studio.transform, Study.InterfaceArt };
            if (Study.DisplayImage) items.Add(Study.DisplayImage);
            items.AddRange(Study.Garments.Where(x => x is SkinnedMeshRenderer));
            Undo.RecordObjects(items.ToArray(), "调整射雕服装预览");
        }

        void Redraw()
        {
            if (Application.isPlaying) return;
            EditorSceneManager.MarkSceneDirty(Study.gameObject.scene);
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
        }

        void Field(string name, string label) =>
            EditorGUILayout.PropertyField(serializedObject.FindProperty(name),new GUIContent(label));

        public override void OnInspectorGUI()
        {
            if (!Study.Studio || !Study.InterfaceArt || Study.Garments == null)
            {
                EditorGUILayout.HelpBox("此组件使用 ShediaoLogin 场景中的相机和衣装。",MessageType.Info);
                DrawDefaultInspector();
                return;
            }
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("机位与分层",EditorStyles.boldLabel);
            int next = GUILayout.SelectionGrid((int)Study.CurrentShot, Shots, 3, GUILayout.Height(47));
            if (next != (int)Study.CurrentShot)
            {
                RecordChanges();
                Study.SetShot((ShediaoStudy.Shot)next);
                Redraw();
            }
            if (Study.CanRotate)
            {
                float angle = EditorGUILayout.Slider("转身", Study.Angle, -180, 180);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("正面")) angle = 0;
                    if (GUILayout.Button("侧面")) angle = 90;
                    if (GUILayout.Button("背面")) angle = 180;
                }
                if (!Mathf.Approximately(angle, Study.Angle))
                {
                    RecordChanges();
                    Study.SetAngle(angle);
                    Redraw();
                }
                EditorGUILayout.HelpBox("运行时可拖动或按 A / D 旋转，按 F 转身，滚轮缩放。", MessageType.None);
            }
            serializedObject.Update();
            if (Study.CurrentShot == ShediaoStudy.Shot.Login && Study.CurrentSurface == ShediaoStudy.SurfaceView.Lit)
                Field("hideInterface", "隐藏界面，保留双鹤与云月");
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("衣料与绣线",EditorStyles.boldLabel);
            var mode = serializedObject.FindProperty("display");
            mode.enumValueIndex = GUILayout.SelectionGrid(mode.enumValueIndex, Views, 3, GUILayout.Height(42));
            if (mode.enumValueIndex != 0)
                EditorGUILayout.HelpBox("通道视图单独显示衣装，跳过泛光和调色。选择「着色」可返回原机位的正常画面。", MessageType.None);
            Field("beforeSimulation","回到模拟前的形态");
            Field("overrideMaterial","临时调整材质");
            if (serializedObject.FindProperty("overrideMaterial").boolValue)
            {
                EditorGUI.indentLevel++;
                Field("silkTint","主布染色");
                Field("threadTint","绣线染色");
                Field("embroidery","刺绣覆盖");
                Field("weave","织纹法线");
                Field("lustre","丝绸光泽");
                Field("roughness","粗糙度偏移");
                Field("gauze","薄纱与披帛透明度（1 为原值）");
                Field("poseLighting","原机位光照校准");
                EditorGUI.indentLevel--;
            }
            EditorGUILayout.Space(4);
            Field("keyboardShortcuts","运行时启用键鼠控制");
            if (serializedObject.hasModifiedProperties)
            {
                RecordChanges();
                serializedObject.ApplyModifiedProperties();
                Study.SyncVisibility();
                Study.ApplySurface();
                Redraw();
            }
            if (GUILayout.Button("恢复原始画面与材质参数",GUILayout.Height(26)))
            {
                RecordChanges(); Study.Restore(); Redraw();
            }
            EditorGUILayout.HelpBox("请在 Game 视图检查调色和界面。按 U 显隐原构图中的界面，按 Tab 切换通道。修改材质前请取消临时调整。",MessageType.Info);
            EditorGUILayout.Space(3);
            EditorGUILayout.LabelField("定位材质",EditorStyles.boldLabel);
            foreach(var mat in Study.Garments.Where(r=>r).Select(r=>r.sharedMaterial).Distinct())
                if (mat && GUILayout.Button(mat.name,EditorStyles.miniButton))
                    EditorGUIUtility.PingObject(mat);
        }
    }
}
