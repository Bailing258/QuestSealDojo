using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace QuestSealDojo
{
    /// <summary>
    /// 散布于《Fantasy Kingdom》中的发光秘境魔典卷轴碑：
    /// 玩家在 VR 中靠近 3.8m 即触发金色奥术光爆，自动解锁对应秘境禁术并写入魔典！
    /// </summary>
    public sealed class ArcaneScrollShrine : MonoBehaviour
    {
        public string shrineId = "shrine_0";
        public string shrineName = "翠谷卷轴碑";
        public Font uiFont;
        bool claimed;
        Transform crystalVisual;
        Text labelText;

        public void Configure(string id, string title, Font font)
        {
            shrineId = id;
            shrineName = title;
            uiFont = font;
            foreach (Transform c in transform)
                if (c.name.Contains("Scroll") || c.name.Contains("Halo")) crystalVisual = c;
            if (font)
            {
                labelText = WandPlay.Label(transform, font, new Vector3(0f, 2.35f, 0f), 0.0028f, 760, 130, 38);
                labelText.color = new Color(1.0f, 0.92f, 0.56f);
                labelText.text = $"✦ {shrineName} ✦\n靠近领悟失落禁术";
            }
        }

        void Update()
        {
            if (crystalVisual) crystalVisual.Rotate(Vector3.up, (claimed ? 18f : 58f) * Time.deltaTime, Space.World);
            var cam = Camera.main;
            if (!cam) return;
            if (labelText)
            {
                Vector3 d = labelText.transform.parent.position - cam.transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > 0.001f) labelText.transform.parent.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            }

            if (claimed || GrimoireProgression.Active == null) return;
            if (Vector3.ProjectOnPlane(cam.transform.position - transform.position, Vector3.up).magnitude <= 3.8f)
            {
                claimed = true;
                var unlocked = GrimoireProgression.Active.OnShrineDiscovered(shrineId);
                if (labelText)
                {
                    labelText.color = new Color(0.42f, 0.98f, 0.72f);
                    labelText.text = $"✓ {shrineName} 已领悟";
                }
                var fx = Object.FindFirstObjectByType<SealEffects>();
                if (fx)
                {
                    for (int i = 0; i < 24; i++)
                        fx.WandParticle(transform.position + Vector3.up * 1.6f, Random.onUnitSphere * 2.6f,
                            new Color(1f, 0.85f, 0.35f), 0.14f, 0.65f, false, 0f);
                }
                if (unlocked.Count > 0)
                {
                    string names = string.Join("、", unlocked.ConvertAll(x => x.name));
                    DamagePopup.Spawn(transform.position + Vector3.up * 2.6f, $"✦ 解锁禁术：{names}", new Color(1f, 0.90f, 0.36f), uiFont, true);
                }
            }
        }
    }
}
