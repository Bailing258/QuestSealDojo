using System;
using System.Collections.Generic;
using UnityEngine;

namespace QuestSealDojo
{
    public enum GrimoireUnlockMode
    {
        Starter = 0,     // 初始掌握
        RuneMix = 1,     // 画符融合解锁
        CastCount = 2,   // 施法次数/蓄力解锁
        MobKills = 3,    // 击败任意帕鲁解锁
        Shrine = 4,      // 探索王国魔典卷轴碑解锁
        BossKill = 5,    // 击败指定巨型帕鲁领主 Boss 解锁
        Mastery = 6      // 魔典累计解锁数达成解锁
    }

    [Serializable]
    public sealed class GrimoireSpellDef
    {
        public int id;                  // 0..35
        public int chapter;             // 0..5 (6大章节)
        public string name;             // 法术名
        public string subtitle;         // 副标题/口诀
        public string unlockHint;       // 解锁条件说明
        public GrimoireUnlockMode unlockMode;
        public string unlockParam;      // Boss 物种关键词 / 卷轴ID / 次数阈值
        public int mixKind;             // 1..11 (兼容网络与元素克制)
        public int power;               // 1..3
        public int primaryElement;      // 1..16
        public int secondaryElement;    // 1..16
        public SpellFormKind primaryForm;
        public SpellChainMod chainMod;
        public int secondaryForm;       // -1 或 0..47
        public ForbiddenArtKind forbiddenArt; // 非 None 时直接释放灭世级多阶段禁咒（黑洞/陨星/剑域/时停等）！
        public float damageMultiplier;  // 伤害倍率 1.0..3.5

        public SpellVfxSpec ToVfxSpec()
        {
            return new SpellVfxSpec
            {
                id = 10000 + id,
                fieldMagic = FieldMagic.FromGrimoireId(id),
                name = name,
                primaryElement = primaryElement,
                secondaryElement = secondaryElement,
                primaryForm = (int)primaryForm,
                trajectory = id % SpellVfxCatalog.TrajectoryCount,
                chainMod = (int)chainMod,
                secondaryForm = secondaryForm,
                formation = (id * 3 + primaryElement) % SpellVfxCatalog.FormationCount,
                sealTopology = (id * 5 + secondaryElement) % SpellVfxCatalog.SealTopologyCount,
                scale = 0.96f + 0.10f * power + (secondaryForm >= 0 ? 0.08f : 0f),
                flowSpeed = 1.15f + (id % 5) * 0.14f
            };
        }

        public SpellMix ToSpellMix()
        {
            int legacyForm = primaryForm == SpellFormKind.Dragon ? SpellForms.Dragon
                : (primaryForm == SpellFormKind.Pillar ? SpellForms.Pillar : SpellForms.Bolt);
            return new SpellMix
            {
                kind = Mathf.Clamp(mixKind, 1, 11),
                power = Mathf.Clamp(power, 1, 3),
                weave = (id * 37 + primaryElement * 11 + secondaryElement * 5) & 255,
                form = legacyForm
            };
        }
    }

    [Serializable]
    public sealed class GrimoireSaveData
    {
        public List<int> unlockedIds = new List<int>();
        public int totalCasts;
        public int totalMobKills;
        public int equippedId = -1;
        public int fusedPrimaryId = -1;
        public int fusedSecondaryId = -1;
    }

    /// <summary>
    /// 《星陨奇幻魔典》完整 36 咒 / 6 大章节法术库与解锁进度系统：
    /// 支持画符融合解锁、施法熟练度解锁、探索卷轴碑解锁、6 大帕鲁领主击杀专属禁咒解锁，以及任意双法术自由熔炼（连通 147,456 组合空间）。
    /// </summary>
    public static class GrimoireRegistry
    {
        public const int ChapterCount = 13;
        public const int SpellsPerPage = 6;
        public const int SpellsPerChapter = 6; // TotalPages = 62 (372 Spells including 12 Cataclysmic Forbidden Arts!)
        public static int TotalPages => (All.Length + SpellsPerPage - 1) / SpellsPerPage;

        public static readonly string[] ChapterNames =
        {
            "第一章 · 元素初章",
            "第二章 · 复合秘术",
            "第三章 · 雕塑奥义",
            "第四章 · 秘境禁术",
            "第五章 · 帕鲁领主禁咒",
            "第六章 · 万咒熔炉",
            "第七章 · 东方仙境秘典",
            "第八章 · 星象神殿典籍",
            "第九章 · 兵器武魂大典",
            "第十章 · 极境自然灾厄",
            "第十一章 · 深渊星河禁典",
            "第十二章 · 创世万象宗师",
            "第十三章 · 太古灭世禁咒"
        };

