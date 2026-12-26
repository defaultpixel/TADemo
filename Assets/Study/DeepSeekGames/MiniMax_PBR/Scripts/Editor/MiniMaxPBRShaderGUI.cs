using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniMaxPBR
{
    /// <summary>
    /// 统一的 MiniMax PBR 材质面板：按模块折叠展示各着色模型的属性，
    /// 并自动同步 shader_feature_local 关键字与 AlphaTest RenderQueue / RenderType。
    /// </summary>
    public sealed class MiniMaxPBRShaderGUI : ShaderGUI
    {
        bool m_ShowSurface = true;
        bool m_ShowClearCoat = true;
        bool m_ShowSheen = true;
        bool m_ShowAnisotropy = true;
        bool m_ShowSubsurface = true;
        bool m_ShowSpecularAA = false;
        bool m_ShowRendering = true;
        bool m_ShowDebug = false;

        public override void OnGUI(MaterialEditor editor, MaterialProperty[] props)
        {
            var material = editor.target as Material;
            if (material == null)
            {
                base.OnGUI(editor, props);
                return;
            }

            EditorGUI.BeginChangeCheck();

            DrawSurfaceSection(editor, props);
            DrawClearCoatSection(editor, props, material);
            DrawSheenSection(editor, props, material);
            DrawAnisotropySection(editor, props, material);
            DrawSubsurfaceSection(editor, props, material);
            DrawSpecularAASection(editor, props, material);
            DrawRenderingSection(editor, props, material);
            DrawDebugSection(editor, props);

            if (EditorGUI.EndChangeCheck())
            {
                SyncKeywordsAndQueue(material);
            }
        }

        void DrawSurfaceSection(MaterialEditor editor, MaterialProperty[] props)
        {
            m_ShowSurface = EditorGUILayout.BeginFoldoutHeaderGroup(m_ShowSurface, "Base Surface");
            if (m_ShowSurface)
            {
                DrawIfExists(editor, props, "_BaseMap", "_BaseColor");
                DrawIfExists(editor, props, "_Metallic");
                DrawIfExists(editor, props, "_Roughness");
                DrawIfExists(editor, props, "_Reflectance");
                DrawIfExists(editor, props, "_SpecularColor");
                DrawIfExists(editor, props, "_Glossiness");
                DrawIfExists(editor, props, "_SpecGlossMapEnabled");
                if (IsFloatOn(props, "_SpecGlossMapEnabled"))
                    DrawIfExists(editor, props, "_SpecGlossMap");
                DrawIfExists(editor, props, "_ORMMap");
                DrawIfExists(editor, props, "_NormalMap", "_NormalScale");
                DrawIfExists(editor, props, "_EmissionMap", "_EmissionColor");
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        void DrawClearCoatSection(MaterialEditor editor, MaterialProperty[] props, Material material)
        {
            if (FindProp("_ClearCoatEnabled", props) == null)
                return;

            m_ShowClearCoat = EditorGUILayout.BeginFoldoutHeaderGroup(m_ShowClearCoat, "Clear Coat");
            if (m_ShowClearCoat)
            {
                DrawIfExists(editor, props, "_ClearCoatEnabled");
                if (IsFloatOn(props, "_ClearCoatEnabled"))
                {
                    EditorGUI.indentLevel++;
                    DrawIfExists(editor, props, "_ClearCoat");
                    DrawIfExists(editor, props, "_ClearCoatRoughness");
                    DrawIfExists(editor, props, "_ClearCoatNormalMap", "_ClearCoatNormalScale");
                    EditorGUI.indentLevel--;
                }
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        void DrawSheenSection(MaterialEditor editor, MaterialProperty[] props, Material material)
        {
            bool hasToggle = FindProp("_SheenEnabled", props) != null;
            bool hasSheenColor = FindProp("_SheenColor", props) != null;
            if (!hasToggle && !hasSheenColor)
                return;

            m_ShowSheen = EditorGUILayout.BeginFoldoutHeaderGroup(m_ShowSheen, "Sheen");
            if (m_ShowSheen)
            {
                if (hasToggle)
                {
                    DrawIfExists(editor, props, "_SheenEnabled");
                    if (IsFloatOn(props, "_SheenEnabled"))
                    {
                        EditorGUI.indentLevel++;
                        DrawIfExists(editor, props, "_SheenColorMap", "_SheenColor");
                        DrawIfExists(editor, props, "_SheenRoughness");
                        EditorGUI.indentLevel--;
                    }
                }
                else
                {
                    DrawIfExists(editor, props, "_SheenColorMap", "_SheenColor");
                    DrawIfExists(editor, props, "_SheenRoughness");
                }
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        void DrawAnisotropySection(MaterialEditor editor, MaterialProperty[] props, Material material)
        {
            if (FindProp("_Anisotropy", props) == null)
                return;

            m_ShowAnisotropy = EditorGUILayout.BeginFoldoutHeaderGroup(m_ShowAnisotropy, "Anisotropy");
            if (m_ShowAnisotropy)
            {
                DrawIfExists(editor, props, "_Anisotropy");
                DrawIfExists(editor, props, "_AnisotropyDirection");
                DrawIfExists(editor, props, "_AnisotropyMapEnabled");
                if (IsFloatOn(props, "_AnisotropyMapEnabled"))
                {
                    EditorGUI.indentLevel++;
                    DrawIfExists(editor, props, "_AnisotropyDirectionMap");
                    EditorGUI.indentLevel--;
                }
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        void DrawSubsurfaceSection(MaterialEditor editor, MaterialProperty[] props, Material material)
        {
            bool hasClothSss = FindProp("_ClothSubsurface", props) != null;
            bool hasFullSss = FindProp("_Thickness", props) != null;
            if (!hasClothSss && !hasFullSss)
                return;

            m_ShowSubsurface = EditorGUILayout.BeginFoldoutHeaderGroup(m_ShowSubsurface, "Subsurface");
            if (m_ShowSubsurface)
            {
                if (hasClothSss)
                {
                    DrawIfExists(editor, props, "_ClothSubsurface");
                    if (IsFloatOn(props, "_ClothSubsurface"))
                    {
                        EditorGUI.indentLevel++;
                        DrawIfExists(editor, props, "_SubsurfaceColor");
                        EditorGUI.indentLevel--;
                    }
                }
                else
                {
                    DrawIfExists(editor, props, "_SubsurfaceColor");
                    DrawIfExists(editor, props, "_ThicknessMap", "_Thickness");
                    DrawIfExists(editor, props, "_SubsurfacePower");
                    DrawIfExists(editor, props, "_SubsurfaceDistortion");
                }
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        void DrawSpecularAASection(MaterialEditor editor, MaterialProperty[] props, Material material)
        {
            if (FindProp("_SpecularAA", props) == null)
                return;

            m_ShowSpecularAA = EditorGUILayout.BeginFoldoutHeaderGroup(m_ShowSpecularAA, "Geometric Specular AA");
            if (m_ShowSpecularAA)
            {
                DrawIfExists(editor, props, "_SpecularAA");
                if (IsFloatOn(props, "_SpecularAA"))
                {
                    EditorGUI.indentLevel++;
                    DrawIfExists(editor, props, "_SpecularAAVariance");
                    DrawIfExists(editor, props, "_SpecularAAThreshold");
                    EditorGUI.indentLevel--;
                }
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        void DrawRenderingSection(MaterialEditor editor, MaterialProperty[] props, Material material)
        {
            m_ShowRendering = EditorGUILayout.BeginFoldoutHeaderGroup(m_ShowRendering, "Rendering");
            if (m_ShowRendering)
            {
                DrawIfExists(editor, props, "_Cull");
                DrawIfExists(editor, props, "_AlphaClip");
                if (IsFloatOn(props, "_AlphaClip"))
                {
                    EditorGUI.indentLevel++;
                    DrawIfExists(editor, props, "_Cutoff");
                    EditorGUI.indentLevel--;
                }
                editor.EnableInstancingField();
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        void DrawDebugSection(MaterialEditor editor, MaterialProperty[] props)
        {
            m_ShowDebug = EditorGUILayout.BeginFoldoutHeaderGroup(m_ShowDebug, "Debug View");
            if (m_ShowDebug)
            {
                DrawIfExists(editor, props, "_DebugMode");
            }
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        static void SyncKeywordsAndQueue(Material material)
        {
            SyncToggleKeyword(material, "_ClearCoatEnabled", "_CLEARCOAT");
            SyncToggleKeyword(material, "_SheenEnabled", "_SHEEN");
            SyncToggleKeyword(material, "_AnisotropyMapEnabled", "_ANISOTROPY_MAP");
            SyncToggleKeyword(material, "_SpecGlossMapEnabled", "_SPECGLOSS_MAP");
            SyncToggleKeyword(material, "_ClothSubsurface", "_CLOTH_SUBSURFACE");
            SyncToggleKeyword(material, "_SpecularAA", "_SPECULAR_AA");

            if (material.HasProperty("_AlphaClip"))
            {
                bool alphaClip = material.GetFloat("_AlphaClip") > 0.5f;
                SetKeyword(material, "_ALPHATEST_ON", alphaClip);
                if (alphaClip)
                {
                    material.SetOverrideTag("RenderType", "TransparentCutout");
                    material.renderQueue = (int)RenderQueue.AlphaTest;
                }
                else
                {
                    material.SetOverrideTag("RenderType", "Opaque");
                    material.renderQueue = (int)RenderQueue.Geometry;
                }
            }
        }

        static void SyncToggleKeyword(Material material, string propertyName, string keyword)
        {
            if (material.HasProperty(propertyName))
                SetKeyword(material, keyword, material.GetFloat(propertyName) > 0.5f);
        }

        static void SetKeyword(Material material, string keyword, bool enabled)
        {
            if (enabled)
                material.EnableKeyword(keyword);
            else
                material.DisableKeyword(keyword);
        }

        static MaterialProperty FindProp(string name, MaterialProperty[] props)
        {
            return FindProperty(name, props, false);
        }

        static bool IsFloatOn(MaterialProperty[] props, string name)
        {
            var prop = FindProp(name, props);
            return prop != null && prop.floatValue > 0.5f;
        }

        static void DrawIfExists(MaterialEditor editor, MaterialProperty[] props, string propName)
        {
            var prop = FindProp(propName, props);
            if (prop != null)
                editor.ShaderProperty(prop, prop.displayName);
        }

        static void DrawIfExists(MaterialEditor editor, MaterialProperty[] props, string texName, string extraName)
        {
            var tex = FindProp(texName, props);
            var extra = FindProp(extraName, props);
            if (tex != null && extra != null)
                editor.TexturePropertySingleLine(new GUIContent(tex.displayName), tex, extra);
            else if (tex != null)
                editor.TexturePropertySingleLine(new GUIContent(tex.displayName), tex);
            else if (extra != null)
                editor.ShaderProperty(extra, extra.displayName);

            if (tex != null && texName == "_BaseMap")
                editor.TextureScaleOffsetProperty(tex);
        }
    }
}
