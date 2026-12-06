using System;
using System.Collections.Generic;
using UnityEngine;

namespace QuestSealDojo
{
    /// <summary>20 种基于 Blender 高精雕塑网格 + 1024px 黄金星界曼陀罗的反同质化可自由组合 3D 法术原型。</summary>
    public enum SpellFormKind
    {
        Dragon = 0,          // 18K 中国神龙雕塑 + 实体熔核 + 丝绸灵气壳
        Pillar = 1,          // 4 层丝绸螺旋元素柱 + 1024px 星界法阵
        MeteorRain = 2,      // 高空曼陀罗裂隙门 + 晶簇陨星雨
        AegisDome = 3,       // 苍穹星盾 + 三重旋转 1024px 曼陀罗结界
        SwordArray = 4,      // 万剑归宗：9 柄高精雕塑符文长剑悬空剑阵
        Singularity = 5,     // 星渊奇点黑洞 + 丝绸相对论星云吸积盘
        SeraphWings = 6,     // 炽天光翼：54 羽双层雕塑光翼 + 圣轮
        LotusBloom = 7,      // 圣域晶华莲：24 瓣植物学雕塑圣莲 + 升腾灵柱
        ChronoHourglass = 8, // 时之沙漏：巴洛克黄铜星界沙漏 + 齿轮星环
        CosmicOrrery = 9,    // 星穹天球仪：多层天体浑仪 + 环绕行星
        CrystalEruption = 10,// 裂地晶簇刺阵：11 柱多面体晶簇破土
        CrescentBlade = 11,  // 裂空双月斩：丝绸等离子双月牙弧光
        // --- 新增 8 套 Blender 独立雕塑英雄网格 ---
        SkyHalberd = 12,     // 裂空天戟阵：双刃星纹战戟凌空齐射
        ThunderCrown = 13,   // 雷霆神冠：8 塔锯齿闪电王冠与折线雷弧
        DimensionalGate = 14,// 虚空星门：巴洛克拱门裂隙与星云漩涡门
        RunicChainCage = 15, // 禁锢咒链笼：6 柱符文方碑与交错能量锁链
        PhoenixCrest = 16,   // 焚天凤羽冠：流线火凤翼羽与尾焰雕塑
        SanctuaryBell = 17,  // 镇魂圣钟：浮雕古钟与扩散金色音波震荡环
        AstralComet = 18,    // 星陨彗核：多面体陨星核与三重陀螺星轨
        VortexRibbon = 19,   // 飓风螺旋缎带：3 股绞合流体风刃缎带柱
        // --- 新增 28 套独立程序化 3D 建筑/兵器/生物/星象雕塑（共 48 套独立 3D 几何原型！） ---
        ToriiGate = 20, PagodaSpire = 21, EgyptianPyramid = 22, ClockworkGear = 23,
        MerkabaStar = 24, TorusKnotPortal = 25, DoubleHelixDNA = 26, TsunamiCrest = 27,
        LightningTree = 28, SnowflakeFractal = 29, SakuraCanopy = 30, TridentArray = 31,
        WarhammerSlam = 32, ScytheCross = 33, ChakramHalo = 34, FloatingThrone = 35,
        CompassRose = 36, PrismMirrorArray = 37, BambooSpearForest = 38, KrakenTentacles = 39,
        AntlerCrown = 40, WolfFangJaws = 41, PeacockFan = 42, LanternSanctuary = 43,
        DysonSphere = 44, GalaxySpiral = 45, CathedralArchRing = 46, AnchorChainDrop = 47
    }

    /// <summary>6 种飞行/展开运动修饰器。</summary>
    public enum SpellTrajectory
    {
        Direct = 0,
        TwinHelix = 1,
        OrbitalSwarm = 2,
        SplitFan = 3,
        AscendingSpiral = 4,
        GroundSurge = 5
    }

    /// <summary>8 种特效间连锁叠加修饰器（支持任意形态二段连锁组合）。</summary>
    public enum SpellChainMod
    {
        Pure = 0,
        MandalaSeal = 1,
        DoubleMandala = 2,
        ChainPillar = 3,
        ChainLotus = 4,
        ChainMeteor = 5,
        ChainSwordArray = 6,
        ChainCrystal = 7
    }