        public static string ChapterNameForPage(int page)
        {
            if (page >= 60) return $"{ChapterNames[12]} ({page + 1}/{TotalPages}页)";
            if (page < 6) return ChapterNames[page];
            int ch = 6 + Mathf.Clamp((page - 6) / 9, 0, 5);
            return $"{ChapterNames[ch]} ({page + 1}/{TotalPages}页)";
        }

        static GrimoireSpellDef[] allSpells;
        public static GrimoireSpellDef[] All => allSpells ?? (allSpells = BuildAllSpells());

        static GrimoireSpellDef Make(
            int id, int ch, string name, string sub, string hint,
            GrimoireUnlockMode mode, string param, int mixKind, int power,
            int elemA, int elemB, SpellFormKind form, SpellChainMod chain, int secForm, float dmgMult)
        {
            return new GrimoireSpellDef
            {
                id = id, chapter = ch, name = name, subtitle = sub, unlockHint = hint,
                unlockMode = mode, unlockParam = param, mixKind = mixKind, power = power,
                primaryElement = elemA, secondaryElement = elemB, primaryForm = form,
                chainMod = chain, secondaryForm = secForm, damageMultiplier = dmgMult
            };
        }

        static GrimoireSpellDef[] BuildCore36()
        {
            return new[]
            {
                // ================= 第一章 · 元素初章（初始已解锁 6 咒） =================
                Make(0,  0, "岩锥裂地",   "画三角形 △ · 克水系",   "初始已掌握", GrimoireUnlockMode.Starter, "", 1, 1,  1,  7, SpellFormKind.CrystalEruption, SpellChainMod.Pure,         -1, 1.0f),
                Make(1,  0, "沧海灵珠",   "画圆形 ○ · 克火系",     "初始已掌握", GrimoireUnlockMode.Starter, "", 2, 1,  2, 10, SpellFormKind.Pillar,          SpellChainMod.Pure,         -1, 1.0f),
                Make(2,  0, "翠岚风刃",   "画方形 □ · 克地系",     "初始已掌握", GrimoireUnlockMode.Starter, "", 3, 1,  3, 11, SpellFormKind.CrescentBlade,   SpellChainMod.Pure,         -1, 1.0f),
                Make(3,  0, "炽炎爆星",   "画折线 ⚡ · 克风系",    "初始已掌握", GrimoireUnlockMode.Starter, "", 4, 1,  4,  8, SpellFormKind.MeteorRain,      SpellChainMod.Pure,         -1, 1.0f),
                Make(4,  0, "星尘秘弹",   "任意自由笔划 · 星穹系", "初始已掌握", GrimoireUnlockMode.Starter, "", 5, 1,  5, 15, SpellFormKind.LotusBloom,      SpellChainMod.MandalaSeal,  -1, 1.05f),
                Make(5,  0, "苍穹星盾",   "星穹结界 · 三重法阵",   "初始已掌握", GrimoireUnlockMode.Starter, "", 5, 2,  5, 12, SpellFormKind.AegisDome,       SpellChainMod.MandalaSeal,  -1, 1.15f),

                // ================= 第二章 · 复合秘术（画符双元素融合解锁 6 咒） =================
                Make(6,  1, "泥沼咒链笼", "画 △+○（地+水）融合",   "画符融合【地+水】解锁", GrimoireUnlockMode.RuneMix, "6",  6, 2,  6,  2, SpellFormKind.RunicChainCage,  SpellChainMod.MandalaSeal,  -1, 1.25f),
                Make(7,  1, "狂沙飓风带", "画 △+□（地+风）融合",   "画符融合【地+风】解锁", GrimoireUnlockMode.RuneMix, "7",  7, 2,  7, 13, SpellFormKind.VortexRibbon,    SpellChainMod.MandalaSeal,  -1, 1.25f),
                Make(8,  1, "陨火星陨彗", "画 △+⚡（地+火）融合",  "画符融合【地+火】解锁", GrimoireUnlockMode.RuneMix, "8",  8, 2,  8,  4, SpellFormKind.AstralComet,     SpellChainMod.DoubleMandala,-1, 1.35f),
                Make(9,  1, "熔岩裂空戟", "画 ○+⚡（水+火）融合",  "画符融合【水+火】解锁", GrimoireUnlockMode.RuneMix, "9",  9, 2,  9, 14, SpellFormKind.SkyHalberd,      SpellChainMod.MandalaSeal,  -1, 1.40f),
                Make(10, 1, "极霜雷霆冠", "画 ○+□（水+风）融合",   "画符融合【水+风】解锁", GrimoireUnlockMode.RuneMix, "10",10, 2, 10, 12, SpellFormKind.ThunderCrown,    SpellChainMod.DoubleMandala,-1, 1.35f),
                Make(11, 1, "焰风焚天凤", "画 □+⚡（风+火）融合",  "画符融合【风+火】解锁", GrimoireUnlockMode.RuneMix, "11",11, 2, 11, 14, SpellFormKind.PhoenixCrest,    SpellChainMod.MandalaSeal,  -1, 1.35f),

                // ================= 第三章 · 雕塑奥义（蓄力 / 施法 / 击杀小怪解锁 6 咒） =================
                Make(12, 2, "沧澜螺旋柱", "画竖线 ｜ 展开柱形",   "施放含2笔水符解锁",     GrimoireUnlockMode.CastCount, "water2", 2, 2,  2,  5, SpellFormKind.Pillar,          SpellChainMod.DoubleMandala,-1, 1.45f),
                Make(13, 2, "炽炎啸天神龙","画 S 线展开 18K 神龙", "施放含3笔火符解锁",     GrimoireUnlockMode.CastCount, "fire3",  4, 3,  4,  9, SpellFormKind.Dragon,          SpellChainMod.MandalaSeal,  -1, 1.65f),
                Make(14, 2, "天降陨星雨", "高空曼陀罗裂隙陨星",   "累计施放 3 次法术解锁", GrimoireUnlockMode.CastCount, "3",      8, 2,  8, 14, SpellFormKind.MeteorRain,      SpellChainMod.ChainCrystal, (int)SpellFormKind.CrystalEruption, 1.55f),
                Make(15, 2, "万剑归宗阵", "9 柄雕塑符文长剑悬空", "累计施放 5 次法术解锁", GrimoireUnlockMode.CastCount, "5",      3, 3, 12,  5, SpellFormKind.SwordArray,      SpellChainMod.MandalaSeal,  -1, 1.65f),
                Make(16, 2, "炽天光翼斩", "54 羽双层炽天使光翼",  "击败任意 1 只帕鲁解锁", GrimoireUnlockMode.MobKills,  "1",      4, 3, 14,  4, SpellFormKind.SeraphWings,     SpellChainMod.DoubleMandala,-1, 1.70f),
                Make(17, 2, "圣域晶华莲", "24 瓣圣莲 + 升腾灵柱", "击败任意 2 只帕鲁解锁", GrimoireUnlockMode.MobKills,  "2",      2, 3, 15,  5, SpellFormKind.LotusBloom,      SpellChainMod.ChainPillar,  (int)SpellFormKind.Pillar, 1.75f),

                // ================= 第四章 · 秘境禁术（探索王国 4 座发光卷轴祭坛解锁 6 咒） =================
                Make(18, 3, "巴洛克时之沙漏","黄铜星界齿轮时停域","触碰【翠谷卷轴碑】解锁",GrimoireUnlockMode.Shrine, "shrine_0", 7, 3, 13, 14, SpellFormKind.ChronoHourglass, SpellChainMod.DoubleMandala,-1, 1.80f),
                Make(19, 3, "星穹天球仪", "多层天体浑仪星轨镇压", "触碰【翠谷卷轴碑】解锁",GrimoireUnlockMode.Shrine, "shrine_0", 5, 3,  5, 12, SpellFormKind.CosmicOrrery,    SpellChainMod.MandalaSeal,  -1, 1.80f),
                Make(20, 3, "裂地极霜晶簇","11 柱冰晶破土连爆",   "触碰【河畔卷轴碑】解锁",GrimoireUnlockMode.Shrine, "shrine_1",10, 3, 10,  3, SpellFormKind.CrystalEruption, SpellChainMod.ChainPillar,  (int)SpellFormKind.Pillar, 1.85f),
                Make(21, 3, "裂空双月斩", "等离子新月十字斩击",   "触碰【河畔卷轴碑】解锁",GrimoireUnlockMode.Shrine, "shrine_1",11, 3, 12, 15, SpellFormKind.CrescentBlade,   SpellChainMod.ChainSwordArray,(int)SpellFormKind.SwordArray, 1.85f),
                Make(22, 3, "虚空星门·黑洞","巴洛克星门 + 奇点坍缩","触碰【古堡卷轴碑】解锁",GrimoireUnlockMode.Shrine, "shrine_2", 5, 3, 16, 15, SpellFormKind.DimensionalGate, SpellChainMod.DoubleMandala,(int)SpellFormKind.Singularity, 1.95f),
                Make(23, 3, "镇魂圣钟·陨星","黄金古钟音波 + 陨星连锁","触碰【红枫卷轴碑】解锁",GrimoireUnlockMode.Shrine, "shrine_3", 8, 3, 14, 13, SpellFormKind.SanctuaryBell,   SpellChainMod.ChainMeteor,  (int)SpellFormKind.MeteorRain, 1.95f),

                // ================= 第五章 · 帕鲁领主禁咒（击败 6 大巨型 Boss 解锁终极双形态！） =================
                Make(24, 4, "雷霆霸主·万剑神龙", "圣雷×炽炎 · 神龙+万剑连锁", "击败【暴电熊】领主解锁",   GrimoireUnlockMode.BossKill, "暴电熊",   4, 3, 12,  4, SpellFormKind.Dragon,          SpellChainMod.ChainSwordArray,(int)SpellFormKind.SwordArray,     2.35f),
                Make(25, 4, "翠谷巨兽·森罗晶莲", "岩金×翠岚 · 晶簇+圣莲连锁", "击败【森猛犸】领主解锁",   GrimoireUnlockMode.BossKill, "森猛犸",   1, 3,  1,  3, SpellFormKind.CrystalEruption, SpellChainMod.ChainLotus,     (int)SpellFormKind.LotusBloom,     2.35f),
                Make(26, 4, "河谷巨龙·沧海天球", "沧海×星穹 · 天球+水柱连锁", "击败【佩克龙】领主解锁",   GrimoireUnlockMode.BossKill, "佩克龙",   2, 3,  2,  5, SpellFormKind.CosmicOrrery,    SpellChainMod.ChainPillar,    (int)SpellFormKind.Pillar,         2.35f),
                Make(27, 4, "王城法老·日蚀沙漏", "时砂×日蚀 · 沙漏+陨星连锁", "击败【阿努比斯】领主解锁", GrimoireUnlockMode.BossKill, "阿努比斯", 7, 3, 13, 14, SpellFormKind.ChronoHourglass, SpellChainMod.ChainMeteor,    (int)SpellFormKind.MeteorRain,     2.40f),
                Make(28, 4, "红枫炽焰·熔岩光翼", "熔岩×日蚀 · 光翼+神龙连锁", "击败【焰煌】领主解锁",     GrimoireUnlockMode.BossKill, "焰煌",     9, 3,  9, 14, SpellFormKind.SeraphWings,     SpellChainMod.ChainCrystal,   (int)SpellFormKind.Dragon,         2.50f),
                Make(29, 4, "苍穹圣兽·极霜奇点", "极霜×幽渊 · 黑洞+冰簇连锁", "击败【唤冬兽】领主解锁",   GrimoireUnlockMode.BossKill, "唤冬兽",  10, 3, 10, 16, SpellFormKind.Singularity,     SpellChainMod.ChainCrystal,   (int)SpellFormKind.CrystalEruption,2.55f),

                // ================= 第六章 · 万咒熔炉（魔典收集度解锁神域双形态秘咒） =================
                Make(30, 5, "熔岩日蚀神龙",   "双形态禁咒 · 熔岩×日蚀", "累计解锁 10 个法术开启", GrimoireUnlockMode.Mastery, "10", 9, 3,  9, 14, SpellFormKind.Dragon,          SpellChainMod.ChainMeteor,    (int)SpellFormKind.MeteorRain,     2.20f),
                Make(31, 5, "星穹圣雷剑雨",   "双形态禁咒 · 星穹×圣雷", "累计解锁 14 个法术开启", GrimoireUnlockMode.Mastery, "14", 3, 3,  5, 12, SpellFormKind.SwordArray,      SpellChainMod.ChainLotus,     (int)SpellFormKind.LotusBloom,     2.25f),
                Make(32, 5, "蜃影圣莲星环",   "双形态禁咒 · 蜃影×星穹", "累计解锁 18 个法术开启", GrimoireUnlockMode.Mastery, "18", 2, 3, 15,  5, SpellFormKind.LotusBloom,      SpellChainMod.ChainPillar,    (int)SpellFormKind.CosmicOrrery,   2.30f),
                Make(33, 5, "时砂炽天审判",   "双形态禁咒 · 时砂×炽炎", "累计解锁 22 个法术开启", GrimoireUnlockMode.Mastery, "22", 8, 3, 13,  4, SpellFormKind.SeraphWings,     SpellChainMod.ChainSwordArray,(int)SpellFormKind.SwordArray,     2.35f),
                Make(34, 5, "幽渊天球终焉",   "双形态禁咒 · 幽渊×圣雷", "累计解锁 26 个法术开启", GrimoireUnlockMode.Mastery, "26", 5, 3, 16, 12, SpellFormKind.CosmicOrrery,    SpellChainMod.ChainCrystal,   (int)SpellFormKind.Singularity,    2.45f),
                Make(35, 5, "创世万象归元",   "全图鉴神域 · 589,824 终章","累计解锁 30 个法术开启",GrimoireUnlockMode.Mastery, "30", 9, 3, 14,  5, SpellFormKind.Dragon,          SpellChainMod.ChainLotus,     (int)SpellFormKind.SeraphWings,    2.60f),
            };
        }

