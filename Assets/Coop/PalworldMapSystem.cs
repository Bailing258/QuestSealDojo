using UnityEngine;
using UnityEngine.UI;

namespace QuestSealDojo
{
    public enum PalBiome
    {
        WindsweptHills = 0,   // 初始台地（翡翠草原 + 帕鲁基地 + 雷恩高塔）
        DessicatedDesert = 1, // 干燥沙漠（金黄沙丘 + 阿努比斯遗迹 + 绿洲）
        MountObsidian = 2,    // 黑曜火山（暗黑玄武岩 + 熔岩河 + 焰煌领主）
        AstralMountains = 3   // 白银雪原（皑皑雪峰 + 冰晶 + 唤冬兽 + 远望世界树）
    }

    /// <summary>
    /// 幻兽帕鲁·帕洛斯群岛 4 大生态区域实时探测与氛围切换系统：
    /// 当玩家在 VR 中移动跨越不同生态区时，自动弹出区域横幅并平滑切换对应区域的雾色与环境氛围，支持快速传送点/帕鲁终端交互提示。
    /// </summary>
    public sealed class PalworldMapSystem : MonoBehaviour
    {
        public Font font;
        public Transform fastTravelStatue;
        public Transform palboxTerminal;

        PalBiome currentBiome = (PalBiome)(-1);
        Text bannerText;
        float bannerTimer;
        bool fastTravelUnlocked;
        int fastTravelIndex;

        static readonly (string label, Vector2 xz)[] FastTravelWaypoints =
        {
            ("王城翠谷营地 · 魔典祭坛", new Vector2(0f, 0f)),
            ("翡翠河畔广场 · 碧水帕鲁栖息地", new Vector2(22f, 14f)),
            ("红枫高地悬崖 · 焰煌炽热领地", new Vector2(-24f, 18f)),
            ("皇家古堡城门 · 圣兽唤冬兽广场", new Vector2(18f, 34f))
        };

        static readonly string[] BiomeTitles =
        {
            "王城翠谷 · Emerald Citadel Meadow",
            "翡翠河岸 · Turquoise Riverbank",
            "红枫高地 · Autumn Maple Ridge",
            "皇家城堡 · Royal Keep Highlands"
        };

        static readonly string[] BiomeSubtitles =
        {
            "帕鲁栖息：棉悠悠 / 火绒狐 / 暴电熊 / 森猛犸",
            "河岸栖息：佩克龙 / 企丸丸 · 留意盘踞河谷的阿斯莫德",
            "林地栖息：焰煌 · 斯瓦尔特在红枫林缘巡游",
            "古堡秘境：王城城墙外环 · 圣兽【唤冬兽】与【阿努比斯】"
        };

        static readonly Color[] BiomeFogColors =
        {
            new Color(0.75f, 0.87f, 0.96f), // 王城翠谷：清澈晴空薄雾
            new Color(0.72f, 0.89f, 0.94f), // 翡翠河岸：清润碧水晨雾
            new Color(0.92f, 0.82f, 0.72f), // 红枫高地：暖金枫叶夕雾
            new Color(0.80f, 0.88f, 0.98f)  // 皇家城堡：高空苍穹薄雾
        };

        public static PalBiome DetectBiome(Vector3 pos)
        {
            if (pos.x < -16f && pos.z > 10f) return PalBiome.MountObsidian;
            if (pos.x > 16f && pos.z < 24f) return PalBiome.DessicatedDesert;
            if (pos.z > 28f) return PalBiome.AstralMountains;
            return PalBiome.WindsweptHills;
        }

        public static string BiomeName(Vector3 pos) => BiomeTitles[(int)DetectBiome(pos)];

        void Start()
        {
            var rig = Object.FindFirstObjectByType<OVRCameraRig>();
            if (rig && rig.centerEyeAnchor && font)
            {
                bannerText = WandPlay.Label(rig.centerEyeAnchor, font, new Vector3(0f, 0.11f, 1.15f), 0.00052f, 1280, 180, 38);
                bannerText.text = "";
            }
        }

        void ShowBanner(string line1, string line2, float duration = 3.2f)
        {
            if (!bannerText) return;
            bannerText.text = $"— {line1} —\n{line2}";
            bannerTimer = duration;
        }

        void Update()
        {
            var cam = Camera.main;
            if (!cam) return;
            Vector3 p = cam.transform.position;

            PalBiome b = DetectBiome(p);
            if (b != currentBiome)
            {
                currentBiome = b;
                ShowBanner("进入区域 · " + BiomeTitles[(int)b], BiomeSubtitles[(int)b], 3.6f);
            }

            // Smooth atmospheric fog transition matching the active Palworld biome
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, BiomeFogColors[(int)currentBiome], Time.deltaTime * 1.8f);

            // Fast Travel Statue discovery prompt
            if (!fastTravelUnlocked && fastTravelStatue && Vector3.ProjectOnPlane(p - fastTravelStatue.position, Vector3.up).magnitude < 4.5f)
            {
                fastTravelUnlocked = true;
                ArcaneAudioHaptics.PlayUnlockFanfare();
                ShowBanner("已解锁巨鹰快速传送点 · 王城翠谷", "靠近雕像按 Y 在王城 4 大绝美地标间瞬间传送", 3.8f);
            }

            if (bannerTimer > 0f)
            {
                bannerTimer -= Time.deltaTime;
                if (bannerText)
                {
                    var c = bannerText.color;
                    c.a = Mathf.Clamp01(bannerTimer / 0.6f);
                    bannerText.color = c;
                    if (bannerTimer <= 0f) bannerText.text = "";
                }
            }
        }

        /// <summary>靠近巨鹰雕像或已解锁传送点后，按 Y 即可在王城 4 大地标间星界瞬移并贴地落点！</summary>
        public bool TryFastTravel(Transform rigRoot)
        {
            if (!rigRoot) return false;
            Vector3 cur = rigRoot.position;
            bool nearStatue = fastTravelStatue && Vector3.ProjectOnPlane(cur - fastTravelStatue.position, Vector3.up).magnitude <= 5.5f;
            if (!nearStatue && !fastTravelUnlocked) return false;

            fastTravelIndex = (fastTravelIndex + 1) % FastTravelWaypoints.Length;
            var wp = FastTravelWaypoints[fastTravelIndex];
            Vector3 dest = new Vector3(wp.xz.x, cur.y, wp.xz.y);
            if (Physics.Raycast(new Vector3(wp.xz.x, 45f, wp.xz.y), Vector3.down, out var hit, 95f, 1 << SealEffects.FieldLayer))
                dest.y = hit.point.y + 0.05f;
            rigRoot.position = dest;
            SpellImpactEffects.Spawn(dest + Vector3.up * 0.6f, Vector3.up, 2, 2, true);
            ArcaneAudioHaptics.PlayUnlockFanfare();
            ShowBanner($"星界传送抵达 · {wp.label}", $"第 {fastTravelIndex + 1}/{FastTravelWaypoints.Length} 处传送坐标", 3.2f);
            return true;
        }
    }
}
