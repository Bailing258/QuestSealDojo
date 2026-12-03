using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace QuestSealDojo
{
    /// <summary>
    /// 高精雕龙法术形态：加载 18,000 面中国神龙雕塑网格（ArcaneDragonMesh）+ 体积熔岩菲涅尔着色器 + 外层火焰气旋壳 + 拖尾星火粒子 + 动态光源。
    /// 保留完整 Flight / Strike / Showcase 三个入口。
    /// </summary>
    internal sealed class DragonForm : MonoBehaviour
    {
        internal enum Mode { Flight, Strike, Showcase }

        static Mesh cachedDragonMesh;
        static Mesh cachedOrbMesh;

        Mode mode;
        SpellMix mix;
        SealEffects fx;
        Transform target;
        Transform dragonRoot;
        Transform auraShell;
        Light glowLight;
        MaterialPropertyBlock corePaint, auraPaint, sparkPaint;
        MeshRenderer coreRenderer, auraRenderer;
        readonly List<MeshRenderer> sparkRenderers = new List<MeshRenderer>(24);
        readonly List<Transform> sparkNodes = new List<Transform>(24);
        float age, life, baseScale, emitClock;

        static readonly int StyleId = Shader.PropertyToID("_Style");

        static Mesh LoadDragonMesh()
        {
            if (cachedDragonMesh) return cachedDragonMesh;
            var go = Resources.Load<GameObject>("ArcaneDragonMesh");
            if (go)
            {
                var mf = go.GetComponentInChildren<MeshFilter>();
                if (mf && mf.sharedMesh) return cachedDragonMesh = mf.sharedMesh;
            }
            return FormLib.Head;
        }

        static Mesh LoadOrbMesh()
        {
            if (cachedOrbMesh) return cachedOrbMesh;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cachedOrbMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            SpellForms.DestroyObject(tmp);
            return cachedOrbMesh;
        }

        void Setup(Mode newMode, SpellMix newMix, SealEffects effects, Material material)
        {
            mode = newMode;
            mix = newMix;
            fx = effects;
            baseScale = 0.54f + 0.10f * Mathf.Clamp(mix.power, 1, 3);
            life = 1.85f;

            corePaint = new MaterialPropertyBlock();
            auraPaint = new MaterialPropertyBlock();
            sparkPaint = new MaterialPropertyBlock();
            ApplyPaint(1f);

            var dragonMesh = LoadDragonMesh();

            // 1. Core 18,000-tri Sculpted Imperial Dragon (Solid Z-Buffered Molten Dual-Element Core!)
            var coreGo = new GameObject("Sculpted Arcane Dragon");
            dragonRoot = coreGo.transform;
            dragonRoot.SetParent(transform, false);
            dragonRoot.localScale = Vector3.one * baseScale;
            coreGo.AddComponent<MeshFilter>().sharedMesh = dragonMesh;
            coreRenderer = coreGo.AddComponent<MeshRenderer>();
            coreRenderer.sharedMaterial = SpellForms.DragonMaterial(fx);
            coreRenderer.SetPropertyBlock(corePaint);
            SpellForms.SetupRenderer(coreRenderer);

            // 2. Translucent Glowing Flame / Energy Aura Shell
            var auraGo = new GameObject("Dragon Energy Aura");
            auraShell = auraGo.transform;
            auraShell.SetParent(dragonRoot, false);
            auraShell.localScale = Vector3.one * 1.07f;
            auraGo.AddComponent<MeshFilter>().sharedMesh = dragonMesh;
            auraRenderer = auraGo.AddComponent<MeshRenderer>();
            auraRenderer.sharedMaterial = material;
            auraRenderer.SetPropertyBlock(auraPaint);
            SpellForms.SetupRenderer(auraRenderer);

            // 3. Soft Glowing Star-Bokeh Embers trailing along the dragon's sinuous spine
            var sparkQuad = CompositeSpellVfx.DiscMesh();
            for (int i = 0; i < 22; i++)
            {
                float f = i / 21f;
                var sp = new GameObject("DragonEmber_" + i);
                sp.transform.SetParent(dragonRoot, false);
                float ang = f * 15f;
                float rad = Mathf.Lerp(0.24f, 0.72f, f);
                float z = Mathf.Lerp(0.85f, -1.65f, f);
                sp.transform.localPosition = new Vector3(Mathf.Cos(ang) * rad, Mathf.Sin(ang * 1.3f) * rad * 0.65f, z);
                sp.transform.localRotation = Quaternion.Euler(90f, i * 37f, 0f);
                float s = Mathf.Lerp(0.14f, 0.06f, f) * (0.75f + 0.5f * ((i * 37) % 10) / 10f);
                sp.transform.localScale = Vector3.one * s;
                sp.AddComponent<MeshFilter>().sharedMesh = sparkQuad;
                var r = sp.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.SetPropertyBlock(sparkPaint);
                SpellForms.SetupRenderer(r);
                sparkRenderers.Add(r);
                sparkNodes.Add(sp.transform);
            }

            // 4. Dynamic Elemental PointLight casting fiery/arcane glow onto the desert dunes!
            var lGo = new GameObject("Dragon Glow Light");
            lGo.transform.SetParent(dragonRoot, false);
            lGo.transform.localPosition = new Vector3(0f, 0.2f, 0.4f);
            glowLight = lGo.AddComponent<Light>();
            glowLight.type = LightType.Point;
            glowLight.color = Color.Lerp(SpellForms.TintOf(mix), new Color(1f, 0.72f, 0.35f), 0.35f);
            glowLight.intensity = 4.2f * baseScale;
            glowLight.range = 8.5f;
            glowLight.shadows = LightShadows.None;

            SpellForms.Register(gameObject);
        }

        void ApplyPaint(float alpha)
        {
            SpellForms.Paint(corePaint, mix, alpha);
            corePaint.SetFloat(StyleId, 0f);
            if (coreRenderer) coreRenderer.SetPropertyBlock(corePaint);

            SpellForms.Paint(auraPaint, mix, alpha * 0.28f);
            auraPaint.SetFloat(StyleId, 0f);
            if (auraRenderer) auraRenderer.SetPropertyBlock(auraPaint);

            SpellForms.Paint(sparkPaint, mix, alpha * 0.94f);
            sparkPaint.SetFloat(StyleId, 6f);
            for (int i = 0; i < sparkRenderers.Count; i++)
                if (sparkRenderers[i]) sparkRenderers[i].SetPropertyBlock(sparkPaint);

            if (glowLight) glowLight.intensity = 4.2f * baseScale * alpha;
        }

        void Update()
        {
            if (mode == Mode.Showcase) return;
            float dt = Time.deltaTime;
            age += dt;
            float fade = 1f - Mathf.SmoothStep(life * 0.65f, life, age);

            if (mode == Mode.Flight)
            {
                if (target)
                {
                    transform.position = target.position;
                    transform.rotation = target.rotation;
                }
                else
                {
                    mode = Mode.Strike;
                    age = Mathf.Max(age, life * 0.55f);
                }
            }

            if (dragonRoot)
            {
                // Alive sinuous roll & undulation
                float roll = Mathf.Sin(age * 6.5f) * 14f;
                float pitch = Mathf.Cos(age * 5.2f) * 6f;
                dragonRoot.localRotation = Quaternion.Euler(pitch, 0f, roll);
            }

            for (int i = 0; i < sparkNodes.Count; i++)
            {
                float f = i / (float)Mathf.Max(1, sparkNodes.Count - 1);
                float ang = f * 15f + age * 7.5f;
                float rad = Mathf.Lerp(0.18f, 0.62f, f);
                float z = Mathf.Lerp(0.85f, -1.65f, f);
                sparkNodes[i].localPosition = new Vector3(Mathf.Cos(ang) * rad, Mathf.Sin(ang * 1.3f) * rad * 0.65f, z);
            }

            if (fx && fade > 0.1f)
            {
                emitClock += dt;
                if (emitClock >= 0.03f)
                {
                    emitClock = 0f;
                    var p = transform.position + Random.insideUnitSphere * (0.45f * baseScale);
                    fx.WandParticle(p, -transform.forward * 1.4f + Vector3.up * 0.55f,
                        Color.Lerp(mix.Tint, Color.white, Random.value * 0.5f),
                        Random.Range(0.05f, 0.14f), 0.32f, false, 0f);
                }
            }

            ApplyPaint(fade);
            if (age >= life) SpellForms.Despawn(this);
        }

        void OnDestroy()
        {
            SpellForms.Unregister(gameObject);
        }

        public static void SpawnFlight(Transform projectile, SpellMix mix, SealEffects fx)
        {
            var go = new GameObject("Arcane Dragon Flight");
            go.transform.SetPositionAndRotation(projectile.position, projectile.rotation);
            var df = go.AddComponent<DragonForm>();
            df.target = projectile;
            df.Setup(Mode.Flight, mix, fx, SpellForms.Material(fx));
        }

        public static void SpawnStrike(Vector3 point, Vector3 direction, SpellMix mix, SealEffects fx)
        {
            var go = new GameObject("Arcane Dragon Strike");
            var dir = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector3.forward;
            go.transform.SetPositionAndRotation(point, Quaternion.LookRotation(dir));
            var df = go.AddComponent<DragonForm>();
            df.Setup(Mode.Strike, mix, fx, SpellForms.Material(fx));
            df.life = 0.95f;
        }

        public static void SpawnShowcase(Transform host, SpellMix mix, SealEffects fx, float age)
        {
            var go = new GameObject("Arcane Dragon Showcase") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(host, false);
            var df = go.AddComponent<DragonForm>();
            df.Setup(Mode.Showcase, mix, fx, SpellForms.Material(fx));
            df.dragonRoot.localRotation = Quaternion.Euler(4f, 65f, -6f);
            df.ApplyPaint(1f);
        }
    }
}
