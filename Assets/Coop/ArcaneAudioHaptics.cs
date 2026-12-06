using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace QuestSealDojo
{
    /// <summary>
    /// 零外部依赖程序化 3D 空间音效与 Meta Quest 3 手柄震动反馈引擎：
    /// 实时合成画符星铃、元素施法、命中爆鸣、暴击钟响、太古禁咒低频咆哮、魔典翻页、解锁和弦、完美弹反与帕鲁球收服音效，
    /// 并同步触发 OVR / XR 双手柄分级脉冲震动，大幅强化 VR 魔法打击感！
    /// </summary>
    public sealed class ArcaneAudioHaptics : MonoBehaviour
    {
        static ArcaneAudioHaptics instance;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>(16);
        AudioSource uiSource;

        public static ArcaneAudioHaptics Instance
        {
            get
            {
                if (!instance && Application.isPlaying)
                {
                    var go = new GameObject("ArcaneAudioHaptics");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<ArcaneAudioHaptics>();
                    instance.uiSource = go.AddComponent<AudioSource>();
                    instance.uiSource.spatialBlend = 0f;
                    instance.uiSource.playOnAwake = false;
                }
                return instance;
            }
        }

        static AudioClip GetOrBuild(string key, float duration, System.Func<float, float, float> sampleFn)
        {
            if (clips.TryGetValue(key, out var c) && c) return c;
            const int sr = 22050;
            int count = Mathf.Max(256, Mathf.RoundToInt(sr * duration));
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sr;
                float u = i / (float)count;
                data[i] = Mathf.Clamp(sampleFn(t, u), -0.98f, 0.98f);
            }
            c = AudioClip.Create("SFX_" + key, count, 1, sr, false);
            c.SetData(data, 0);
            clips[key] = c;
            return c;
        }

        static float HashNoise(float t)
        {
            float s = Mathf.Sin(t * 12989.7f) * 43758.5453f;
            return (s - Mathf.Floor(s)) * 2f - 1f;
        }

        public static void PulseHaptic(bool rightHand, float amplitude, float duration)
        {
            if (!Application.isPlaying) return;
            var node = rightHand ? XRNode.RightHand : XRNode.LeftHand;
            var dev = InputDevices.GetDeviceAtXRNode(node);
            if (dev.isValid) dev.SendHapticImpulse(0, Mathf.Clamp01(amplitude), Mathf.Clamp(duration, 0.02f, 0.6f));
        }

        static void PlayAt(AudioClip clip, Vector3 pos, float vol, float pitch = 1f)
        {
            if (!Application.isPlaying || !clip) return;
            var go = new GameObject("SfxOneShot");
            go.transform.position = pos;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = vol;
            src.pitch = pitch;
            src.spatialBlend = 0.85f;
            src.minDistance = 2.5f;
            src.maxDistance = 45f;
            src.Play();
            Destroy(go, clip.length / Mathf.Max(0.25f, pitch) + 0.08f);
        }

        static void Play2D(AudioClip clip, float vol, float pitch = 1f)
        {
            if (!Application.isPlaying || !clip || !Instance) return;
            Instance.uiSource.pitch = pitch;
            Instance.uiSource.PlayOneShot(clip, vol);
        }

        public static void PlayStrokeChime(int strokeIndex)
        {
            var clip = GetOrBuild("stroke", 0.24f, (t, u) =>
            {
                float env = Mathf.Pow(1f - u, 2.2f) * Mathf.Min(1f, u * 18f);
                float f = 520f + 180f * u;
                return (Mathf.Sin(2f * Mathf.PI * f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * f * 1.5f * t) * 0.25f) * env * 0.55f;
            });
            Play2D(clip, 0.45f, 0.92f + Mathf.Clamp(strokeIndex, 0, 8) * 0.08f);
            PulseHaptic(true, 0.22f, 0.06f);
        }

        static AudioClip ElementSound(int element,bool impact,int field)
        {
            if(field!=0)
            {
                string path=(field>=13?"TidalMagic/":field>=7?"RelicMagic/":"FieldMagic/")+(impact?"Hit":"Cast")+field;
                if(!clips.TryGetValue(path,out var clip))clips[path]=clip=Resources.Load<AudioClip>(path);
                return clip;
            }
            return ElementSound(element,impact);
        }
        static AudioClip ElementSound(int element,bool impact)
        {
            if(!SpellMatter.Supports(element))return null;
            string key=(impact?"Hit":"Cast")+element;
            if(!clips.TryGetValue(key,out var audio))
                clips[key]=audio=Resources.Load<AudioClip>("SpellMatter/Audio/"+key);
            return audio;
        }
        public static void PlayCast(Vector3 pos, int element, int power,int field=0)
        {
            float baseHz = element == 4 || element == 9 ? 160f : (element == 12 ? 340f : (element == 10 || element == 2 ? 260f : 210f));
            var clip = ElementSound(element,false,field) ?? GetOrBuild("cast_" + element, 0.36f, (t, u) =>
            {
                float env = Mathf.Pow(1f - u, 1.6f) * Mathf.Min(1f, u * 22f);
                float sweep = Mathf.Lerp(baseHz * 2.2f, baseHz * 0.7f, u);
                float tone = Mathf.Sin(2f * Mathf.PI * sweep * t) * 0.45f;
                float air = HashNoise(t) * 0.35f * Mathf.Pow(1f - u, 1.2f);
                return (tone + air) * env * 0.72f;
            });
            PlayAt(clip, pos, 0.55f + 0.12f * power, 0.95f + Random.Range(-0.06f, 0.08f));
            PulseHaptic(true, 0.38f + 0.15f * power, 0.10f);
        }

        public static void PlayImpact(Vector3 pos, bool crit,int element=0,int field=0)
        {
            var clip = ElementSound(element,true,field) ?? GetOrBuild(crit ? "impact_crit" : "impact_std", crit ? 0.52f : 0.34f, (t, u) =>
            {
                float env = Mathf.Pow(1f - u, 2.0f);
                float sub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(135f, 38f, u) * t) * 0.70f;
                float crack = HashNoise(t) * 0.42f * Mathf.Pow(1f - u, 3.5f);
                float bell = crit ? Mathf.Sin(2f * Mathf.PI * 1046f * t) * 0.30f * Mathf.Pow(1f - u, 1.5f) : 0f;
                return (sub + crack + bell) * env * 0.85f;
            });
            PlayAt(clip, pos, crit ? 0.85f : 0.62f, field==11?1f:Random.Range(0.94f, 1.06f));
            PulseHaptic(true, crit ? 0.78f : 0.42f, crit ? 0.18f : 0.09f);
        }

        public static void PlayForbiddenRoar(Vector3 pos, ForbiddenArtKind art)
        {
            bool isBell = art == ForbiddenArtKind.SanctuaryBellDoom || art == ForbiddenArtKind.ChronoStasis;
            var clip = GetOrBuild(isBell ? "fb_bell" : "fb_cataclysm", 1.35f, (t, u) =>
            {
                float env = Mathf.Min(1f, u * 8f) * Mathf.Pow(1f - u, 1.35f);
                if (isBell)
                {
                    float f1 = Mathf.Sin(2f * Mathf.PI * 196f * t) * 0.50f;
                    float f2 = Mathf.Sin(2f * Mathf.PI * 392.4f * t) * 0.28f;
                    float f3 = Mathf.Sin(2f * Mathf.PI * 587.3f * t) * 0.18f;
                    return (f1 + f2 + f3) * env * 0.85f;
                }
                float bass = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(82f, 32f, u) * t) * 0.65f;
                float vortex = Mathf.Sin(2f * Mathf.PI * (140f + Mathf.Sin(t * 14f) * 35f) * t) * 0.25f;
                float roar = HashNoise(t) * 0.35f * env;
                return (bass + vortex + roar) * env * 0.90f;
            });
            PlayAt(clip, pos, 0.95f, 1f);
            PulseHaptic(true, 0.92f, 0.42f);
            PulseHaptic(false, 0.75f, 0.38f);
        }

        public static void PlayPageFlip()
        {
            var clip = GetOrBuild("page_flip", 0.14f, (t, u) =>
            {
                float env = Mathf.Sin(u * Mathf.PI);
                return HashNoise(t) * env * 0.28f;
            });
            Play2D(clip, 0.45f, Random.Range(0.92f, 1.12f));
            PulseHaptic(false, 0.16f, 0.04f);
        }

        public static void PlayUnlockFanfare()
        {
            var clip = GetOrBuild("unlock_fanfare", 0.78f, (t, u) =>
            {
                float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
                int idx = Mathf.Clamp((int)(u * 4f), 0, 3);
                float localU = (u * 4f) - idx;
                float env = Mathf.Pow(1f - localU, 1.5f) * (1f - u * 0.35f);
                float f = notes[idx];
                return (Mathf.Sin(2f * Mathf.PI * f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.20f) * env * 0.65f;
            });
            Play2D(clip, 0.72f, 1f);
            PulseHaptic(false, 0.48f, 0.18f);
            PulseHaptic(true, 0.48f, 0.18f);
        }

        public static void PlayParryClang(Vector3 pos)
        {
            var clip = GetOrBuild("parry_clang", 0.45f, (t, u) =>
            {
                float env = Mathf.Pow(1f - u, 2.2f);
                float s = Mathf.Sin(2f * Mathf.PI * 1318f * t) * 0.45f + Mathf.Sin(2f * Mathf.PI * 1975f * t) * 0.30f + HashNoise(t) * 0.25f * Mathf.Pow(1f - u, 6f);
                return s * env * 0.85f;
            });
            PlayAt(clip, pos, 0.85f, 1f);
            PulseHaptic(true, 0.88f, 0.20f);
        }
    }
}
