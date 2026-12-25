using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GeminiGames.Diablo
{
    public class DiabloGameManager : MonoBehaviour
    {
        public static DiabloGameManager Instance { get; private set; }

        public DiabloPlayerController Player;
        public DiabloBossAI Boss;
        public GameObject summonTemplatePrefab;
        public Light[] flickeringLights;

        public readonly List<IDamageable> ActiveEnemies = new List<IDamageable>();

        public int TotalInitialMinions { get; private set; }
        public int MeleeRemaining { get; private set; }
        public int RangedRemaining { get; private set; }
        public int RemainingMinions => MeleeRemaining + RangedRemaining;
        public int Kills { get; private set; }
        public bool IsVictory { get; private set; }
        public bool IsDefeat { get; private set; }
        public bool BossTriggered { get; private set; }

        public bool IsEntrancePlaying { get; private set; }
        public Vector3 EntranceCameraFocus { get; private set; }

        public int ActiveMinionEnemiesCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < ActiveEnemies.Count; i++)
                {
                    var e = ActiveEnemies[i];
                    if (e != null && !e.IsDead && !(e is DiabloBossAI)) c++;
                }
                return c;
            }
        }

        private readonly HashSet<IDamageable> trackedMinions = new HashSet<IDamageable>();
        private readonly HashSet<IDamageable> rangedMinions = new HashSet<IDamageable>();
        private float[] lightBaseIntensities;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Time.timeScale = 1f;
        }

        private void Start()
        {
            if (Player == null) Player = FindAnyObjectByType<DiabloPlayerController>();
            if (Boss == null) Boss = FindAnyObjectByType<DiabloBossAI>(FindObjectsInactive.Include);
            if (flickeringLights != null)
            {
                lightBaseIntensities = new float[flickeringLights.Length];
                for (int i = 0; i < flickeringLights.Length; i++)
                {
                    lightBaseIntensities[i] = flickeringLights[i] != null ? flickeringLights[i].intensity : 4f;
                }
            }
        }

        private void Update()
        {
            if (flickeringLights == null || lightBaseIntensities == null) return;
            for (int i = 0; i < flickeringLights.Length; i++)
            {
                var l = flickeringLights[i];
                if (l == null || !l.gameObject.activeInHierarchy) continue;
                float n = Mathf.PerlinNoise(Time.time * 4.4f, i * 17.3f);
                l.intensity = lightBaseIntensities[i] * Mathf.Lerp(0.74f, 1.26f, n);
            }
        }

        public void SetEntranceState(bool playing, Vector3 focus)
        {
            IsEntrancePlaying = playing;
            EntranceCameraFocus = focus;
        }

        public void RegisterEnemy(IDamageable enemy, bool isMinion = false, bool isRanged = false)
        {
            if (enemy != null && !ActiveEnemies.Contains(enemy))
            {
                ActiveEnemies.Add(enemy);
            }
            if (isMinion && enemy != null && trackedMinions.Add(enemy))
            {
                TotalInitialMinions++;
                if (isRanged)
                {
                    rangedMinions.Add(enemy);
                    RangedRemaining++;
                }
                else
                {
                    MeleeRemaining++;
                }
            }
        }

        public void UnregisterEnemy(IDamageable enemy)
        {
            ActiveEnemies.Remove(enemy);
        }

        public void RegisterBoss(DiabloBossAI boss)
        {
            Boss = boss;
        }

        public void NotifyEnemyKilled(IDamageable enemy)
        {
            Kills++;
            if (enemy != null && trackedMinions.Remove(enemy))
            {
                if (rangedMinions.Remove(enemy)) RangedRemaining = Mathf.Max(0, RangedRemaining - 1);
                else MeleeRemaining = Mathf.Max(0, MeleeRemaining - 1);

                if (RemainingMinions == 0 && !BossTriggered)
                {
                    BossTriggered = true;
                    Invoke(nameof(TriggerBossEntrance), 0.75f);
                }
            }
        }

        private void TriggerBossEntrance()
        {
            if (Boss != null && !Boss.IsDead)
            {
                Boss.BeginGrandEntrance();
            }
        }

        public void NotifyBossDied()
        {
            IsVictory = true;
            DiabloFeedback.Instance?.SpawnStatusText(
                Boss != null ? Boss.transform.position + Vector3.up * 3.8f : Vector3.up * 3f,
                "灰烬铁王已被击败",
                new Color(1.0f, 0.84f, 0.28f),
                1.8f);
        }

        public void NotifyPlayerDied()
        {
            IsDefeat = true;
        }

        public void SpawnGhoulSummons(Vector3 center, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                Vector3 pos = center + new Vector3(Mathf.Cos(ang) * 4.5f, 0f, Mathf.Sin(ang) * 4.5f);
                Vector2 flat = new Vector2(pos.x, pos.z);
                if (flat.magnitude > 18.5f) flat = flat.normalized * 18.5f;
                pos = new Vector3(flat.x, 0f, flat.y);

                GameObject summon;
                if (summonTemplatePrefab != null)
                {
                    summon = Instantiate(summonTemplatePrefab, pos, Quaternion.identity);
                    summon.SetActive(true);
                    var ai = summon.GetComponent<DiabloMonsterAI>();
                    if (ai != null) ai.countsAsInitialMinion = false;
                }
                else
                {
                    summon = BuildFallbackGhoul(pos);
                }
                DiabloFeedback.Instance?.SpawnShockwaveRing(pos, 0.3f, 2.2f, new Color(0.95f, 0.28f, 0.55f), 0.45f, 0.4f);
            }
        }

        private GameObject BuildFallbackGhoul(Vector3 pos)
        {
            var root = new GameObject("AshboundSkeleton_Summoned");
            root.transform.position = pos;
            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.9f, 0f);
            col.height = 1.8f;
            col.radius = 0.45f;

            var mat = DiabloProceduralAssets.CreateLitMaterial("M_Summon_RT", new Color(0.45f, 0.42f, 0.38f), 0.2f, 0.28f);
            var rig = root.AddComponent<DiabloCharacterRig>();
            var pivot = new GameObject("BodyPivot").transform;
            pivot.SetParent(root.transform, false);
            rig.bodyPivot = pivot;
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(pivot, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.GetComponent<MeshRenderer>().sharedMaterial = mat;
            rig.flashRenderers = root.GetComponentsInChildren<Renderer>();

            var ai = root.AddComponent<DiabloMonsterAI>();
            ai.countsAsInitialMinion = false;
            ai.rig = rig;
            return root;
        }

        public void RestartGame()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