    /// <summary>
    /// 16 主元素 × 16 副元素 × 20 雕塑形态 × 6 轨道 × 8 连锁 = 245,760 种基础组合（叠加 8 种空间阵型 × 8 种法阵拓扑，彻底杜绝同质化！）。
    /// </summary>
    [Serializable]
    public struct SpellVfxSpec
    {
        [NonSerialized] public bool practiceElement;
        public int fieldMagic;
        public int id;
        public string name;
        public int primaryElement;   // 1..16
        public int secondaryElement; // 1..16
        public int primaryForm;      // 0..19 (20 种独立雕塑形态)
        public int trajectory;       // 0..5
        public int chainMod;         // 0..7
        public int secondaryForm;    // -1 或 0..19
        public int formation;        // 0..7 (8 种空间阵型排布：单碑/双子/三芒/四象/五芒/六环/八芒/螺旋升阶)
        public int sealTopology;     // 0..7 (8 种法阵拓扑结构：平阵/双倾陀螺/竖门/三轴浑仪/丝带柱/六晶坛/卫星月/雷冠月刃)
        public float scale;
        public float flowSpeed;
    }

    [Serializable]
    public sealed class SpellVfxCatalogData
    {
        public string worldview;
        public int totalCombinatorialSpace;
        public int exportedPresetCount;
        public List<SpellVfxSpec> presets = new List<SpellVfxSpec>();
    }

    /// <summary>
    /// 《星陨奇幻魔典》反同质化万咒特效图鉴（245,760+ 组合空间 + 8,192 命名预设 + 8 空间阵型 × 8 法阵拓扑 × 16 元素粒子物理）。
    /// </summary>
    public static class SpellVfxCatalog
    {
        public const int ElementCount = 16;
        public const int FormCount = 48;
        public const int TrajectoryCount = 6;
        public const int ChainCount = 8;
        public const int FormationCount = 8;
        public const int SealTopologyCount = 8;
        public const int TotalSpace = ElementCount * ElementCount * FormCount * TrajectoryCount * ChainCount; // 589,824
        public const int ExportedCount = 8192;

        public static readonly string[] ElementNames =
        {
            "", "岩金", "沧海", "翠岚", "炽炎", "星穹",
            "泥沼", "狂沙", "陨火", "熔岩", "极霜", "焰风",
            "圣雷", "时砂", "日蚀", "蜃影", "幽渊"
        };

        public static readonly Color[] ElementColors =
        {
            Color.white,
            new Color(0.86f, 0.65f, 0.26f), // 1 岩金
            new Color(0.10f, 0.64f, 1.00f), // 2 沧海
            new Color(0.20f, 0.90f, 0.64f), // 3 翠岚
            new Color(1.00f, 0.28f, 0.05f), // 4 炽炎
            new Color(0.68f, 0.36f, 1.00f), // 5 星穹
            new Color(0.46f, 0.62f, 0.22f), // 6 泥沼
            new Color(0.95f, 0.74f, 0.28f), // 7 狂沙
            new Color(1.00f, 0.48f, 0.12f), // 8 陨火
            new Color(0.98f, 0.16f, 0.04f), // 9 熔岩
            new Color(0.32f, 0.92f, 1.00f), // 10 极霜
            new Color(1.00f, 0.38f, 0.48f), // 11 焰风
            new Color(0.62f, 0.88f, 1.00f), // 12 圣雷
            new Color(1.00f, 0.82f, 0.34f), // 13 时砂
            new Color(0.95f, 0.56f, 0.08f), // 14 日蚀
            new Color(0.96f, 0.58f, 0.78f), // 15 蜃影
            new Color(0.46f, 0.22f, 0.94f)  // 16 幽渊
        };

        public static readonly string[] FormNames =
        {
            "神龙", "螺旋柱", "陨星雨", "苍穹盾", "万剑阵", "奇点黑洞",
            "炽天翼", "晶华莲", "时之漏", "天球仪", "晶簇刺", "裂空刃",
            "裂空天戟", "雷霆神冠", "虚空星门", "咒链囚笼", "焚天凤羽", "镇魂圣钟", "星陨彗核", "飓风缎带",
            "鸟居结界", "五重宝塔", "浮空金字塔", "齿轮钟轮", "梅尔卡巴星", "三叶纽结", "双螺旋柱", "怒涛海啸",
            "分形雷树", "六角雪晶", "樱吹雪盖", "海神三叉戟", "泰坦雷锤", "冥界双镰", "圣轮飞刃", "星界王座",
            "星象罗盘", "八面棱镜", "翠竹枪林", "深海触须", "森灵鹿角", "苍狼巨颌", "孔雀翎扇", "千灯祈愿",
            "戴森星核", "漩涡星系", "哥特圣殿", "深渊巨锚"
        };

