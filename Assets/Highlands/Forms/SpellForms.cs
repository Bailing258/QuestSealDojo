using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace QuestSealDojo
{
    /// <summary>形态镜头的元素分类（由 SpellMix.kind 归并而来）。</summary>
    internal enum FormElement { Rock, Water, Wind, Fire, Star }

    /// <summary>
    /// 法术形态可视库（龙头 / 喷泉柱）。三个入口：
    ///   Flight  —— WandBolt.Spawn 完成后立刻调用一次，为飞行中的弹体附加形态（弹体只负责飞行）。
    ///   Impact  —— 权威端/单机命中时调用，在命中点生成扑咬或喷发。
    ///   Showcase—— 编辑模式静帧摆姿，供截图使用（无需 Play 模式）。
    /// 所有材质/几何共享缓存，形态自身寿命 &lt; 2s，销毁时回收自建网格；无泄漏。
    /// </summary>
    public static class SpellForms
    {
        /// <summary>form 0：仅弹体，不附加任何视觉。</summary>
        public const int Bolt = 0;
        /// <summary>form 1：龙头 + 蜿蜒龙身。</summary>
        public const int Dragon = 1;
        /// <summary>form 2：命中点垂直扭转喷泉。</summary>
        public const int Pillar = 2;

        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int Tint2Id = Shader.PropertyToID("_Tint2");
        static readonly int HotId = Shader.PropertyToID("_Hot");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        static readonly List<GameObject> live = new List<GameObject>(16);
        static Material sharedMaterial;
        static Material sharedDragonMaterial;

        /// <summary>当前存活的形态实例数（自检/调试用）。</summary>
        public static int LiveCount { get { return live.Count; } }

        public static string FormName(int form)
        {
            return form == Dragon ? "龙形" : form == Pillar ? "柱形" : "弹体";
        }

        // ------------------------------------------------------------------ 三个入口

        /// <summary>在弹体生成后调用一次，为飞行阶段附加形态视觉。</summary>
        public static void Flight(Transform projectile, int form, SpellMix mix, SealEffects fx)
        {
            if (!projectile) return;
            if (form == Dragon) DragonForm.SpawnFlight(projectile, mix, fx);
            else if (form == Pillar) PrecursorForm.SpawnFlight(projectile, mix, fx);
            else CompositeSpellVfx.SpawnFlight(SpellVfxCatalog.FromMix(mix), projectile);
        }

        /// <summary>命中点视觉（方向为飞行方向）；自动按 SpellVfxCatalog 触发主形态 + 副元素连锁特效！</summary>
        public static void Impact(Vector3 point, Vector3 direction, int form, SpellMix mix, SealEffects fx)
        {
            var spec = SpellVfxCatalog.FromMix(mix);
            if (form == Dragon)
            {
                DragonForm.SpawnStrike(point, direction, mix, fx);
                if (spec.secondaryForm >= 0 && spec.secondaryForm != (int)SpellFormKind.Dragon)
                {
                    var chain = spec;
                    chain.primaryElement = spec.secondaryElement;
                    chain.secondaryElement = spec.primaryElement;
                    chain.primaryForm = spec.secondaryForm;
                    chain.secondaryForm = -1;
                    chain.scale *= 0.82f;
                    CompositeSpellVfx.SpawnImpact(chain, point, direction);
                }
            }
            else if (form == Pillar)
            {
                PillarForm.SpawnImpact(point, direction, mix, fx);
                if (spec.secondaryForm >= 0 && spec.secondaryForm != (int)SpellFormKind.Pillar)
                {
                    var chain = spec;
                    chain.primaryElement = spec.secondaryElement;
                    chain.secondaryElement = spec.primaryElement;
                    chain.primaryForm = spec.secondaryForm;
                    chain.secondaryForm = -1;
                    chain.scale *= 0.80f;
                    CompositeSpellVfx.SpawnImpact(chain, point, direction);
                }
            }
            else
            {
                CompositeSpellVfx.SpawnImpact(spec, point, direction);
            }
        }

        /// <summary>
        /// 编辑模式静帧摆姿：龙头的头位于 root、朝 root 的本地 +Z，龙身向 -Z 拖出；
        /// 柱形自 root 向上生长到 age 对应的高度。返回后可直接渲染截图，再用 Clear() 清理。
        /// </summary>
        public static void Showcase(Transform root, int form, SpellMix mix, SealEffects fx, float age)
        {
            if (form != Dragon && form != Pillar) return;
            Transform host = root;
            if (!host)
            {
                var holder = new GameObject("Spell form showcase") { hideFlags = HideFlags.DontSave };
                host = holder.transform;
            }
            if (form == Dragon) DragonForm.SpawnShowcase(host, mix, fx, age);
            else PillarForm.SpawnShowcase(host, mix, fx, age);
        }

        /// <summary>安全清理：销毁所有形态实例（含静帧），可在任意时刻重复调用。</summary>
        public static void Clear()
        {
            var copy = live.ToArray();
            live.Clear();
            for (int i = 0; i < copy.Length; i++) DestroyObject(copy[i]);
        }

        // ------------------------------------------------------------------ 共享资源

        /// <summary>
        /// 共享形态材质：优先 Resources 内的 SpellForm.mat（保证打包不被剥离），
        /// 其次 Shader.Find("Dojo/Form")，再次调用方提供的 fx.core，最后退回 URP/Unlit。
        /// </summary>
        internal static Material Material(SealEffects fx)
        {
            if (sharedMaterial) return sharedMaterial;
            var asset = Resources.Load<Material>("SpellForm");
            if (asset && asset.shader && asset.shader.isSupported) return sharedMaterial = asset;
            var shader = Shader.Find("Dojo/Form");
            if (shader && shader.isSupported)
                return sharedMaterial = new Material(shader) { name = "Spell form", hideFlags = HideFlags.DontSave };
            if (fx && fx.core) return sharedMaterial = fx.core;
            var fallback = Shader.Find("Universal Render Pipeline/Unlit");
            if (!fallback) fallback = Shader.Find("Sprites/Default");
            sharedMaterial = new Material(fallback) { name = "Spell form fallback", hideFlags = HideFlags.DontSave };
            sharedMaterial.renderQueue = 3004;
            return sharedMaterial;
        }

        internal static Material DragonMaterial(SealEffects fx)
        {
            if (sharedDragonMaterial) return sharedDragonMaterial;
            var asset = Resources.Load<Material>("DragonCore");
            if (asset && asset.shader && asset.shader.isSupported) return sharedDragonMaterial = asset;
            var shader = Shader.Find("Dojo/DragonCore");
            if (shader && shader.isSupported)
                return sharedDragonMaterial = new Material(shader) { name = "Dragon core", hideFlags = HideFlags.DontSave };
            return Material(fx);
        }

        internal static Color TintOf(SpellMix mix)
        {
            int kind = Mathf.Clamp(mix.kind, 0, SpellMix.Colors.Length - 1);
            return SpellMix.Colors[kind];
        }

        /// <summary>按 SpellMix 重设着色：Tint 为主元素色，Tint2 为副元素流光色，Hot 为熔核高光。</summary>
        internal static void Paint(MaterialPropertyBlock block, SpellMix mix, float alpha)
        {
            if (block == null) return;
            Color tint = TintOf(mix);
            var spec = SpellVfxCatalog.FromMix(mix);
            Color tint2 = SpellVfxCatalog.ElementColor(spec.secondaryElement);
            Color hot = Color.Lerp(tint, Color.white, 0.78f) * 1.35f;
            Color baseColor = Color.Lerp(tint, Color.white, 0.12f);
            block.SetColor(TintId, new Color(tint.r, tint.g, tint.b, 1f));
            block.SetColor(Tint2Id, new Color(tint2.r, tint2.g, tint2.b, 1f));
            block.SetColor(HotId, new Color(hot.r, hot.g, hot.b, 1f));
            block.SetColor(BaseColorId, new Color(baseColor.r, baseColor.g, baseColor.b, 1f));
            block.SetFloat(AlphaId, Mathf.Clamp01(alpha));
        }

        /// <summary>移动端开销控制：不投影、不接收阴影、不用光探针/反射探针、不写运动矢量。</summary>
        internal static void SetupRenderer(Renderer r)
        {
            if (!r) return;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.allowOcclusionWhenDynamic = false;
        }

        internal static FormElement ElementOf(int kind)
        {
            switch (kind)
            {
                case 2: case 10: return FormElement.Water;
                case 3: case 7: case 11: return FormElement.Wind;
                case 4: return FormElement.Fire;
                case 5: return FormElement.Star;
                default: return FormElement.Rock;    // 1 岩锥 / 6 泥沼 / 8 陨石 / 9 熔岩
            }
        }

        internal static void Register(GameObject go)
        {
            if (go && !live.Contains(go)) live.Add(go);
        }

        internal static void Unregister(GameObject go)
        {
            if (go) live.Remove(go);
        }

        /// <summary>立即销毁形态宿主（编辑模式用 DestroyImmediate，运行模式用 Destroy）。</summary>
        internal static void Despawn(Component form)
        {
            if (form) DestroyObject(form.gameObject);
        }

        internal static void DestroyObject(Object obj)
        {
            if (!obj) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }
    }
}
