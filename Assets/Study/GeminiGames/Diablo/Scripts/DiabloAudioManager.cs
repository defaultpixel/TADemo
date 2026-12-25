using UnityEngine;

namespace GeminiGames.Diablo
{
    public class DiabloAudioManager : MonoBehaviour
    {
        public static DiabloAudioManager Instance { get; private set; }

        [Header("SFX Clips")]
        public AudioClip hammerSwing;
        public AudioClip hammerHit;
        public AudioClip hotaSlam;
        public AudioClip dash;
        public AudioClip fireballCast;
        public AudioClip fireballHit;
        public AudioClip potion;
        public AudioClip bossEntrance;
        public AudioClip bossRoar;
        public AudioClip victoryBell;
        public AudioClip ambientCathedral;

        [Header("Volumes")]
        [Range(0f, 1f)] public float masterVolume = 0.85f;
        [Range(0f, 1f)] public float ambientVolume = 0.30f;

        private AudioSource sfxSource;
        private AudioSource ambientSource;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;

            ambientSource = gameObject.AddComponent<AudioSource>();
            ambientSource.playOnAwake = false;
            ambientSource.loop = true;
            ambientSource.spatialBlend = 0f;
            ambientSource.volume = ambientVolume * masterVolume;
        }

        private void Start()
        {
            if (ambientCathedral != null)
            {
                ambientSource.clip = ambientCathedral;
                ambientSource.Play();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Play(AudioClip clip, float volume = 1f, float pitchMin = 0.94f, float pitchMax = 1.06f)
        {
            if (clip == null || sfxSource == null) return;
            sfxSource.pitch = Random.Range(pitchMin, pitchMax);
            sfxSource.PlayOneShot(clip, volume * masterVolume);
        }

        public void PlaySwing() => Play(hammerSwing, 0.72f, 0.88f, 1.08f);
        public void PlayHit(bool crit = false) => Play(hammerHit, crit ? 0.95f : 0.78f, crit ? 0.82f : 0.92f, crit ? 0.95f : 1.12f);
        public void PlayHotASlam() => Play(hotaSlam, 1.0f, 0.94f, 1.02f);
        public void PlayDash() => Play(dash, 0.65f, 0.95f, 1.12f);
        public void PlayFireballCast() => Play(fireballCast, 0.58f, 0.92f, 1.14f);
        public void PlayFireballHit() => Play(fireballHit, 0.68f, 0.90f, 1.10f);
        public void PlayPotion() => Play(potion, 0.80f, 0.98f, 1.05f);
        public void PlayBossEntrance() => Play(bossEntrance, 1.0f, 1.0f, 1.0f);
        public void PlayBossRoar() => Play(bossRoar, 0.95f, 0.92f, 1.02f);
        public void PlayVictory() => Play(victoryBell, 0.90f, 1.0f, 1.0f);
    }
}