        static GrimoireSpellDef[] BuildAllSpells()
        {
            var list = new List<GrimoireSpellDef>(360);
            list.AddRange(BuildCore36());

            // Expand with 324 additional genuinely distinct named 3D VFX spells across Chapters 7..12 (Total = 360 Named Sets!)
            // Spanning all 48 unique 3D sculpted geometries × 16 elements × 8 spatial formations × 8 seal topologies × secondary chains!
            int[][] chapterForms =
            {
                new[]{ 20, 21, 30, 38, 42, 43, 0, 7 },     // Ch.7 东方仙境：鸟居/五重塔/樱吹雪/翠竹枪林/孔雀翎/千灯/神龙/圣莲
                new[]{ 22, 23, 24, 35, 36, 37, 46, 17 },   // Ch.8 星象神殿：金字塔/齿轮钟/梅尔卡巴/星界王座/罗盘/棱镜/哥特圣殿/镇魂钟
                new[]{ 31, 32, 33, 34, 12, 4, 11, 47 },    // Ch.9 兵器武魂：三叉戟/泰坦雷锤/冥界双镰/圣轮飞刃/裂空天戟/万剑阵/双月斩/深渊巨锚
                new[]{ 27, 28, 29, 39, 40, 41, 16, 19 },   // Ch.10 极境自然：海啸/分形雷树/六角雪晶/深海触须/鹿角冠/苍狼巨颌/火凤/飓风缎带
                new[]{ 25, 26, 44, 45, 5, 9, 14, 18 },     // Ch.11 深渊星河：三叶纽结/双螺旋/戴森星核/漩涡星系/黑洞/天球仪/虚空星门/星陨彗核
                new[]{ 13, 15, 6, 8, 10, 2, 3, 1 }         // Ch.12 创世宗师：雷霆神冠/咒链笼/炽天翼/时之漏/晶簇/陨星雨/苍穹盾/螺旋柱 + 全形态双连锁
            };
            string[] prefixes = { "星辉", "太初", "沧溟", "赤曜", "极光", "幽冥", "圣煌", "岚风", "永夜", "穹苍", "炽金", "玄霜" };
            string[] bossKeys = { "暴电熊", "森猛犸", "佩克龙", "阿努比斯", "焰煌", "唤冬兽" };

            for (int id = 36; id < 360; id++)
            {
                int idx = id - 36;
                int chOffset = idx / 54; // 6 chapters × 54 spells = 324 spells!
                int ch = 6 + Mathf.Clamp(chOffset, 0, 5);
                var forms = chapterForms[ch - 6];
                int fPrimary = forms[idx % forms.Length];
                int fSecondary = ((idx % 3) == 0) ? ((fPrimary + 7 + (idx % 19)) % SpellVfxCatalog.FormCount) : -1;
                int e1 = 1 + ((id * 5 + ch * 3) % SpellVfxCatalog.ElementCount);
                int e2 = 1 + ((id * 7 + ch * 2 + 4) % SpellVfxCatalog.ElementCount);
                if (e2 == e1) e2 = 1 + (e1 % SpellVfxCatalog.ElementCount);

                string eName = SpellVfxCatalog.ElementNames[e1];
                string fName = SpellVfxCatalog.FormNames[fPrimary];
                string pref = prefixes[(id / 3) % prefixes.Length];
                string title = fSecondary >= 0
                    ? $"{pref}{eName}·{fName}×{SpellVfxCatalog.FormNames[fSecondary]}"
                    : $"{pref}{eName}·{SpellVfxCatalog.FormationNames[id % 8]}{fName}";

                // Diverse unlock loops: Cast milestones, Mob kills, Shrines, Boss kills, and Mastery!
                GrimoireUnlockMode uMode;
                string uParam, uHint;
                int bucket = idx % 5;
                if (bucket == 0)
                {
                    int req = 2 + (idx / 12);
                    uMode = GrimoireUnlockMode.CastCount; uParam = req.ToString();
                    uHint = $"累计施放 {req} 次法术解锁";
                }
                else if (bucket == 1)
                {
                    int req = 1 + (idx / 24);
                    uMode = GrimoireUnlockMode.MobKills; uParam = req.ToString();
                    uHint = $"累计击败 {req} 只帕鲁解锁";
                }
                else if (bucket == 2)
                {
                    int sh = idx % 4;
                    string[] shNames = { "翠谷卷轴碑", "河畔卷轴碑", "古堡卷轴碑", "红枫卷轴碑" };
                    uMode = GrimoireUnlockMode.Shrine; uParam = "shrine_" + sh;
                    uHint = $"探索触碰【{shNames[sh]}】解锁";
                }
                else if (bucket == 3)
                {
                    string bk = bossKeys[idx % bossKeys.Length];
                    uMode = GrimoireUnlockMode.BossKill; uParam = bk;
                    uHint = $"击败【{bk}】领主解锁";
                }
                else
                {
                    int req = 8 + (idx / 10);
                    uMode = GrimoireUnlockMode.Mastery; uParam = req.ToString();
                    uHint = $"魔典累计解锁 {req} 个法术破封";
                }

                int mixKind = 1 + ((e1 - 1) % 11);
                int pow = (fSecondary >= 0 || ch >= 10) ? 3 : 2;
                float dmgMult = 1.45f + (ch - 6) * 0.16f + (fSecondary >= 0 ? 0.35f : 0f);
                list.Add(Make(id, ch, title, $"{eName}×{SpellVfxCatalog.ElementNames[e2]} · {SpellVfxCatalog.FormationNames[id % 8]}阵型",
                    uHint, uMode, uParam, mixKind, pow, e1, e2, (SpellFormKind)fPrimary,
                    (SpellChainMod)(1 + (id % 7)), fSecondary, dmgMult));
            }

            // ================= 第十三章 · 太古灭世禁咒（12 大真实物理/多阶段世界级禁咒！黑洞与陨星初始即解！） =================
            void AddForbidden(int id, ForbiddenArtKind art, string name, string sub, string hint, GrimoireUnlockMode mode, string param, int elemA, int elemB, SpellFormKind form)
            {
                var def = Make(id, 12, name, sub, hint, mode, param, ForbiddenArtRunner.MixKindForArt(art), 3, elemA, elemB, form, SpellChainMod.DoubleMandala, -1, 3.20f);
                def.forbiddenArt = art;
                list.Add(def);
            }
            AddForbidden(360, ForbiddenArtKind.BlackHole,         "【禁咒】黑洞·终焉奇点",   "真实引力牵引全场帕鲁 + 超新星引爆", "初始即赠 · 握把+A 或魔典直放", GrimoireUnlockMode.Starter,   "",       16, 14, SpellFormKind.Singularity);
            AddForbidden(361, ForbiddenArtKind.SkyMeteor,         "【禁咒】天碍震星·灭世陨星","18m 高空星界裂隙坠落巨陨 + 熔岩震波","初始即赠 · 魔典装配直放",     GrimoireUnlockMode.Starter,   "",        9, 14, SpellFormKind.MeteorRain);
            AddForbidden(362, ForbiddenArtKind.SwordDomain,       "【禁咒】万剑天罚·剑域降临","18 柄巨型符文圣剑凌空齐射暴雨贯地", "累计施放 4 次法术解锁",       GrimoireUnlockMode.CastCount, "4",      12,  5, SpellFormKind.SwordArray);
            AddForbidden(363, ForbiddenArtKind.AbsoluteZero,      "【禁咒】永冬绝域·绝对零度","12 柱巨型冰川尖塔连环破土 + 全域冰缓","击败任意 1 只帕鲁解锁",       GrimoireUnlockMode.MobKills,  "1",      10,  2, SpellFormKind.SnowflakeFractal);
            AddForbidden(364, ForbiddenArtKind.CelestialThunder,  "【禁咒】九霄神雷·紫微天劫","高空雷冠持续劈下分形灭世天雷",       "触碰【翠谷卷轴碑】解锁",       GrimoireUnlockMode.Shrine,    "shrine_0",12,16, SpellFormKind.LightningTree);
            AddForbidden(365, ForbiddenArtKind.ChronoStasis,      "【禁咒】时停沙漏·永恒时域","巨型齿轮沙漏穹顶令全域怪物时间静止", "触碰【河畔卷轴碑】解锁",       GrimoireUnlockMode.Shrine,    "shrine_1",13, 2, SpellFormKind.ChronoHourglass);
            AddForbidden(366, ForbiddenArtKind.SeraphJudgment,    "【禁咒】炽天审判·圣翼焚天","10m 炽天光翼 + 苍穹太阳审判光柱",    "击败【焰煌】领主解锁",         GrimoireUnlockMode.BossKill,  "焰煌",   14,  4, SpellFormKind.SeraphWings);
            AddForbidden(367, ForbiddenArtKind.DragonApocalypse,  "【禁咒】红莲业火·三龙灭世","3 条 18K 炎龙盘旋升腾 + 12m 熔岩风暴","击败【暴电熊】领主解锁",       GrimoireUnlockMode.BossKill,  "暴电熊",  4,  9, SpellFormKind.Dragon);
            AddForbidden(368, ForbiddenArtKind.LeviathanTsunami,  "【禁咒】深海怒涛·利维坦潮","360° 怒涛浪墙 + 深海巨妖触须狂潮",   "击败【佩克龙】领主解锁",       GrimoireUnlockMode.BossKill,  "佩克龙",  2, 10, SpellFormKind.KrakenTentacles);
            AddForbidden(369, ForbiddenArtKind.WorldTreeGenesis,  "【禁咒】森罗万象·树界降诞","巨型圣莲 + 樱吹雪华盖 + 翠竹枪林",   "击败【森猛犸】领主解锁",       GrimoireUnlockMode.BossKill,  "森猛犸",  3, 15, SpellFormKind.SakuraCanopy);
            AddForbidden(370, ForbiddenArtKind.GalacticRailgun,   "【禁咒】虚空星门·银河星炮","8m 巴洛克星门 + 漩涡星系 + 戴森星核","击败【唤冬兽】领主解锁",       GrimoireUnlockMode.BossKill,  "唤冬兽",  5, 16, SpellFormKind.DimensionalGate);
            AddForbidden(371, ForbiddenArtKind.SanctuaryBellDoom, "【禁咒】镇魂钟鸣·万象归元","巨型圣钟三响 18m 破甲音波 + 圣殿降临","击败【阿努比斯】领主解锁",     GrimoireUnlockMode.BossKill,  "阿努比斯",14, 5, SpellFormKind.SanctuaryBell);

            return list.ToArray();
        }

