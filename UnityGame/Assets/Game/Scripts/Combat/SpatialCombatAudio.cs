using UnityEngine;

namespace NezlamnyiRubizh.Combat
{
    /// <summary>
    /// Positional combat audio. Uses the pinned CC0 field recordings when installed;
    /// procedural fallback is retained only for editor scenes without the audio pack.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SpatialCombatAudio : MonoBehaviour
    {
        private const int SampleRate = 24000;
        private AudioSource source;
        private static AudioClip[] rifleTakes;
        private static AudioClip[] marksmanTakes;
        private static AudioClip[] shotgunTakes;
        private static AudioClip[] pistolTakes;
        private static AudioClip fallbackRifle;
        private static AudioClip fallbackMarksman;
        private static AudioClip fallbackShotgun;
        private static AudioClip fallbackPistol;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            if (source == null) source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 1f;
            source.spatialize = true;
            source.dopplerLevel = 0.15f;
            source.spread = 55f;
            source.minDistance = 18f;
            source.maxDistance = 1100f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.priority = 64;
            source.reverbZoneMix = 1f;
        }

        public void PlayWeaponReport(byte weaponClass)
        {
            if (source == null) return;
            AudioClip[] takes = GetRecordedTakes(weaponClass);
            AudioClip clip = takes != null && takes.Length > 0
                ? takes[Random.Range(0, takes.Length)] : GetProceduralFallback(weaponClass);
            if (clip == null) return;
            source.pitch = Random.Range(0.97f, 1.03f);
            float volume = weaponClass == 1 ? 0.95f : weaponClass == 2 ? 1f : 0.82f;
            source.PlayOneShot(clip, volume);
        }

        private static AudioClip[] GetRecordedTakes(byte weaponClass)
        {
            switch (weaponClass)
            {
                case 1:
                    if (marksmanTakes == null) marksmanTakes = Resources.LoadAll<AudioClip>("CombatAudio/DMR");
                    return marksmanTakes;
                case 2:
                    if (shotgunTakes == null) shotgunTakes = Resources.LoadAll<AudioClip>("CombatAudio/Shotgun");
                    return shotgunTakes;
                case 3:
                    if (pistolTakes == null) pistolTakes = Resources.LoadAll<AudioClip>("CombatAudio/Pistol");
                    return pistolTakes;
                default:
                    if (rifleTakes == null) rifleTakes = Resources.LoadAll<AudioClip>("CombatAudio/AK47");
                    return rifleTakes;
            }
        }

        private static AudioClip GetProceduralFallback(byte weaponClass)
        {
            switch (weaponClass)
            {
                case 1:
                    if (fallbackMarksman == null) fallbackMarksman = BuildReport("MarksmanFallback", 0.72f, 92f, 0.16f, 0.24f);
                    return fallbackMarksman;
                case 2:
                    if (fallbackShotgun == null) fallbackShotgun = BuildReport("ShotgunFallback", 0.48f, 145f, 0.34f, 0.12f);
                    return fallbackShotgun;
                case 3:
                    if (fallbackPistol == null) fallbackPistol = BuildReport("PistolFallback", 0.31f, 210f, 0.12f, 0.08f);
                    return fallbackPistol;
                default:
                    if (fallbackRifle == null) fallbackRifle = BuildReport("RifleFallback", 0.52f, 125f, 0.22f, 0.16f);
                    return fallbackRifle;
            }
        }

        private static AudioClip BuildReport(string clipName, float duration, float lowFrequency,
            float lowMix, float crackMix)
        {
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] samples = new float[count];
            float phaseA = 0f;
            float phaseB = 0f;
            uint noise = unchecked((uint)clipName.GetHashCode() * 747796405u + 2891336453u);
            if (noise == 0) noise = 1;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float attack = Mathf.Clamp01(t / 0.0025f);
                float bodyEnvelope = Mathf.Exp(-t * (8.5f / Mathf.Max(0.2f, duration)));
                float crackEnvelope = Mathf.Exp(-t * 95f);
                noise ^= noise << 13;
                noise ^= noise >> 17;
                noise ^= noise << 5;
                float white = ((noise & 0x00ffffff) / 8388607.5f) - 1f;
                phaseA += 2f * Mathf.PI * lowFrequency / SampleRate;
                phaseB += 2f * Mathf.PI * lowFrequency * 2.73f / SampleRate;
                float body = (Mathf.Sin(phaseA) * 0.72f + Mathf.Sin(phaseB) * 0.28f) * lowMix;
                float crack = white * crackMix * crackEnvelope;
                float tail = white * 0.12f * bodyEnvelope;
                samples[i] = Mathf.Clamp((body * bodyEnvelope + crack + tail) * attack, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(clipName, count, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
