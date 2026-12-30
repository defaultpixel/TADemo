using System;
using UnityEngine;
using UnityEngine.UI;

namespace ShediaoLogin
{
    /// <summary>One editable draw from the original UI, including glyph runs and nine-slice borders.</summary>
    [AddComponentMenu("UI/Shediao Graphic"), RequireComponent(typeof(CanvasRenderer))]
    public sealed class ShediaoGraphic : MaskableGraphic
    {
        [SerializeField] Texture2D atlas;
        [SerializeField, HideInInspector] Vector2[] positions = Array.Empty<Vector2>();
        [SerializeField, HideInInspector] Vector2[] texcoords = Array.Empty<Vector2>();
        [SerializeField, HideInInspector] Color32[] colors = Array.Empty<Color32>();
        [SerializeField, HideInInspector] int[] triangles = Array.Empty<int>();
        public override Texture mainTexture => atlas ? atlas : s_WhiteTexture;

        public void SetGeometry(Texture2D texture, Vector2[] xy, Vector2[] uv, Color32[] tint, int[] indices)
        {
            atlas = texture;
            positions = xy;
            texcoords = uv;
            colors = tint;
            triangles = indices;
            raycastTarget = false;
            SetAllDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (positions.Length == 0) return;
            Rect rect = rectTransform.rect;
            for (int i = 0; i < positions.Length; ++i)
            {
                Vector2 xy = rect.min + Vector2.Scale(rect.size, positions[i]);
                vh.AddVert(xy, (Color)colors[i] * color, texcoords[i]);
            }
            for (int i = 0; i < triangles.Length; i += 3)
                vh.AddTriangle(triangles[i], triangles[i + 1], triangles[i + 2]);
        }
    }
}
