using UnityEngine;

namespace LearnURP.TwoLighting
{
    [ExecuteAlways]
    public class CustomLightDirection : MonoBehaviour
    {
        [Tooltip("勾选后用下方自定义方向覆盖场景主光方向 L（指向光源）")]
        public bool useCustomLight = true;

        [Tooltip("从表面指向光源的方向 L")]
        public Vector3 lightDirection = Vector3.back;

        private static readonly int UseCustomLightDirId = Shader.PropertyToID("_UseCustomLightDir");
        private static readonly int CustomLightDirId = Shader.PropertyToID("_CustomLightDir");
        private MaterialPropertyBlock _mpb;

        private void OnEnable()
        {
            Apply();
        }

        private void OnValidate()
        {
            Apply();
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                Apply();
            }
        }

        public void Apply()
        {
            if (_mpb == null)
            {
                _mpb = new MaterialPropertyBlock();
            }

            Vector3 dir = lightDirection.sqrMagnitude > 1e-6f ? lightDirection.normalized : Vector3.back;
            _mpb.SetFloat(UseCustomLightDirId, useCustomLight ? 1f : 0f);
            _mpb.SetVector(CustomLightDirId, new Vector4(dir.x, dir.y, dir.z, 0f));

            MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].SetPropertyBlock(_mpb);
            }
        }

        private void OnDisable()
        {
            MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].SetPropertyBlock(null);
            }
        }
    }
}