        public static GrimoireSpellDef Get(int id)
        {
            var arr = All;
            return (id >= 0 && id < arr.Length) ? arr[id] : null;
        }
    }

    /// <summary>
    /// 玩家魔典持久化解锁进度管理器（单机/VR 运行时全局单例 + 支持测试模式非持久化构造）。
    /// </summary>
    public sealed class GrimoireProgression
    {
        public static GrimoireProgression Active { get; private set; }
        public static event Action<GrimoireSpellDef> OnSpellUnlocked;
        public static event Action OnChanged;

        readonly string saveKey;
        readonly bool persist;
        readonly HashSet<int> unlocked = new HashSet<int>();
        GrimoireSaveData data;

        public int UnlockedCount => unlocked.Count;
        public int TotalCount => GrimoireRegistry.All.Length;
        public int EquippedId => data.equippedId;
        public int FusedPrimaryId => data.fusedPrimaryId;
        public int FusedSecondaryId => data.fusedSecondaryId;
        public int TotalCasts => data.totalCasts;
        public int TotalMobKills => data.totalMobKills;

        public GrimoireProgression(bool persistent = true, string key = null, bool makeActive = false)
        {
            persist = persistent;
            saveKey = key ?? "wand.grimoire.v2";
            if (persist && PlayerPrefs.HasKey(saveKey))
            {
                try { data = JsonUtility.FromJson<GrimoireSaveData>(PlayerPrefs.GetString(saveKey)); }
                catch (ArgumentException) { }
            }
            if (data == null) data = new GrimoireSaveData();
            if (data.unlockedIds == null) data.unlockedIds = new List<int>();
            foreach (int id in data.unlockedIds) unlocked.Add(id);

            // Always ensure Chapter 1 Starter spells (0..5) are unlocked
            foreach (var s in GrimoireRegistry.All)
                if (s.unlockMode == GrimoireUnlockMode.Starter) unlocked.Add(s.id);
            SyncList();
            if (makeActive) Active = this;
        }

