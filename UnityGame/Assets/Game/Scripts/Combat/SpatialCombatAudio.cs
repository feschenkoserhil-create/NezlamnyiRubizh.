using UnityEngine;

namespace NezlamnyiRubizh.Combat
{
    /// <summary>
    /// Lightweight positional combat audio for every network client.
    /// Clips are generated once per process so remote gunfire has a real 3D
    /// emitter even before optional authored audio packs are installed.
    /// Replace these base reports with licensed field recordings when available.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SpatialCombatAudio : MonoBehaviour
    {
        private const int SampleRate = 24000;
        private AudioSource source;
        private static AudioClip rifleReport;
        private static AudioClip marksmanReport;
        private static AudioClip shotgunReport;
        private static AudioClip pistolReport;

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
            AudioClip clip = GetReport(weaponClass);
            if (clip == null) return;
            source.pitch = Random.Range(0.96f, 1.04f);
            float volume = weaponClass == 1 ? 0.95f : weaponClass == 2 ? 1f : 0.82f;
            source.PlayOneShot(clip, volume);
        }

        private static AudioClip GetReport(byte weaponClass)
        {
            switch (weaponClass)
            {
                case 1:
                    if (marksmanReport == null) marksmanReport = BuildReport("MarksmanReport", 0.72f, 92f, 0.16f, 0.24f);
                    return marksmanReport;
                case 2:
                    if (shotgunReport == null) shotgunReport = BuildReport("ShotgunReport", 0.48f, 145f, 0.34f, 0.12f);
                    return shotgunReport;
                case 3:
                    if (pistolReport == null) pistolReport = BuildReport("PistolReport", 0.31f, 210f, 0.12f, 0.08f);
                    return pistolReport;
                default:
                    if (rifleReport == null) rifleReport = BuildReport("RifleReport", 0.52f, 125f, 0.22f, 0.16f);
                    return rifleReport;
            }
        }

        private static AudioClip BuildReport(string clipName, float duration, float lowFrequency,
            float lowMix, float crackMix)
        {
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] samples = new float[count];
            float phaseA = 0f;
            float phaseB = 0f;
            float frequencyA = lowFrequency;
            float frequencyB = lowFrequency * 2.73f;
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
                phaseA += 2f * Mathf.PI * frequencyA / SampleRate;
                phaseB += 2f * Mathf.PI * frequencyB / SampleRate;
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
