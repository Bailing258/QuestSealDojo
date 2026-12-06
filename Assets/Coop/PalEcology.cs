using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace QuestSealDojo
{
    public enum PalRole
    {
        ColossalBoss = 0, // 4.5m~5.8m 庞大领主 Boss（巡逻、领地威慑、支援周围小怪、反击元素弹）
        OasisGrazer = 1,  // 0.9m~1.1m 温和绿洲食草小怪（棉悠悠：成群漫步吃草，受惊四散奔逃）
        LagoonSwimmer = 2,// 0.9m~1.0m 星泉戏水小怪（企丸丸：环绕绿洲水面摇摆戏水，好奇观望玩家）
        PackScout = 3,    // 1.0m~1.4m 沙漠群居掠食小怪（火绒狐/疾旋鼬：敏捷绕行、群体仇恨追击）
        ArchGuardian = 4  // 3.5m~4.0m 神道守卫精英（阿努比斯：守卫须弥神道拱门，警戒反击）
    }

    /// <summary>漂浮伤害数字/克制提示弹出组件。</summary>
    internal sealed class DamagePopup : MonoBehaviour
    {
        float age;
        Text txt;
        Color startColor;

        public static void Spawn(Vector3 worldPos, string text, Color color, Font font, bool big)
        {
            if (!font) return;
            var go = new GameObject("DamagePopup", typeof(RectTransform), typeof(Canvas));
            go.transform.position = worldPos;
            go.transform.localScale = Vector3.one * (big ? 0.0052f : 0.0036f);
            ((RectTransform)go.transform).sizeDelta = new Vector2(600, 140);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

            var tgo = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Outline));
            var tr = (RectTransform)tgo.transform;
            tr.SetParent(go.transform, false);
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            var t = tgo.GetComponent<Text>();
            t.font = font; t.fontSize = big ? 58 : 42; t.alignment = TextAnchor.MiddleCenter;
            t.color = color; t.text = text; t.raycastTarget = false;
            var ol = tgo.GetComponent<Outline>();
            ol.effectColor = new Color(0.05f, 0.03f, 0.06f, 0.95f);
            ol.effectDistance = new Vector2(2f, -2f);

            var dp = go.AddComponent<DamagePopup>();
            dp.txt = t; dp.startColor = color;
        }

        void Update()
        {
            age += Time.deltaTime;
            transform.position += Vector3.up * (1.25f * Time.deltaTime);
            var cam = Camera.main;
            if (cam)
            {
                Vector3 d = transform.position - cam.transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            }
            if (txt)
            {
                var c = startColor;
                c.a = Mathf.Clamp01(1f - age / 1.15f);
                txt.color = c;
            }
            if (age >= 1.15f) Destroy(gameObject);
        }
    }

    /// <summary>全局活体帕鲁生态管理器：供魔杖法术弹体实时命中检测与群体生态互动。</summary>
    public static class PalEcosystem
    {
        static readonly List<PalCreatureAgent> agents = new List<PalCreatureAgent>(32);

        public static int Count => agents.Count;
        public static void ScatterPrey(Vector3 predator,float radius){
            foreach(var a in agents)if(a && a.IsAlive && (a.role==PalRole.OasisGrazer || a.role==PalRole.LagoonSwimmer) &&
               (a.transform.position-predator).sqrMagnitude<=radius*radius)a.AlertPack(predator,true);
        }

        public static void Register(PalCreatureAgent a)
        {
            if (a && !agents.Contains(a)) agents.Add(a);
        }

        public static void Unregister(PalCreatureAgent a)
        {
            if (a) agents.Remove(a);
        }

        public static void NotifyNearby(Vector3 origin, Vector3 threatPos, bool scatterGrazers)
        {
            for (int i = 0; i < agents.Count; i++)
            {
                var a = agents[i];
                if (!a || !a.IsAlive) continue;
                float dist = Vector3.Distance(a.transform.position, origin);
                if (dist <= 12.5f) a.AlertPack(threatPos, scatterGrazers);
            }
        }

        public static void ApplyGravityPull(Vector3 center, float radius, float pullSpeed, float dt)
        {
            for (int i = 0; i < agents.Count; i++)
            {
                var a = agents[i];
                if (!a || !a.IsAlive) continue;
                if (Vector3.Distance(a.transform.position, center) <= radius)
                    a.PullToward(center, pullSpeed, dt);
            }
        }

        public static void ApplyAreaDamage(Vector3 center, float radius, SpellMix spell, SealEffects fx, float dmgMult, bool timeStop)
        {
            if(GiantHunt.Active)GiantHunt.Active.AreaHit(center,radius,spell,dmgMult);
            for (int i = 0; i < agents.Count; i++)
            {
                var a = agents[i];
                if (!a || !a.IsAlive) continue;
                if (Vector3.Distance(a.CenterWorld, center) <= radius + a.hitRadius)
                {
                    if (timeStop) a.ApplyTimeStop(2.5f);
                    Vector3 dir = (a.CenterWorld - center).normalized;
                    a.TakeSpellHit(spell, a.CenterWorld, dir.sqrMagnitude > 0.01f ? dir : Vector3.forward, fx, dmgMult);
                }
            }
        }

        /// <summary>磁吸瞄准锁定扫描：在指定锥角与距离内找到最贴近魔杖指向的存活帕鲁（优先锁定巨型 Boss）。</summary>
        public static PalCreatureAgent FindAimTarget(Vector3 origin, Vector3 forward, float maxDist, float maxAngleDeg)
        {
            PalCreatureAgent best = null;
            float bestScore = float.MaxValue;
            float cosMin = Mathf.Cos(maxAngleDeg * Mathf.Deg2Rad);
            Vector3 fwd = forward.normalized;
            for (int i = 0; i < agents.Count; i++)
            {
                var a = agents[i];
                if (!a || !a.IsAlive) continue;
                Vector3 to = a.CenterWorld - origin;
                float dist = to.magnitude;
                if (dist < 0.8f || dist > maxDist) continue;
                float dot = Vector3.Dot(to / dist, fwd);
                // Allow slightly wider cone for giant 5m bosses!
                float effectiveCos = (a.role == PalRole.ColossalBoss) ? Mathf.Cos((maxAngleDeg + 4f) * Mathf.Deg2Rad) : cosMin;
                if (dot < effectiveCos) continue;
                float score = (1f - dot) * 40f + dist * 0.04f - (a.role == PalRole.ColossalBoss ? 0.18f : 0f);
                if (score < bestScore) { bestScore = score; best = a; }
            }
            return best;
        }

        public static bool TryHit(Vector3 from, Vector3 to, SpellMix spell, SealEffects fx, out Vector3 hitPoint, float dmgMult = 1f, int impactElement = 0,int field=0)
        {
            hitPoint = to;
            PalCreatureAgent best = null;
            float bestT = 2f;
            Vector3 ab = to - from;
            float ab2 = Mathf.Max(0.000001f, ab.sqrMagnitude);

            for (int i = 0; i < agents.Count; i++)
            {
                var a = agents[i];
                if (!a || !a.IsAlive) continue;
                Vector3 c = a.CenterWorld;
                float t = Mathf.Clamp01(Vector3.Dot(c - from, ab) / ab2);
                Vector3 closest = from + ab * t;
                float rad = a.hitRadius + 0.25f * spell.power + (spell.form == SpellForms.Dragon ? 0.45f : 0f);
                if (t < bestT && Vector3.Distance(closest, c) <= rad)
                {
                    bestT = t;
                    best = a;
                }
            }
            if (!best) return false;

            hitPoint = from + ab * bestT;
            Vector3 dir = ab.sqrMagnitude > 0.0001f ? ab.normalized : Vector3.forward;
            best.TakeSpellHit(spell, hitPoint, dir, fx, dmgMult, impactElement,field);

            // AOE splash / Pillar hit onto neighboring pack mobs!
            if (spell.power >= 2 || spell.form == SpellForms.Pillar || dmgMult >= 1.5f)
            {
                float splash = (spell.form == SpellForms.Pillar || dmgMult >= 1.8f) ? 3.8f : 2.3f;
                for (int i = 0; i < agents.Count; i++)
                {
                    var other = agents[i];
                    if (!other || other == best || !other.IsAlive) continue;
                    if (Vector3.Distance(other.CenterWorld, hitPoint) <= splash + other.hitRadius)
                        other.TakeSpellHit(spell, other.CenterWorld, dir, fx, dmgMult * 0.8f);
                }
            }
            return true;
        }
    }
}