        public static readonly string[] FormationNames =
        {
            "独尊", "双子", "三芒", "四象", "五芒", "六环", "八荒", "升旋"
        };

        public static readonly string[] TrajectoryNames =
        {
            "直袭", "双旋", "环绕", "扇裂", "升龙", "裂地"
        };

        public static readonly string[] ChainNames =
        {
            "", "·星阵", "·双阵", "+螺旋柱", "+晶华莲", "+陨星雨", "+万剑阵", "+晶簇刺"
        };

        static SpellVfxCatalogData cached;

        public static Color ElementColor(int element) => ElementColors[Mathf.Clamp(element, 1, ElementCount)];

        public static string BuildName(int primaryEl, int secondaryEl, int form, int traj, int chain, int secForm)
        {
            string e1 = ElementNames[Mathf.Clamp(primaryEl, 1, ElementCount)];
            string e2 = ElementNames[Mathf.Clamp(secondaryEl, 1, ElementCount)];
            string fn = FormNames[Mathf.Clamp(form, 0, FormCount - 1)];
            string tn = TrajectoryNames[Mathf.Clamp(traj, 0, TrajectoryCount - 1)];
            string cn = secForm >= 0 && secForm != form
                ? "+" + FormNames[Mathf.Clamp(secForm, 0, FormCount - 1)]
                : ChainNames[Mathf.Clamp(chain, 0, ChainCount - 1)];
            return primaryEl == secondaryEl ? $"{e1}·{tn}{fn}{cn}" : $"{e1}{e2}·{tn}{fn}{cn}";
        }

        public static SpellVfxSpec Decode(int index)
        {
            int raw = ((index % TotalSpace) + TotalSpace) % TotalSpace;
            int idx = raw;
            int chain = idx % ChainCount; idx /= ChainCount;
            int traj = idx % TrajectoryCount; idx /= TrajectoryCount;
            int form = idx % FormCount; idx /= FormCount;
            int e2 = (idx % ElementCount) + 1; idx /= ElementCount;
            int e1 = (idx % ElementCount) + 1;

            int secForm = -1;
            if (chain == (int)SpellChainMod.ChainPillar) secForm = (int)SpellFormKind.Pillar;
            else if (chain == (int)SpellChainMod.ChainLotus) secForm = (int)SpellFormKind.LotusBloom;
            else if (chain == (int)SpellChainMod.ChainMeteor) secForm = (int)SpellFormKind.MeteorRain;
            else if (chain == (int)SpellChainMod.ChainSwordArray) secForm = (int)SpellFormKind.SwordArray;
            else if (chain == (int)SpellChainMod.ChainCrystal) secForm = (int)SpellFormKind.CrystalEruption;
            if (secForm >= 0 && (raw & 1) == 1) secForm = (secForm + (e1 % 8) + 8) % FormCount;

            int formation = Mathf.Abs(raw * 31 + e1 * 7 + form * 3) % FormationCount;
            int sealTopo = Mathf.Abs(raw * 17 + e2 * 11 + traj * 5) % SealTopologyCount;

            return new SpellVfxSpec
            {
                id = raw,
                primaryElement = e1,
                secondaryElement = e2,
                primaryForm = form,
                trajectory = traj,
                chainMod = chain,
                secondaryForm = secForm,
                formation = formation,
                sealTopology = sealTopo,
                scale = 0.88f + 0.08f * (traj % 3),
                flowSpeed = 1.12f + 0.18f * ((e1 + e2) % 4),
                name = BuildName(e1, e2, form, traj, chain, secForm)
            };
        }

        public static SpellVfxSpec Combine(SpellVfxSpec a, SpellVfxSpec b)
        {
            int chain = a.chainMod == 0 ? (int)SpellChainMod.MandalaSeal : a.chainMod;
            int hash = Mathf.Abs((a.id * 73856093) ^ (b.id * 19349663));
            return new SpellVfxSpec
            {
                id = hash % TotalSpace,
                primaryElement = a.primaryElement,
                secondaryElement = b.primaryElement != a.primaryElement ? b.primaryElement : b.secondaryElement,
                primaryForm = a.primaryForm,
                secondaryForm = b.primaryForm,
                trajectory = (a.trajectory + b.trajectory) % TrajectoryCount,
                chainMod = chain,
                formation = (a.formation + b.formation + 1) % FormationCount,
                sealTopology = (a.sealTopology + b.sealTopology + 2) % SealTopologyCount,
                scale = Mathf.Clamp((a.scale + b.scale) * 0.56f, 0.85f, 1.38f),
                flowSpeed = Mathf.Clamp((a.flowSpeed + b.flowSpeed) * 0.55f, 1.0f, 2.2f),
                name = BuildName(a.primaryElement, b.primaryElement, a.primaryForm, a.trajectory, chain, b.primaryForm)
            };
        }