        void SyncList()
        {
            data.unlockedIds.Clear();
            foreach (int id in unlocked) data.unlockedIds.Add(id);
            data.unlockedIds.Sort();
        }

        void Save()
        {
            SyncList();
            if (persist)
            {
                PlayerPrefs.SetString(saveKey, JsonUtility.ToJson(data));
                PlayerPrefs.Save();
            }
            OnChanged?.Invoke();
        }

        public bool IsUnlocked(int id) => unlocked.Contains(id);

        public bool Unlock(int id, List<GrimoireSpellDef> newlyUnlocked = null)
        {
            var def = GrimoireRegistry.Get(id);
            if (def == null || unlocked.Contains(id)) return false;
            unlocked.Add(id);
            newlyUnlocked?.Add(def);
            OnSpellUnlocked?.Invoke(def);
            CheckMasteryUnlocks(newlyUnlocked);
            Save();
            return true;
        }

        void CheckMasteryUnlocks(List<GrimoireSpellDef> newlyUnlocked)
        {
            bool changed;
            do
            {
                changed = false;
                foreach (var s in GrimoireRegistry.All)
                {
                    if (s.unlockMode != GrimoireUnlockMode.Mastery || unlocked.Contains(s.id)) continue;
                    if (int.TryParse(s.unlockParam, out int req) && unlocked.Count >= req)
                    {
                        unlocked.Add(s.id);
                        newlyUnlocked?.Add(s);
                        OnSpellUnlocked?.Invoke(s);
                        changed = true;
                    }
                }
            } while (changed);
        }

