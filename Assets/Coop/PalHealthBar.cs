using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace QuestSealDojo
{
    /// <summary>
    /// 3D 世界空间怪物血条与铭牌组件（支持编辑模式截图预览 + VR 运行时自动朝向玩家视角）：
    /// 显示等级、名称、元素克制徽记、血量数值与平滑扣血延迟条。
    /// </summary>
    public sealed class PalHealthBar : MonoBehaviour
    {
        Transform fillTransform;
        Transform delayTransform;
        Text titleText;
        Text hpText;
        float currentRatio = 1f;
        float delayRatio = 1f;
        float barWidth = 1.4f;
        float barHeight = 0.14f;
        bool isBoss;

        static Material sharedBgMat, sharedFrameMat, sharedDelayMat;

        static Material GetUnlitMat(ref Material slot, string name, Color col)
        {
            if (slot) return slot;
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (!sh) sh = Shader.Find("Sprites/Default");
            if (!sh) return null;
            slot = new Material(sh) { name = name };
            slot.SetColor("_BaseColor", col);
            return slot;
        }

        static GameObject MakeBarQuad(Transform parent, string name, Material mat, Vector3 pos, Vector3 scale)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            q.transform.SetParent(parent, false);
            q.transform.localPosition = pos;
            q.transform.localScale = scale;
            var col = q.GetComponent<Collider>();
            if (col)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return q;
        }

        public static PalHealthBar Attach(Transform creatureRoot, string label, int level, int affinity, int maxHp, bool boss, float localHeadY, Font font)
        {
            var old = creatureRoot.Find("PalHealthBar");
            if (old)
            {
                if (Application.isPlaying) Destroy(old.gameObject);
                else DestroyImmediate(old.gameObject);
            }

            var go = new GameObject("PalHealthBar");
            go.transform.SetParent(creatureRoot, false);
            go.transform.localPosition = new Vector3(0f, localHeadY, 0f);
            // Counter-scale slightly so huge 5m bosses have wide stately bars and 1m small mobs have crisp readable bars!
            float inv = 1f / Mathf.Max(0.5f, creatureRoot.localScale.y);
            go.transform.localScale = Vector3.one * inv;

            var hb = go.AddComponent<PalHealthBar>();
            hb.isBoss = boss;
            hb.barWidth = boss ? 1.85f : 0.76f;
            hb.barHeight = boss ? 0.135f : 0.075f;

            var frameMat = GetUnlitMat(ref sharedFrameMat, "PalHpFrame", boss ? new Color(0.86f, 0.70f, 0.30f) : new Color(0.16f, 0.16f, 0.20f));
            var bgMat = GetUnlitMat(ref sharedBgMat, "PalHpBg", new Color(0.06f, 0.06f, 0.09f));
            var delayMat = GetUnlitMat(ref sharedDelayMat, "PalHpDelay", new Color(1.0f, 0.90f, 0.60f));

            var fillSh = Shader.Find("Universal Render Pipeline/Unlit");
            if (!fillSh) fillSh = Shader.Find("Sprites/Default");
            Material fillMat = null, badgeMat = null;
            if (fillSh)
            {
                fillMat = new Material(fillSh) { name = "PalHpFill" };
                Color fillColor = boss ? new Color(0.90f, 0.20f, 0.18f) : new Color(0.24f, 0.84f, 0.44f);
                fillMat.SetColor("_BaseColor", fillColor);

                badgeMat = new Material(fillSh) { name = "PalAffinityBadge" };
                badgeMat.SetColor("_BaseColor", SpellVfxCatalog.ElementColor(Mathf.Clamp(affinity, 1, 4)));
            }

            // Sleek minimal AAA RPG HP bar
            MakeBarQuad(go.transform, "Frame", frameMat, new Vector3(0f, 0f, 0.006f), new Vector3(hb.barWidth + 0.045f, hb.barHeight + 0.038f, 1f));
            MakeBarQuad(go.transform, "Back", bgMat, new Vector3(0f, 0f, 0.004f), new Vector3(hb.barWidth, hb.barHeight, 1f));

            var delayObj = MakeBarQuad(go.transform, "DelayFill", delayMat, new Vector3(0f, 0f, 0.002f), new Vector3(hb.barWidth, hb.barHeight * 0.84f, 1f));
            hb.delayTransform = delayObj.transform;

            var fillObj = MakeBarQuad(go.transform, "HpFill", fillMat, new Vector3(0f, 0f, 0.000f), new Vector3(hb.barWidth, hb.barHeight * 0.84f, 1f));
            hb.fillTransform = fillObj.transform;

            // Compact glowing elemental affinity diamond
            var badge = MakeBarQuad(go.transform, "ElementBadge", badgeMat, new Vector3(-hb.barWidth * 0.5f - (boss ? 0.14f : 0.08f), 0f, 0f),
                Vector3.one * (boss ? 0.17f : 0.10f));
            badge.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            // Clean, crisp RPG Nameplate
            if (font)
            {
                string elemName = Affinities.Names[Mathf.Clamp(affinity, 1, 4)];
                string header = boss
                    ? $"Lv.{level} {label}"
                    : $"Lv.{level} {label} [{elemName}]";
                hb.titleText = CreateLabel(go.transform, font, header, new Vector3(0f, hb.barHeight * 0.5f + (boss ? 0.16f : 0.10f), -0.005f),
                    boss ? 0.0034f : 0.0022f, boss ? 900 : 560, 110, boss ? 42 : 32,
                    boss ? new Color(1f, 0.94f, 0.72f) : new Color(0.94f, 0.97f, 1f));
                hb.hpText = CreateLabel(go.transform, font, $"{maxHp}/{maxHp}", new Vector3(0f, 0f, -0.008f),
                    boss ? 0.0022f : 0.0015f, 420, 84, boss ? 34 : 26, Color.white);
            }

            hb.SetHp(maxHp, maxHp);
            return hb;
        }

        static Text CreateLabel(Transform parent, Font font, string content, Vector3 localPos, float scale, int w, int h, int fontSize, Color color)
        {
            var cgo = new GameObject("LabelCanvas", typeof(RectTransform), typeof(Canvas));
            var rect = (RectTransform)cgo.transform;
            rect.SetParent(parent, false);
            rect.localPosition = localPos;
            rect.localScale = Vector3.one * scale;
            rect.sizeDelta = new Vector2(w, h);
            cgo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

            var tgo = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Outline));
            var tr = (RectTransform)tgo.transform;
            tr.SetParent(rect, false);
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            var txt = tgo.GetComponent<Text>();
            txt.font = font; txt.fontSize = fontSize; txt.alignment = TextAnchor.MiddleCenter;
            txt.raycastTarget = false; txt.color = color; txt.text = content;
            var ol = tgo.GetComponent<Outline>();
            ol.effectColor = new Color(0.05f, 0.04f, 0.08f, 0.92f);
            ol.effectDistance = new Vector2(2f, -2f);
            return txt;
        }

        public void SetHp(int hp, int maxHp)
        {
            currentRatio = Mathf.Clamp01(hp / (float)Mathf.Max(1, maxHp));
            if (!Application.isPlaying) delayRatio = currentRatio;
            ApplyFill(fillTransform, currentRatio);
            if (!Application.isPlaying) ApplyFill(delayTransform, delayRatio);
            if (hpText) hpText.text = (hp > 0 && currentRatio <= 0.40f)
                ? $"{hp} / {maxHp}  [可收服·B]"
                : $"{Mathf.Max(0, hp)} / {maxHp}";
        }

        void ApplyFill(Transform t, float ratio)
        {
            if (!t) return;
            float w = barWidth * Mathf.Clamp01(ratio);
            t.localScale = new Vector3(Mathf.Max(0.001f, w), barHeight * 0.86f, 1f);
            t.localPosition = new Vector3(-barWidth * 0.5f + w * 0.5f, 0f, t.localPosition.z);
        }

        public void FacePoint(Vector3 eyePos)
        {
            Vector3 dir = transform.position - eyePos;
            float dist = dir.magnitude;
            // Distance-aware AAA RPG culling: hide distant peaceful small-mob bars so wide vistas stay clean & uncluttered!
            bool show = isBoss ? (dist < 46f || currentRatio < 0.99f) : (dist < 15.5f || currentRatio < 0.99f);
            for (int i = 0; i < transform.childCount; i++)
                transform.GetChild(i).gameObject.SetActive(show);
            if (!show) return;

            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        void LateUpdate()
        {
            if (delayRatio > currentRatio)
            {
                delayRatio = Mathf.MoveTowards(delayRatio, currentRatio, Time.deltaTime * 0.65f);
                ApplyFill(delayTransform, delayRatio);
            }
            var cam = Camera.main;
            if (cam) FacePoint(cam.transform.position);
        }
    }
}
