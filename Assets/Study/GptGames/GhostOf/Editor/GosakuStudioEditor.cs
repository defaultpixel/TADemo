using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GhostOf.Editor
{
    [CustomEditor(typeof(GosakuStudio))]
    public sealed class GosakuStudioEditor : UnityEditor.Editor
    {
        const string ScenePath="Assets/Study/GptGames/GhostOf/GhostOf.unity";
        static readonly string[] Shots={"装备界面","全身","阵羽织","肩甲与袖","头盔","护胫"};
        static readonly string[] Modes={"原机位","实时光照","底色","世界法线","表面参数","环境遮挡","UV","织物分区"};
        static readonly string[] Fabrics={"阵羽织","花纹衣袖","袴","甲片与黄铜","编绳与流苏"};
        static readonly GosakuStudio.View[] Channels={
            GosakuStudio.View.Matched,GosakuStudio.View.Relit,GosakuStudio.View.Albedo,GosakuStudio.View.WorldNormal,
            GosakuStudio.View.Material,GosakuStudio.View.Occlusion,GosakuStudio.View.UV,GosakuStudio.View.WeaveRegions};
        GosakuStudio Study => (GosakuStudio)target;
        SerializedProperty P(string id) => serializedObject.FindProperty(id);
        void Field(string id,string label) => EditorGUILayout.PropertyField(P(id),new GUIContent(label));

        [MenuItem("Tools/吾作的铠甲/服装预览")]
        static void Locate()
        {
            var studio=Object.FindFirstObjectByType<GosakuStudio>();
            if (!studio)
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    Debug.Log("请在停止播放后打开吾作的铠甲场景。");
                    return;
                }
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath);
                studio=Object.FindFirstObjectByType<GosakuStudio>();
            }
            if (studio) { Selection.activeGameObject=studio.gameObject;EditorGUIUtility.PingObject(studio.gameObject); }
        }

        void Apply(string title,Action change)
        {
            var s=Study;
            if (!Application.isPlaying)
            {
                var record=new List<Object>{s,s.transform,s.Studio,s.actor,s.backdrop,s.interfaceArt,
                    s.interfaceArt.transform,s.tabard,s.carpet,s.output};
                record.RemoveAll(item=>!item);
                Undo.RecordObjects(record.ToArray(),title);
            }
            change();
            s.ResetSamples();
            if (!Application.isPlaying)
            {
                EditorUtility.SetDirty(s);
                EditorSceneManager.MarkSceneDirty(s.gameObject.scene);
            }
            serializedObject.Update();
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
        }
        public override void OnInspectorGUI()
        {
            var s=Study;
            serializedObject.Update();
            if (!s || !s.actor || !s.Studio || !s.tabard) { DrawDefaultInspector();return; }
            EditorGUILayout.LabelField("吾作的铠甲   /   4K",EditorStyles.boldLabel);
            EditorGUILayout.LabelField("在 Game 窗口查看最终画面",EditorStyles.miniLabel);
            int shot=GUILayout.SelectionGrid((int)s.CurrentShot,Shots,3);
            if (shot!=(int)s.CurrentShot) Apply("切换机位",()=>s.SetShot((GosakuStudio.Shot)shot));
            EditorGUILayout.Space(4);
            int before=Array.IndexOf(Channels,s.CurrentView);
            int chosen=GUILayout.SelectionGrid(before,Modes,4);
            if (chosen>=0 && chosen!=before) Apply("检查表面",()=>s.SetView(Channels[chosen]));
            if (s.CurrentView==GosakuStudio.View.Material)
                EditorGUILayout.HelpBox("衣装的 RGB 分别表示金属响应、粗糙度和局部遮挡。毛发显示覆盖、流向和遮挡。", MessageType.None);
            if (s.CurrentView==GosakuStudio.View.WeaveRegions)
                EditorGUILayout.HelpBox("红、绿、蓝显示三路织纹遮罩。深灰部件未使用分层织纹。",MessageType.None);
            EditorGUILayout.Space(4);
            float angle=EditorGUILayout.Slider("旋转",s.Angle,-180,180);
            if (Mathf.Abs(angle-s.Angle)>.001f) Apply("转动铠甲",()=>s.SetAngle(angle));
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("背面")) Apply("背面",()=>s.SetAngle(0));
                if (GUILayout.Button("侧面")) Apply("侧面",()=>s.SetAngle(90));
                if (GUILayout.Button("正面")) Apply("正面",()=>s.SetAngle(180));
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(s.CurrentShot!=GosakuStudio.Shot.Inventory || s.CurrentView>GosakuStudio.View.Relit))
                    if (GUILayout.Button(s.InterfaceHidden?"显示界面":"隐藏界面")) Apply("装备界面",s.ToggleInterface);
                if (GUILayout.Button(s.TabardHidden?"穿上阵羽织":"查看内甲")) Apply("切换阵羽织",s.ToggleTabard);
            }
            EditorGUILayout.Space(7);
            EditorGUILayout.LabelField("光照与采样",EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            using (new EditorGUI.DisabledScope(s.CurrentView!=GosakuStudio.View.Matched))
                Field("transfer","原机位曝光校准");
            Field("exposure","曝光补偿 EV");
            Field("unfilteredMaples","直接绘制三维枫叶");
            Field("antialias","四点亚像素采样");
            Field("keyboardAndMouse","运行时键鼠控制");
            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField("材质试调",EditorStyles.boldLabel);
            P("selection").enumValueIndex=EditorGUILayout.Popup("部件",P("selection").enumValueIndex,Fabrics);
            Field("editFabric","临时覆盖材质");
            if (P("editFabric").boolValue)
            {
                EditorGUI.indentLevel++;
                Field("dye","染色");
                int f=P("selection").enumValueIndex;
                if (f==0 || f==1 || f==2 || f==3) {
                    Field("patternDye","纹样着色");
                    Field("threadNormal","织纹强度");
                    Field("microContrast","织纹对比");
                }
                Field("normalIntensity","表面起伏");
                Field("roughness","粗糙度偏移");
                Field("specular","镜面反射");
                Field("sheen","掠射角光泽");
                EditorGUI.indentLevel--;
            }
            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.ApplyModifiedProperties();
                s.ApplyFabric();
                s.ResetSamples();
                EditorApplication.QueuePlayerLoopUpdate();
                SceneView.RepaintAll();
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("定位材质") && s.SelectedPiece)
                    Selection.activeObject=s.SelectedPiece.sharedMaterial;
                if (GUILayout.Button("清除试调")) Apply("清除材质覆盖",s.ClearOverrides);
            }
            EditorGUILayout.Space(6);
            if (GUILayout.Button("恢复截帧设置",GUILayout.Height(27))) Apply("恢复截帧设置",s.ResetView);
            EditorGUILayout.HelpBox("运行时按 1–6 选机位，拖动或用 A / D 旋转，滚轮缩放，F 转身，J 切换阵羽织，U 切换界面，Tab 看通道，M 切换落叶。",MessageType.None);
        }
    }
}