        public void Equip(int id)
        {
            if (id < 0)
            {
                data.equippedId = -1;
                data.fusedPrimaryId = -1;
                data.fusedSecondaryId = -1;
                Save();
                return;
            }
            if (!IsUnlocked(id)) return;
            data.equippedId = id;
            data.fusedPrimaryId = -1;
            data.fusedSecondaryId = -1;
            Save();
        }

        public bool ForgeFusion(int primaryId, int secondaryId)
        {
            if (!IsUnlocked(primaryId) || !IsUnlocked(secondaryId) || primaryId == secondaryId) return false;
            data.fusedPrimaryId = primaryId;
            data.fusedSecondaryId = secondaryId;
            data.equippedId = -1;
            Save();
            return true;
        }

        public bool TryGetEquippedForbiddenArt(out ForbiddenArtKind art, out string artName)
        {
            if (data.equippedId >= 0)
            {
                var eq = GrimoireRegistry.Get(data.equippedId);
                if (eq != null && IsUnlocked(eq.id) && eq.forbiddenArt != ForbiddenArtKind.None)
                {
                    art = eq.forbiddenArt;
                    artName = eq.name;
                    return true;
                }
            }
            art = ForbiddenArtKind.None;
            artName = "";
            return false;
        }

        public bool TryGetActiveSpec(out SpellVfxSpec spec, out SpellMix mix, out float dmgMult)
        {
            if (data.fusedPrimaryId >= 0 && data.fusedSecondaryId >= 0)
            {
                var a = GrimoireRegistry.Get(data.fusedPrimaryId);
                var b = GrimoireRegistry.Get(data.fusedSecondaryId);
                if (a != null && b != null)
                {
                    spec = SpellVfxCatalog.Combine(a.ToVfxSpec(), b.ToVfxSpec());
                    spec.name = $"{a.name}×{b.name}";
                    mix = a.ToSpellMix();
                    mix.power = 3;
                    dmgMult = Mathf.Max(a.damageMultiplier, b.damageMultiplier) * 1.15f;
                    return true;
                }
            }
            if (data.equippedId >= 0)
            {
                var eq = GrimoireRegistry.Get(data.equippedId);
                if (eq != null && IsUnlocked(eq.id))
                {
                    spec = eq.ToVfxSpec();
                    mix = eq.ToSpellMix();
                    dmgMult = eq.damageMultiplier;
                    return true;
                }
            }
            spec = default; mix = default; dmgMult = 1f;
            return false;
        }

