using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace QuestSealDojo
{
    /// <summary>玩家护盾/生命值与冒险统计（自动脱战回血，支持 VR 实时 HUD 展示）。</summary>
    public static class PlayerVitality
    {
        public const int MaxHp = 100;
        public static int Hp { get; private set; } = MaxHp;
        public static int CapturedCount { get; private set; }
        public static int ParryCount { get; private set; }
        public static readonly HashSet<string> CapturedSpecies = new HashSet<string>();
        static float lastHitTime = -99f;
        static bool dueling;
        static float regenFraction;
        public static void WildThreat(bool value){if(dueling && !value)lastHitTime=Time.time;dueling=value;}
        public static void Revive(){dueling=false;Hp=MaxHp;regenFraction=0;lastHitTime=Time.time;}

        public static void TakeHit(int dmg, Vector3 hitPos, Font font)
        {
            if(Hp<=0)return;
            Hp = Mathf.Max(dueling?0:10, Hp - Mathf.Max(1, dmg));regenFraction=0;
            lastHitTime = Time.time;
            ArcaneAudioHaptics.PulseHaptic(false, 0.72f, 0.22f);
            ArcaneAudioHaptics.PulseHaptic(true, 0.72f, 0.22f);
            if (font) DamagePopup.Spawn(hitPos + Vector3.up * 0.15f, $"-{dmg} 护盾受击", new Color(1f, 0.35f, 0.35f), font, false);
        }

        public static void TickRegen(float dt)
        {
            if (!dueling && Hp>0 && Hp < MaxHp && Time.time - lastHitTime > 4.5f){
                regenFraction+=dt*12f;int gain=Mathf.FloorToInt(regenFraction);regenFraction-=gain;Hp=Mathf.Min(MaxHp,Hp+gain);
            }
        }

        public static void RegisterCapture(string species)
        {
            CapturedCount++;
            if (!string.IsNullOrEmpty(species)) CapturedSpecies.Add(species);
        }

        public static void RegisterParry() => ParryCount++;
    }

    /// <summary>
    /// 巨型帕鲁 Boss 远程元素攻击弹幕：
    /// Boss 蓄力后向玩家发射元素光球；玩家可用魔杖直接挥击格挡，触发【✦ 完美弹反】以 2.4 倍速反轰 Boss！
    /// </summary>
    public sealed class PalBossProjectile : MonoBehaviour
    {
        PalCreatureAgent shooter;
        Vector3 velocity;
        int element;
        float age, maxLife = 4.5f;
        bool parried;
        Font uiFont;
        SealEffects fx;
        Transform coreVisual;

        public static Transform CurrentWandTip;

        public static PalBossProjectile Spawn(PalCreatureAgent boss, Vector3 origin, Vector3 targetPos, int elem, SealEffects effects, Font font)
        {
            var go = new GameObject("BossElemOrb_" + elem);
            go.transform.position = origin;
            var p = go.AddComponent<PalBossProjectile>();
            p.shooter = boss;
            p.element = Mathf.Clamp(elem, 1, 16);
            p.fx = effects;
            p.uiFont = font;
            Vector3 dir = (targetPos - origin);
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            p.velocity = dir.normalized * 8.2f;
            p.BuildVisual();
            return p;
        }

        public static PalBossProjectile SpawnShowcase(Transform parent, Vector3 pos, int elem)
        {
            var go = new GameObject("ShowcaseBossOrb_" + elem) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var p = go.AddComponent<PalBossProjectile>();
            p.element = Mathf.Clamp(elem, 1, 16);
            p.enabled = false;
            p.BuildVisual();
            return p;
        }

        void BuildVisual()
        {
            Color col = SpellVfxCatalog.ElementColor(element);
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.transform.SetParent(transform, false);
            sphere.transform.localScale = Vector3.one * 0.44f;
            var sc = sphere.GetComponent<Collider>();
            if (sc) SpellForms.DestroyObject(sc);
            var mr = sphere.GetComponent<MeshRenderer>();
            mr.sharedMaterial = SpellForms.DragonMaterial(null);
            SpellForms.SetupRenderer(mr);
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_Tint", col);
            mpb.SetColor("_Tint2", new Color(1f, 0.92f, 0.65f));
            mr.SetPropertyBlock(mpb);
            coreVisual = sphere.transform;

            var ring = new GameObject("BossOrbRing");
            ring.transform.SetParent(transform, false);
            ring.transform.localScale = Vector3.one * 0.48f;
            ring.AddComponent<MeshFilter>().sharedMesh = CompositeSpellVfx.DiscMesh();
            var rmr = ring.AddComponent<MeshRenderer>();
            rmr.sharedMaterial = SpellForms.Material(null);
            SpellForms.SetupRenderer(rmr);
            var rmpb = new MaterialPropertyBlock();
            rmpb.SetColor("_Tint", col); rmpb.SetColor("_Tint2", Color.white);
            rmpb.SetFloat("_Style", 2f); rmpb.SetFloat("_Alpha", 0.92f);
            rmr.SetPropertyBlock(rmpb);

            var lgo = new GameObject("OrbLight");
            lgo.transform.SetParent(transform, false);
            var lt = lgo.AddComponent<Light>();
            lt.type = LightType.Point; lt.color = col; lt.intensity = 3.5f; lt.range = 6f; lt.shadows = LightShadows.None;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            transform.position += velocity * dt;
            if (coreVisual) coreVisual.Rotate(Vector3.up + Vector3.right, 260f * dt, Space.Self);

            // 1. VR Wand Parry Check! Swinging wand near incoming Boss orb reflects it right back at the Boss!
            if (!parried && CurrentWandTip && Vector3.Distance(transform.position, CurrentWandTip.position) <= 0.68f)
            {
                parried = true;
                PlayerVitality.RegisterParry();
                ArcaneAudioHaptics.PlayParryClang(transform.position);
                SpellImpactEffects.Spawn(transform.position, -velocity, 13, 2, true);
                if (uiFont) DamagePopup.Spawn(transform.position + Vector3.up * 0.35f, "✦ 完美弹反！", new Color(1f, 0.92f, 0.25f), uiFont, true);
                if (shooter && shooter.IsAlive)
                    velocity = (shooter.CenterWorld - transform.position).normalized * 21f;
                else
                    velocity = -velocity * 2.2f;
                age = 0f;
                return;
            }

            // 2. Parried orb slams back into the Boss for huge crit stagger!
            if (parried && shooter && shooter.IsAlive && Vector3.Distance(transform.position, shooter.CenterWorld) <= shooter.hitRadius + 0.6f)
            {
                var counterMix = new SpellMix { kind = 5, power = 3, weave = 211, form = SpellForms.Bolt };
                shooter.TakeSpellHit(counterMix, transform.position, velocity.normalized, fx, 2.4f);
                Destroy(gameObject);
                return;
            }

            // 3. Hit player shield
            var cam = Camera.main;
            if (!parried && cam && Vector3.Distance(transform.position, cam.transform.position) <= 0.75f)
            {
                PlayerVitality.TakeHit(14, transform.position, uiFont);
                SpellImpactEffects.Spawn(transform.position, velocity, element, 1, false);
                Destroy(gameObject);
                return;
            }

            if (age >= maxLife) Destroy(gameObject);
        }
    }

    /// <summary>
    /// 幻兽帕鲁经典【帕鲁球】投掷与收服系统：
    /// 右手按 B 掷出发光帕鲁球；命中任意帕鲁后触发三次剧烈摇晃判定（血量低于 40% 收服率高达 95%！），
    /// 收服成功后绽放金光、登入帕鲁图鉴并直接解锁该领主专属魔典禁咒！
    /// </summary>
    public sealed class PalSphereCapture : MonoBehaviour
    {
        Vector3 vel;
        bool capturing;
        PalCreatureAgent target;
        float capTimer;
        int shakesDone;
        bool willSucceed;
        Font uiFont;
        SealEffects fx;
        Transform orbMesh;

        public static PalSphereCapture Throw(Vector3 origin, Vector3 dir, SealEffects effects, Font font)
        {
            var go = new GameObject("PalSphere");
            go.transform.position = origin;
            var ps = go.AddComponent<PalSphereCapture>();
            ps.vel = dir.normalized * 17.5f + Vector3.up * 2.2f;
            ps.fx = effects;
            ps.uiFont = font;
            ps.BuildSphere();
            ArcaneAudioHaptics.PlayCast(origin, 2, 2);
            return ps;
        }

        public static PalSphereCapture SpawnShowcase(Transform parent, Vector3 pos, float scale = 1f)
        {
            var go = new GameObject("ShowcasePalSphere") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * scale;
            var ps = go.AddComponent<PalSphereCapture>();
            ps.enabled = false;
            ps.BuildSphere();
            return ps;
        }

        void BuildSphere()
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s.transform.SetParent(transform, false);
            s.transform.localScale = Vector3.one * 0.24f;
            var c = s.GetComponent<Collider>();
            if (c) SpellForms.DestroyObject(c);
            var mr = s.GetComponent<MeshRenderer>();
            mr.sharedMaterial = SpellForms.DragonMaterial(null);
            SpellForms.SetupRenderer(mr);
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_Tint", new Color(0.18f, 0.88f, 1.0f));
            mpb.SetColor("_Tint2", Color.white);
            mr.SetPropertyBlock(mpb);
            orbMesh = s.transform;

            var band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            band.transform.SetParent(orbMesh, false);
            band.transform.localScale = new Vector3(1.06f, 0.10f, 1.06f);
            var bc = band.GetComponent<Collider>();
            if (bc) SpellForms.DestroyObject(bc);
            var bmr = band.GetComponent<MeshRenderer>();
            bmr.sharedMaterial = SpellForms.Material(null);
            var bmpb = new MaterialPropertyBlock();
            bmpb.SetColor("_Tint", new Color(0.15f, 0.95f, 1.0f));
            bmpb.SetColor("_Tint2", new Color(1f, 0.92f, 0.4f));
            bmpb.SetFloat("_Style", 2f); bmpb.SetFloat("_Alpha", 0.95f);
            bmr.SetPropertyBlock(bmpb);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (!capturing)
            {
                Vector3 prev = transform.position;
                vel.y -= 7.8f * dt;
                transform.position += vel * dt;
                if (orbMesh) orbMesh.Rotate(Vector3.right, 520f * dt, Space.Self);

                // Check hit against any living Palworld creature!
                var hitPal = PalEcosystem.FindAimTarget(prev, vel.normalized, (transform.position - prev).magnitude + 1.1f, 32f);
                if (hitPal && Vector3.Distance(transform.position, hitPal.CenterWorld) <= hitPal.hitRadius + 0.55f)
                {
                    BeginCapture(hitPal);
                    return;
                }
                if (transform.position.y < -15f || vel.magnitude < 0.1f) Destroy(gameObject);
            }
            else
            {
                capTimer += dt;
                // Dramatic 3-pulse Palworld wobble animation!
                float wobble = Mathf.Sin(capTimer * 18f) * 26f * Mathf.Clamp01(1f - Mathf.Repeat(capTimer, 0.72f));
                if (orbMesh) orbMesh.localRotation = Quaternion.Euler(0f, 0f, wobble);
                int curShake = Mathf.FloorToInt(capTimer / 0.72f);
                if (curShake > shakesDone && curShake <= 3)
                {
                    shakesDone = curShake;
                    ArcaneAudioHaptics.PlayStrokeChime(shakesDone + 2);
                    if (uiFont) DamagePopup.Spawn(transform.position + Vector3.up * 0.55f, $"◎ 帕鲁球判定 {shakesDone}/3...", new Color(0.35f, 0.95f, 1f), uiFont, false);
                }
                if (capTimer >= 2.25f)
                {
                    FinishCapture();
                }
            }
        }

        void BeginCapture(PalCreatureAgent pal)
        {
            capturing = true;
            target = pal;
            capTimer = 0f;
            shakesDone = 0;
            transform.position = pal.transform.position + Vector3.up * 0.85f;
            float hpRatio = pal.currentHp / (float)Mathf.Max(1, pal.maxHp);
            bool isBoss = pal.role == PalRole.ColossalBoss || pal.role == PalRole.ArchGuardian;
            float chance = hpRatio <= 0.40f ? 0.95f : (isBoss ? 0.35f : 0.70f);
            willSucceed = Random.value <= chance;
            SpellImpactEffects.Spawn(transform.position, Vector3.up, 2, 2, false);
            pal.SetCaptureHidden(true);
            ArcaneAudioHaptics.PlayImpact(transform.position, false);
        }

        void FinishCapture()
        {
            if (willSucceed && target)
            {
                PlayerVitality.RegisterCapture(target.speciesName);
                ArcaneAudioHaptics.PlayUnlockFanfare();
                SpellImpactEffects.Spawn(transform.position, Vector3.up, 13, 3, true);
                if (uiFont) DamagePopup.Spawn(transform.position + Vector3.up * 1.1f, $"✦ 收服成功！【{target.speciesName}】已入图鉴！", new Color(1f, 0.90f, 0.25f), uiFont, true);
                target.OnCaptured();
            }
            else if (target)
            {
                target.SetCaptureHidden(false);
                if (uiFont) DamagePopup.Spawn(transform.position + Vector3.up * 0.8f, $"挣脱了！先压低【{target.speciesName}】血量再掷球！", new Color(1f, 0.52f, 0.32f), uiFont, false);
            }
            Destroy(gameObject);
        }
    }
}