        public static SpellVfxSpec FromMix(SpellMix mix)
        {
            int e1 = Mathf.Clamp(mix.kind, 1, 11);
            int w = mix.weave & 255;
            int e2 = SecondaryForKind(e1, w);
            int form;
            if (mix.form == SpellForms.Dragon) form = (int)SpellFormKind.Dragon;
            else if (mix.form == SpellForms.Pillar) form = (int)SpellFormKind.Pillar;
            else form = (w % (FormCount - 2)) + 2; // Maps across ALL 18 extra sculpted 3D forms!

            int traj = (w >> 3) % TrajectoryCount;
            int chain = mix.power >= 3
                ? 3 + ((w >> 4) % 5)
                : (mix.power == 2 ? 1 + ((w >> 5) % 2) : (w >> 6) % 2);

            int secForm = -1;
            if (chain == (int)SpellChainMod.ChainPillar) secForm = (int)SpellFormKind.Pillar;
            else if (chain == (int)SpellChainMod.ChainLotus) secForm = (int)SpellFormKind.LotusBloom;
            else if (chain == (int)SpellChainMod.ChainMeteor) secForm = (int)SpellFormKind.MeteorRain;
            else if (chain == (int)SpellChainMod.ChainSwordArray) secForm = (int)SpellFormKind.SwordArray;
            else if (chain == (int)SpellChainMod.ChainCrystal) secForm = (int)SpellFormKind.CrystalEruption;
            if (secForm == form) secForm = (form + 7) % FormCount;

            return new SpellVfxSpec
            {
                id = (e1 * 1024 + w * 3) % TotalSpace,
                primaryElement = e1,
                secondaryElement = e2,
                primaryForm = form,
                trajectory = traj,
                chainMod = chain,
                secondaryForm = secForm,
                formation = (w + e1 * 3) % FormationCount,
                sealTopology = ((w >> 2) + e2 * 5) % SealTopologyCount,
                scale = 0.80f + 0.14f * Mathf.Clamp(mix.power, 1, 3),
                flowSpeed = 1.18f + 0.22f * Mathf.Clamp(mix.power, 1, 3),
                name = BuildName(e1, e2, form, traj, chain, secForm)
            };
        }

        static int SecondaryForKind(int kind, int weave)
        {
            switch (kind)
            {
                case 1: return 13;
                case 2: return 10;
                case 3: return 12;
                case 4: return 14;
                case 5: return 16;
                case 6: return 2;
                case 7: return 13;
                case 8: return 14;
                case 9: return 8;
                case 10: return 12;
                case 11: return 15;
                default: return 1 + ((kind + (weave % 15)) % ElementCount);
            }
        }

        public static SpellVfxCatalogData GeneratePresets(int count = ExportedCount)
        {
            var data = new SpellVfxCatalogData
            {
                worldview = "奇幻王国 · 星陨帕鲁万咒魔典 (20 Sculpted Forms × 8 Formations × 8 Seals × 16 Elements)",
                totalCombinatorialSpace = TotalSpace,
                exportedPresetCount = count,
                presets = new List<SpellVfxSpec>(count)
            };
            // Coprime stride (gcd(73, 589824) == 1, 73*8192=598016) uniformly spans ALL 16x16 elements, 48 forms, 8 formations, 8 seals!
            const int stride = 73;
            cached = null;
            for (int i = 0; i < count; i++)
            {
                var spec = Decode((i * stride) % TotalSpace);
                spec.id = i + 1;
                data.presets.Add(spec);
            }
            return data;
        }

        public static SpellVfxCatalogData LoadCatalog()
        {
            if (cached != null && cached.presets != null && cached.presets.Count > 0) return cached;
            var ta = Resources.Load<TextAsset>("SpellVfxCatalog");
            if (ta != null && !string.IsNullOrEmpty(ta.text))
            {
                try { cached = JsonUtility.FromJson<SpellVfxCatalogData>(ta.text); }
                catch (ArgumentException) { cached = null; }
            }
            if (cached == null || cached.presets == null || cached.presets.Count == 0)
                cached = GeneratePresets(ExportedCount);
            return cached;
        }
    }
}