        public List<GrimoireSpellDef> OnSpellCast(SpellMix spell, int waterCount, int fireCount)
        {
            var added = new List<GrimoireSpellDef>();
            data.totalCasts++;
            foreach (var s in GrimoireRegistry.All)
            {
                if (unlocked.Contains(s.id)) continue;
                if (s.unlockMode == GrimoireUnlockMode.RuneMix && s.mixKind == spell.kind)
                    Unlock(s.id, added);
                else if (s.unlockMode == GrimoireUnlockMode.CastCount)
                {
                    if (s.unlockParam == "water2" && waterCount >= 2) Unlock(s.id, added);
                    else if (s.unlockParam == "fire3" && fireCount >= 3) Unlock(s.id, added);
                    else if (int.TryParse(s.unlockParam, out int req) && data.totalCasts >= req) Unlock(s.id, added);
                }
            }
            Save();
            return added;
        }

        public List<GrimoireSpellDef> OnShrineDiscovered(string shrineId)
        {
            var added = new List<GrimoireSpellDef>();
            foreach (var s in GrimoireRegistry.All)
                if (s.unlockMode == GrimoireUnlockMode.Shrine && s.unlockParam == shrineId)
                    Unlock(s.id, added);
            return added;
        }

        public List<GrimoireSpellDef> OnPalDefeated(string speciesName, bool isBoss)
        {
            var added = new List<GrimoireSpellDef>();
            data.totalMobKills++;
            foreach (var s in GrimoireRegistry.All)
            {
                if (unlocked.Contains(s.id)) continue;
                if (s.unlockMode == GrimoireUnlockMode.MobKills && int.TryParse(s.unlockParam, out int req) && data.totalMobKills >= req)
                    Unlock(s.id, added);
                else if (isBoss && s.unlockMode == GrimoireUnlockMode.BossKill && !string.IsNullOrEmpty(speciesName) && speciesName.Contains(s.unlockParam))
                    Unlock(s.id, added);
            }
            Save();
            return added;
        }
    }
}
