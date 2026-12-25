using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GeminiGames.Diablo
{
    public struct FloatingTextEntry
    {
        public Vector3 worldPos;
        public string text;
        public Color color;
        public float age;
        public float duration;
        public float scale;
        public float driftX;
    }

    public class DiabloFeedback : MonoBehaviour
    {
        public static DiabloFeedback Instance { get; private set; }

        public readonly List<FloatingTextEntry> FloatingTexts = new List<FloatingTextEntry>();

        public Texture2D cracksTexture;
        public Texture2D glowTexture;

        private float shakeIntensity;
        private float shakeDuration;
        private float shakeTimer;
        private Coroutine hitstopRoutine;

        private Material fxAdditiveMat;
        private Material fxAlphaMat;
        private Mesh discMesh;
        private Mesh arcMeshCache;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            CreateFxMaterials();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void CreateFxMaterials()
        {
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader == null) unlitShader = Shader.Find("Unlit/Color");

            fxAdditiveMat = new Material(unlitShader)
            {
                name = "FX_Diablo_Additive_Runtime"
            };
            SetupTransparentMaterial(fxAdditiveMat, true);

            fxAlphaMat = new Material(unlitShader)
            {
                name = "FX_Diablo_Alpha_Runtime"
            };
            SetupTransparentMaterial(fxAlphaMat, false);
        }

        public static void SetupTransparentMaterial(Material mat, bool additive)
        {
            if (mat == null) return;
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = additive ? 3100 : 3050;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (shakeTimer > 0f)
            {
                shakeTimer -= dt;
                if (shakeTimer <= 0f)
                {
                    shakeIntensity = 0f;
                    shakeTimer = 0f;
                }
            }

            for (int i = FloatingTexts.Count - 1; i >= 0; i--)
            {
                var entry = FloatingTexts[i];
                entry.age += dt;
                entry.worldPos.y += dt * (entry.scale > 1.2f ? 1.85f : 1.35f);
                entry.worldPos.x += entry.driftX * dt;
                if (entry.age >= entry.duration)
                {
                    FloatingTexts.RemoveAt(i);
                }
                else
                {
                    FloatingTexts[i] = entry;
                }
            }
        }

        public Vector3 GetCameraShakeOffset()
        {
            if (shakeTimer <= 0f || shakeDuration <= 0.001f) return Vector3.zero;
            float falloff = Mathf.Clamp01(shakeTimer / shakeDuration);
            float amp = shakeIntensity * falloff * falloff;
            return new Vector3(
                Random.Range(-1f, 1f) * amp,
                Random.Range(-0.6f, 0.6f) * amp,
                Random.Range(-1f, 1f) * amp
            );
        }

        public void AddShake(float intensity, float duration)
        {
            if (intensity >= shakeIntensity || shakeTimer <= 0.05f)
            {
                shakeIntensity = intensity;
                shakeDuration = Mathf.Max(0.05f, duration);
                shakeTimer = shakeDuration;
            }
        }

        public void Hitstop(float duration, float timeScale = 0.08f)
        {
            if (hitstopRoutine != null) StopCoroutine(hitstopRoutine);
            hitstopRoutine = StartCoroutine(DoHitstop(duration, timeScale));
        }

        private IEnumerator DoHitstop(float duration, float scale)
        {
            Time.timeScale = scale;
            yield return new WaitForSecondsRealtime(Mathf.Clamp(duration, 0.01f, 0.14f));
            Time.timeScale = 1f;
            hitstopRoutine = null;
        }

        public void SpawnDamageText(Vector3 worldPos, float amount, Color color, bool isCrit = false)
        {
            FloatingTexts.Add(new FloatingTextEntry
            {
                worldPos = worldPos + Vector3.up * 1.4f + Random.insideUnitSphere * 0.25f,
                text = isCrit ? $"{Mathf.RoundToInt(amount)}!" : $"{Mathf.RoundToInt(amount)}",
                color = color,
                age = 0f,
                duration = isCrit ? 0.95f : 0.72f,
                scale = isCrit ? 1.45f : 1.0f,
                driftX = Random.Range(-0.65f, 0.65f)
            });
        }

        public void SpawnStatusText(Vector3 worldPos, string text, Color color, float scale = 1.25f)
        {
            FloatingTexts.Add(new FloatingTextEntry
            {
                worldPos = worldPos + Vector3.up * 1.8f,
                text = text,
                color = color,
                age = 0f,
                duration = 1.15f,
                scale = scale,
                driftX = 0f
            });
        }

        public void SpawnBurst(Vector3 pos, Color color, int count = 12, float speed = 5.5f, float size = 0.18f, float lifetime = 0.45f)
        {
            var go = new GameObject("FX_Burst");
            go.transform.position = pos;
            StartCoroutine(AnimateBurst(go, color, count, speed, size, lifetime));
        }

        private IEnumerator AnimateBurst(GameObject root, Color baseColor, int count, float speed, float size, float lifetime)
        {
            var shards = new Transform[count];
            var vels = new Vector3[count];
            var mats = new Material[count];

            for (int i = 0; i < count; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.name = "Spark";
                Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(root.transform, false);
                p.transform.localScale = Vector3.one * size * Random.Range(0.6f, 1.35f);
                p.transform.rotation = Random.rotation;

                var r = p.GetComponent<MeshRenderer>();
                var m = new Material(fxAdditiveMat);
                m.SetColor("_BaseColor", baseColor * Random.Range(1.4f, 2.4f));
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                shards[i] = p.transform;
                mats[i] = m;

                Vector3 dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.85f + 0.25f;
                vels[i] = dir.normalized * speed * Random.Range(0.45f, 1.25f);
            }

            float t = 0f;
            while (t < lifetime)
            {
                float dt = Time.deltaTime;
                t += dt;
                float u = Mathf.Clamp01(t / lifetime);
                for (int i = 0; i < count; i++)
                {
                    if (shards[i] == null) continue;
                    vels[i].y -= 13.5f * dt;
                    shards[i].localPosition += vels[i] * dt;
                    shards[i].Rotate(320f * dt, 240f * dt, 180f * dt);
                    shards[i].localScale = Vector3.one * (size * (1f - u));
                    Color c = baseColor * Mathf.Lerp(2.4f, 0.2f, u);
                    c.a = 1f - u;
                    mats[i].SetColor("_BaseColor", c);
                }
                yield return null;
            }

            for (int i = 0; i < count; i++)
            {
                if (mats[i] != null) Destroy(mats[i]);
            }
            if (root != null) Destroy(root);
        }

        public void SpawnSlashArc(Vector3 center, Vector3 forward, float radius, float arcAngleDeg, Color color, float duration = 0.22f, float innerRatio = 0.45f, float tiltDeg = 0f)
        {
            var go = new GameObject("FX_SlashArc");
            go.transform.position = center + Vector3.up * 1.15f;
            Vector3 fwd = DiabloMath.Flat(forward);
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            go.transform.rotation = Quaternion.LookRotation(fwd) * Quaternion.Euler(0f, 0f, tiltDeg);

            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mf.sharedMesh = BuildSectorMesh(radius * innerRatio, radius, arcAngleDeg, 24);
            var mat = new Material(fxAdditiveMat);
            mat.SetColor("_BaseColor", color * 2.5f);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            StartCoroutine(FadeAndDestroy(go, mr, mat, color * 2.5f, duration, 0.9f, 1.18f));
        }

        public void SpawnShockwaveRing(Vector3 center, float startRadius, float endRadius, Color color, float duration = 0.45f, float thickness = 0.45f)
        {
            var go = new GameObject("FX_Ring");
            go.transform.position = new Vector3(center.x, 0.09f, center.z);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mf.sharedMesh = BuildSectorMesh(Mathf.Max(0.1f, 1f - thickness), 1f, 360f, 40);
            var mat = new Material(fxAdditiveMat);
            mat.SetColor("_BaseColor", color * 2.6f);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            StartCoroutine(ExpandRing(go, mat, color * 2.6f, startRadius, endRadius, duration));
        }

        public GameObject CreateTelegraphSector(Vector3 center, Vector3 forward, float radius, float arcAngleDeg, Color color, float duration)
        {
            var go = new GameObject("FX_TelegraphSector");
            go.transform.position = new Vector3(center.x, 0.06f, center.z);
            Vector3 fwd = DiabloMath.Flat(forward);
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            go.transform.rotation = Quaternion.LookRotation(fwd);

            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mf.sharedMesh = BuildSectorMesh(0.1f, radius, arcAngleDeg, 28);
            var mat = new Material(fxAlphaMat);
            Color startCol = new Color(color.r, color.g, color.b, 0.18f);
            mat.SetColor("_BaseColor", startCol);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            StartCoroutine(AnimateTelegraph(go, mat, color, duration));
            return go;
        }

        public GameObject CreateTelegraphCircle(Vector3 center, float radius, Color color, float duration)
        {
            var go = new GameObject("FX_TelegraphCircle");
            go.transform.position = new Vector3(center.x, 0.06f, center.z);

            var outer = new GameObject("Outer");
            outer.transform.SetParent(go.transform, false);
            var omf = outer.AddComponent<MeshFilter>();
            var omr = outer.AddComponent<MeshRenderer>();
            omf.sharedMesh = BuildSectorMesh(0.05f, radius, 360f, 36);
            var omat = new Material(fxAlphaMat);
            omat.SetColor("_BaseColor", new Color(color.r, color.g, color.b, 0.18f));
            omr.sharedMaterial = omat;
            omr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var inner = new GameObject("Fill");
            inner.transform.SetParent(go.transform, false);
            inner.transform.localPosition = Vector3.up * 0.01f;
            var imf = inner.AddComponent<MeshFilter>();
            var imr = inner.AddComponent<MeshRenderer>();
            imf.sharedMesh = BuildSectorMesh(0.02f, radius, 360f, 36);
            var imat = new Material(fxAdditiveMat);
            imat.SetColor("_BaseColor", new Color(color.r, color.g, color.b, 0.45f));
            imr.sharedMaterial = imat;
            imr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            inner.transform.localScale = new Vector3(0.05f, 1f, 0.05f);

            StartCoroutine(AnimateCircleTelegraph(go, inner.transform, omat, imat, color, duration));
            return go;
        }

        private IEnumerator AnimateTelegraph(GameObject go, Material mat, Color color, float duration)
        {
            float t = 0f;
            while (t < duration && go != null)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / duration);
                float alpha = Mathf.Lerp(0.18f, 0.62f, u * u);
                if (u > 0.85f) alpha = Mathf.Lerp(0.62f, 0.9f, (u - 0.85f) / 0.15f);
                mat.SetColor("_BaseColor", new Color(color.r, color.g, color.b, alpha));
                yield return null;
            }
            if (mat != null) Destroy(mat);
            if (go != null) Destroy(go);
        }

        private IEnumerator AnimateCircleTelegraph(GameObject go, Transform inner, Material omat, Material imat, Color color, float duration)
        {
            float t = 0f;
            while (t < duration && go != null)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / duration);
                inner.localScale = new Vector3(Mathf.Lerp(0.08f, 1f, u), 1f, Mathf.Lerp(0.08f, 1f, u));
                omat.SetColor("_BaseColor", new Color(color.r, color.g, color.b, Mathf.Lerp(0.16f, 0.45f, u)));
                imat.SetColor("_BaseColor", new Color(color.r, color.g, color.b, Mathf.Lerp(0.28f, 0.72f, u)));
                yield return null;
            }
            if (omat != null) Destroy(omat);
            if (imat != null) Destroy(imat);
            if (go != null) Destroy(go);
        }

        private IEnumerator FadeAndDestroy(GameObject go, Renderer mr, Material mat, Color baseColor, float duration, float startScale, float endScale)
        {
            float t = 0f;
            Vector3 initial = go.transform.localScale;
            while (t < duration && go != null)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / duration);
                float s = Mathf.Lerp(startScale, endScale, u);
                go.transform.localScale = initial * s;
                Color c = baseColor;
                c.a = Mathf.Pow(1f - u, 1.5f);
                mat.SetColor("_BaseColor", c);
                yield return null;
            }
            if (mat != null) Destroy(mat);
            if (go != null) Destroy(go);
        }

        private IEnumerator ExpandRing(GameObject go, Material mat, Color baseColor, float startR, float endR, float duration)
        {
            float t = 0f;
            while (t < duration && go != null)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / duration);
                float r = Mathf.Lerp(startR, endR, 1f - Mathf.Pow(1f - u, 2.2f));
                go.transform.localScale = new Vector3(r, 1f, r);
                Color c = baseColor * Mathf.Lerp(1.1f, 0.3f, u);
                c.a = Mathf.Pow(1f - u, 1.25f);
                mat.SetColor("_BaseColor", c);
                yield return null;
            }
            if (mat != null) Destroy(mat);
            if (go != null) Destroy(go);
        }

        public GameObject CreateTelegraphLine(Vector3 origin, Vector3 forward, float length, float width, Color color, float duration)
        {
            var go = new GameObject("FX_TelegraphLine");
            go.transform.position = new Vector3(origin.x, 0.07f, origin.z);
            Vector3 fwd = DiabloMath.Flat(forward);
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            go.transform.rotation = Quaternion.LookRotation(fwd);

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(go.transform, false);
            quad.transform.localPosition = new Vector3(0f, 0f, length * 0.5f);
            quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = new Vector3(width, length, 1f);

            var mr = quad.GetComponent<MeshRenderer>();
            var mat = new Material(fxAlphaMat);
            mat.SetColor("_BaseColor", new Color(color.r, color.g, color.b, 0.2f));
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            StartCoroutine(AnimateTelegraph(go, mat, color, duration));
            return go;
        }

        public void SpawnCracksDecal(Vector3 center, float radius, Color hotColor, float duration = 3.2f)
        {
            var go = new GameObject("FX_HotACracks");
            go.transform.position = new Vector3(center.x, 0.08f, center.z);
            go.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            go.transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);

            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            var temp = GameObject.CreatePrimitive(PrimitiveType.Quad);
            mf.sharedMesh = temp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(temp);

            var mat = new Material(fxAdditiveMat);
            if (cracksTexture != null) mat.SetTexture("_BaseMap", cracksTexture);
            mat.SetColor("_BaseColor", hotColor * 3.0f);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            StartCoroutine(FadeCracks(go, mat, hotColor, duration));
        }

        private IEnumerator FadeCracks(GameObject go, Material mat, Color hotColor, float duration)
        {
            float t = 0f;
            while (t < duration && go != null)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / duration);
                Color c = Color.Lerp(hotColor * 3.2f, new Color(0.85f, 0.16f, 0.02f), Mathf.Clamp01(u * 1.4f));
                c.a = Mathf.Pow(1f - u, 1.35f);
                mat.SetColor("_BaseColor", c);
                yield return null;
            }
            if (mat != null) Destroy(mat);
            if (go != null) Destroy(go);
        }

        public void SpawnFirePillar(Vector3 center, float radius, float height, Color color, float duration = 2.0f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "FX_FirePillar";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = new Vector3(center.x, height * 0.5f, center.z);
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);

            var mr = go.GetComponent<MeshRenderer>();
            var mat = new Material(fxAdditiveMat);
            mat.SetColor("_BaseColor", color * 2.6f);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            StartCoroutine(AnimateFirePillar(go, mat, color, radius, height, duration));
        }

        private IEnumerator AnimateFirePillar(GameObject go, Material mat, Color color, float radius, float height, float duration)
        {
            float t = 0f;
            while (t < duration && go != null)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / duration);
                float w = radius * 2f * (u < 0.2f ? Mathf.Lerp(0.25f, 1.2f, u / 0.2f) : Mathf.Lerp(1.2f, 0.12f, (u - 0.2f) / 0.8f));
                go.transform.localScale = new Vector3(w, height * 0.5f, w);
                Color c = color * Mathf.Lerp(2.8f, 0.4f, u);
                c.a = u < 0.15f ? (u / 0.15f) * 0.65f : Mathf.Pow(1f - (u - 0.15f) / 0.85f, 1.2f) * 0.65f;
                mat.SetColor("_BaseColor", c);
                yield return null;
            }
            if (mat != null) Destroy(mat);
            if (go != null) Destroy(go);
        }

        public static Mesh BuildSectorMesh(float innerRadius, float outerRadius, float angleDeg, int segments)
        {
            int segs = Mathf.Max(4, segments);
            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var tris = new int[segs * 6];

            float halfRad = angleDeg * 0.5f * Mathf.Deg2Rad;
            for (int i = 0; i <= segs; i++)
            {
                float u = (float)i / segs;
                float ang = Mathf.Lerp(-halfRad, halfRad, u);
                float sx = Mathf.Sin(ang);
                float cz = Mathf.Cos(ang);

                verts[i * 2] = new Vector3(sx * innerRadius, 0f, cz * innerRadius);
                verts[i * 2 + 1] = new Vector3(sx * outerRadius, 0f, cz * outerRadius);
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);

                if (i < segs)
                {
                    int b = i * 2;
                    int ti = i * 6;
                    tris[ti] = b;
                    tris[ti + 1] = b + 1;
                    tris[ti + 2] = b + 2;
                    tris[ti + 3] = b + 2;
                    tris[ti + 4] = b + 1;
                    tris[ti + 5] = b + 3;
                }
            }

            var mesh = new Mesh
            {
                name = $"Sector_{innerRadius:F1}_{outerRadius:F1}_{angleDeg:F0}"
            };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
