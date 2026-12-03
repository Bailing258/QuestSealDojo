using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace QuestSealDojo
{
    public enum ForbiddenArtKind
    {
        None = 0,
        BlackHole = 1,         // 黑洞 · 终焉奇点坍缩（真实引力井牵引全场帕鲁 + 终焉超新星引爆！）
        SkyMeteor = 2,         // 天碍震星 · 灭世陨星降临（18m 高空裂隙巨陨坠地 + 16m 熔岩震波！）
        SwordDomain = 3,       // 万剑天罚 · 剑域降临（24 柄巨剑凌空齐射暴雨贯地！）
        AbsoluteZero = 4,      // 永冬绝域 · 绝对零度冰封（18 柱巨型冰川尖塔连环破土 + 全域冰缓！）
        CelestialThunder = 5,  // 九霄神雷 · 紫微天劫（高空雷冠持续劈下 10 道分形灭世天雷！）
        ChronoStasis = 6,      // 时停沙漏 · 永恒时域（巨型齿轮沙漏穹顶令全域怪物近乎静止 + 时停结算暴击！）
        SeraphJudgment = 7,    // 炽天审判 · 圣翼焚天（10m 炽天光翼 + 苍穹太阳审判光柱！）
        DragonApocalypse = 8,  // 红莲业火 · 三龙灭世阵（3 条 18K 炎龙盘旋升腾 + 12m 熔岩风暴！）
        LeviathanTsunami = 9,  // 深海怒涛 · 利维坦海啸（360° 怒涛浪墙 + 8 条深海触须狂潮！）
        WorldTreeGenesis = 10, // 森罗万象 · 圣莲树界降诞（巨型圣莲 + 樱吹雪 + 翠竹枪林！）
        GalacticRailgun = 11,  // 虚空星门 · 银河星炮（8m 巴洛克星门 + 漩涡星系 + 戴森星核轰击！）
        SanctuaryBellDoom = 12 // 镇魂钟鸣 · 万象归元灭劫（巨型古钟三响 18m 破甲音波 + 终焉连锁！）
    }

    /// <summary>
    /// 十二太古禁咒多阶段实景灾厄引擎：
    /// 每个禁咒持续 6.5s~8s，具备高空蓄势、物理引力牵引/陨石坠落/剑雨齐射/时停定身、连续范围伤害与终焉大爆发！
    /// 同步支持编辑态静帧展示（SpawnShowcase）用于 1080p 渲染验收。
    /// </summary>
    public sealed class ForbiddenArtRunner : MonoBehaviour
    {
        struct MovingPart
        {
            public Transform tr;
            public MeshRenderer mr;
            public MaterialPropertyBlock mpb;
            public Vector3 startPos, endPos, spinAxis;
            public Quaternion startRotation;
            public float spinSpeed, delay, moveDur, alphaBase;
            public bool struck;
        }

        readonly List<MovingPart> parts = new List<MovingPart>(48);
        ForbiddenArtKind art;
        bool showcase;
        SpellFlow currents;
        AccretionDisc disk;
        float age, duration, tickTimer;
        int waveCount;
        bool finaleDone;
        Light domainLight;
        float baseLightInt;
        SealEffects fx;
        Font uiFont;

        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int Tint2Id = Shader.PropertyToID("_Tint2");
        static readonly int HotId = Shader.PropertyToID("_Hot");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int StyleId = Shader.PropertyToID("_Style");
        static readonly int FlowSpeedId = Shader.PropertyToID("_FlowSpeed");

        public static ForbiddenArtRunner Cast(ForbiddenArtKind kind, Vector3 targetPoint, Vector3 forward, SealEffects effects, Font font)
        {
            var go = new GameObject("ForbiddenArt_" + kind);
            Vector3 flatFwd = Vector3.ProjectOnPlane(forward, Vector3.up);
            if (flatFwd.sqrMagnitude < 0.001f) flatFwd = Vector3.forward;
            go.transform.SetPositionAndRotation(targetPoint, Quaternion.LookRotation(flatFwd.normalized, Vector3.up));
            var r = go.AddComponent<ForbiddenArtRunner>();
            r.Init(kind, false, effects, font);
            ArcaneAudioHaptics.PlayForbiddenRoar(targetPoint, kind);
            return r;
        }

        public static ForbiddenArtRunner SpawnShowcase(Transform host, ForbiddenArtKind kind, Vector3 worldPos, Quaternion rot, float scale = 1f)
        {
            var go = new GameObject("ShowcaseForbidden_" + kind) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(host, false);
            go.transform.SetPositionAndRotation(worldPos, rot);
            go.transform.localScale = Vector3.one * scale;
            var r = go.AddComponent<ForbiddenArtRunner>();
            r.Init(kind, true, null, null);
            return r;
        }

        MeshRenderer AddPart(string name, Mesh mesh, bool solid, float style, Color c1, Color c2, float alpha,
            Vector3 startPos, Vector3 endPos, Quaternion rot, Vector3 scale, Vector3 spinAxis, float spinSpeed,
            float delay = 0f, float moveDur = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = showcase ? Vector3.Lerp(startPos, endPos, moveDur > 0 ? 0.55f : 0f) : startPos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = solid ? SpellForms.DragonMaterial(null) : SpellForms.Material(null);
            SpellForms.SetupRenderer(mr);

            var mpb = new MaterialPropertyBlock();
            mpb.SetColor(TintId, c1);
            mpb.SetColor(Tint2Id, c2);
            mpb.SetColor(HotId, Color.Lerp(Color.Lerp(c1, c2, 0.5f), Color.white, 0.65f) * 1.45f);
            mpb.SetFloat(StyleId, style);
            mpb.SetFloat(FlowSpeedId, 1.85f);
            mpb.SetFloat(AlphaId, alpha);
            mr.SetPropertyBlock(mpb);

            parts.Add(new MovingPart
            {
                tr = go.transform, mr = mr, mpb = mpb,
                startPos = startPos, endPos = endPos, startRotation=rot, spinAxis = spinAxis, spinSpeed = spinSpeed,
                delay = delay, moveDur = moveDur, alphaBase = alpha
            });
            return mr;
        }

        static Mesh SphereMesh()
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var m = tmp.GetComponent<MeshFilter>().sharedMesh;
            SpellForms.DestroyObject(tmp);
            return m;
        }

        void Init(ForbiddenArtKind kind, bool isShowcase, SealEffects effects, Font font)
        {
            art = kind;
            showcase = isShowcase;
            fx = effects;
            uiFont = font;
            duration = 6.8f;

            Color lightCol = new Color(0.65f, 0.35f, 1.0f);
            switch (kind)
            {
                case ForbiddenArtKind.BlackHole: // 【黑洞 · 终焉奇点坍缩】
                {
                    Color violet = new Color(.53f,.25f,.78f);
                    Color gold = new Color(1f,.66f,.28f);
                    lightCol = gold;
                    AccretionDisc.Create(transform);
                    break;
                }
                case ForbiddenArtKind.SkyMeteor: // 【天碍震星 · 灭世陨星降临】
                {
                    Color lava = new Color(1.0f, 0.22f, 0.04f);
                    Color gold = new Color(1.0f, 0.76f, 0.18f);
                    lightCol = lava;
                    AddPart("SkyRiftMandala", CompositeSpellVfx.DiscMesh(), false, 2f, gold, lava, 0.56f, new Vector3(0, 15.5f, 0), new Vector3(0, 15.5f, 0), Quaternion.Euler(10f, 0, 0), Vector3.one * 7.6f, Vector3.up, 42f);
                    AddPart("SkyRiftNebula", CompositeSpellVfx.DiscMesh(), false, 4f, lava, gold, 0.72f, new Vector3(0, 15.2f, 0), new Vector3(0, 15.2f, 0), Quaternion.Euler(10f, 0, 0), Vector3.one * 6.4f, Vector3.up, -88f);
                    // Colossal 5.5m Descending Cataclysm Meteor!
                    AddPart("CataclysmMeteor", CompositeSpellVfx.AstralCometMesh(), true, 0f, lava, gold, 1f, new Vector3(0, 15.0f, 0), new Vector3(0, 2.2f, 0), Quaternion.Euler(175f, 20f, 12f), Vector3.one * 3.2f, Vector3.up, 125f, 0.15f, 2.4f);
                    AddPart("MeteorFlameShell", CompositeSpellVfx.VortexMesh(), false, 0f, gold, lava, 0.62f, new Vector3(0, 15.0f, 0), new Vector3(0, 2.2f, 0), Quaternion.identity, new Vector3(2.8f, 3.2f, 2.8f), Vector3.up, 210f, 0.15f, 2.4f);
                    AddPart("ImpactTargetSeal", CompositeSpellVfx.DiscMesh(), false, 2f, lava, gold, 0.52f, new Vector3(0, 0.12f, 0), new Vector3(0, 0.12f, 0), Quaternion.identity, Vector3.one * 6.8f, Vector3.up, -48f);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        AddPart("SideMeteor_" + i, CompositeSpellVfx.CrystalSpireMesh(), true, 0f, gold, lava, 1f,
                            new Vector3(Mathf.Cos(a)*4.6f, 15.5f + (i%2)*2f, Mathf.Sin(a)*4.6f), new Vector3(Mathf.Cos(a)*4.6f, 0.5f, Mathf.Sin(a)*4.6f),
                            Quaternion.Euler(168f, i*60f, 0), Vector3.one * 1.15f, Vector3.up, 160f, 0.4f + i*0.35f, 1.4f);
                    }
                    break;
                }
                case ForbiddenArtKind.SwordDomain: // 【万剑天罚 · 剑域降临】
                {
                    Color thunder = new Color(0.55f, 0.88f, 1.0f);
                    Color gold = new Color(1.0f, 0.84f, 0.30f);
                    lightCol = gold;
                    AddPart("SwordSkyMandala", CompositeSpellVfx.DiscMesh(), false, 2f, gold, thunder, 0.54f, new Vector3(0, 9.8f, 0), new Vector3(0, 9.8f, 0), Quaternion.identity, Vector3.one * 7.0f, Vector3.up, 38f);
                    AddPart("SwordGroundMandala", CompositeSpellVfx.DiscMesh(), false, 2f, thunder, gold, 0.48f, new Vector3(0, 0.12f, 0), new Vector3(0, 0.12f, 0), Quaternion.identity, Vector3.one * 6.4f, Vector3.up, -45f);
                    // 18 Giant Heavenly Runic Greatswords raining down in staggered rings!
                    for (int i = 0; i < 18; i++)
                    {
                        float ringR = (i < 6 ? 1.8f : (i < 12 ? 3.8f : 5.8f));
                        float a = (i % 6) * 60f * Mathf.Deg2Rad + (i / 6) * 0.52f;
                        Vector3 top = new Vector3(Mathf.Cos(a)*ringR, 9.5f + (i%3)*1.2f, Mathf.Sin(a)*ringR);
                        Vector3 bot = new Vector3(Mathf.Cos(a)*ringR, 0.9f, Mathf.Sin(a)*ringR);
                        AddPart("HeavenSword_" + i, CompositeSpellVfx.SwordMesh(), true, 0f, i % 2 == 0 ? gold : thunder, Color.white, 1f,
                            top, bot, Quaternion.Euler(180f, -a*Mathf.Rad2Deg, 0), Vector3.one * (i < 6 ? 2.4f : 1.85f), Vector3.up, 0f, i * 0.18f, 0.55f);
                    }
                    break;
                }
                case ForbiddenArtKind.AbsoluteZero: // 【永冬绝域 · 绝对零度冰封】
                {
                    Color frost = new Color(0.28f, 0.92f, 1.0f);
                    Color ice = new Color(0.84f, 0.96f, 1.0f);
                    lightCol = frost;
                    AddPart("SnowCrownSky", SpellSculptureForge.GetSculpture((int)SpellFormKind.SnowflakeFractal), true, 0f, ice, frost, 1f, new Vector3(0, 6.2f, 0), new Vector3(0, 6.2f, 0), Quaternion.Euler(90, 0, 0), Vector3.one * 4.5f, Vector3.forward, 34f);
                    AddPart("FrostDomainSeal", CompositeSpellVfx.DiscMesh(), false, 2f, frost, ice, 0.96f, new Vector3(0, 0.12f, 0), new Vector3(0, 0.12f, 0), Quaternion.identity, Vector3.one * 8.4f, Vector3.up, 28f);
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * 30f * Mathf.Deg2Rad;
                        float r = (i % 2 == 0) ? 2.8f : 5.6f;
                        Vector3 sub = new Vector3(Mathf.Cos(a)*r, -2.5f, Mathf.Sin(a)*r);
                        Vector3 up  = new Vector3(Mathf.Cos(a)*r, 0.1f, Mathf.Sin(a)*r);
                        AddPart("GlacierSpire_" + i, CompositeSpellVfx.CrystalSpireMesh(), true, 0f, frost, ice, 1f,
                            sub, up, Quaternion.Euler(12f, -a*Mathf.Rad2Deg, 0), Vector3.one * (i%2==0 ? 2.4f : 1.8f), Vector3.up, 0f, i * 0.12f, 0.65f);
                    }
                    break;
                }
                case ForbiddenArtKind.CelestialThunder: // 【九霄神雷 · 紫微天劫】
                {
                    Color bolt = new Color(0.55f, 0.85f, 1.0f);
                    Color viol = new Color(0.68f, 0.35f, 1.0f);
                    lightCol = bolt;
                    AddPart("ThunderStormCrown", CompositeSpellVfx.ThunderCrownMesh(), true, 0f, bolt, viol, 1f, new Vector3(0, 7.5f, 0), new Vector3(0, 7.5f, 0), Quaternion.identity, Vector3.one * 4.4f, Vector3.up, 62f);
                    AddPart("ThunderGroundSeal", CompositeSpellVfx.DiscMesh(), false, 2f, bolt, viol, 0.94f, new Vector3(0, 0.12f, 0), new Vector3(0, 0.12f, 0), Quaternion.identity, Vector3.one * 7.8f, Vector3.up, -80f);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        Vector3 p = new Vector3(Mathf.Cos(a)*3.6f, 0.1f, Mathf.Sin(a)*3.6f);
                        AddPart("TribulationBolt_" + i, SpellSculptureForge.GetSculpture((int)SpellFormKind.LightningTree), true, 3f, bolt, Color.white, 1f,
                            p + Vector3.up * 4f, p, Quaternion.Euler(0, i*60f, 0), new Vector3(1.8f, 3.6f, 1.8f), Vector3.up, 180f, i * 0.45f, 0.3f);
                    }
                    break;
                }
                case ForbiddenArtKind.ChronoStasis: // 【时停沙漏 · 永恒时域】
                {
                    Color chrono = new Color(1.0f, 0.82f, 0.30f);
                    Color aqua = new Color(0.28f, 0.92f, 0.98f);
                    lightCol = chrono;
                    AddPart("ColossalHourglass", CompositeSpellVfx.HourglassMesh(), true, 0f, chrono, aqua, 1f, new Vector3(0, 4.4f, 0), new Vector3(0, 4.4f, 0), Quaternion.Euler(8f, 0, -6f), Vector3.one * 3.4f, Vector3.up, 24f);
                    AddPart("ClockworkHalo", SpellSculptureForge.GetSculpture((int)SpellFormKind.ClockworkGear), true, 0f, chrono, Color.white, 0.95f, new Vector3(0, 4.6f, -1.2f), new Vector3(0, 4.6f, -1.2f), Quaternion.identity, Vector3.one * 4.4f, Vector3.forward, 22f);
                    AddPart("TimeStopDome", CompositeSpellVfx.HexDomeMesh(), false, 5f, chrono, aqua, 0.30f, new Vector3(0, 0.1f, 0), new Vector3(0, 0.1f, 0), Quaternion.identity, Vector3.one * 7.4f, Vector3.up, 10f);
                    AddPart("TimeZodiacFloor", CompositeSpellVfx.DiscMesh(), false, 2f, chrono, aqua, 0.52f, new Vector3(0, 0.12f, 0), new Vector3(0, 0.12f, 0), Quaternion.identity, Vector3.one * 7.4f, Vector3.up, -18f);
                    break;
                }
                case ForbiddenArtKind.SeraphJudgment: // 【炽天审判 · 圣翼焚天】
                {
                    Color sun = new Color(1.0f, 0.72f, 0.16f);
                    Color fire = new Color(1.0f, 0.28f, 0.06f);
                    lightCol = sun;
                    AddPart("ColossalSeraphWings", CompositeSpellVfx.WingsMesh(), true, 0f, sun, fire, 1f, new Vector3(0, 2.2f, 0), new Vector3(0, 2.2f, 0), Quaternion.identity, Vector3.one * 4.4f, Vector3.up, 0f);
                    AddPart("JudgmentSolarBeam", CompositeSpellVfx.VortexMesh(), false, 0f, sun, Color.white, 0.92f, new Vector3(0, 0.1f, 0), new Vector3(0, 0.1f, 0), Quaternion.identity, new Vector3(2.8f, 5.2f, 2.8f), Vector3.up, 190f);
                    AddPart("SeraphHalo", CompositeSpellVfx.DiscMesh(), false, 2f, sun, Color.white, 0.96f, new Vector3(0, 6.2f, -0.6f), new Vector3(0, 6.2f, -0.6f), Quaternion.Euler(90, 0, 0), Vector3.one * 5.2f, Vector3.up, 34f);
                    break;
                }
                case ForbiddenArtKind.DragonApocalypse: // 【红莲业火 · 三龙灭世阵】
                {
                    Color lava = new Color(1.0f, 0.18f, 0.04f);
                    Color gold = new Color(1.0f, 0.74f, 0.20f);
                    lightCol = lava;
                    AddPart("InfernoVortex", CompositeSpellVfx.VortexMesh(), false, 0f, lava, gold, 0.85f, Vector3.zero, Vector3.zero, Quaternion.identity, new Vector3(3.2f, 4.4f, 3.2f), Vector3.up, 165f);
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 120f * Mathf.Deg2Rad;
                        AddPart("ApocDragon_" + i, CompositeSpellVfx.DragonMesh(), true, 0f, i == 0 ? lava : gold, lava, 1f,
                            new Vector3(Mathf.Cos(a)*2.8f, 2.2f + i*1.4f, Mathf.Sin(a)*2.8f),
                            new Vector3(Mathf.Cos(a)*2.8f, 5.2f + i*1.4f, Mathf.Sin(a)*2.8f),
                            Quaternion.Euler(14f, -i*120f + 45f, -8f), Vector3.one * 2.4f, Vector3.up, 42f, 0f, 5.5f);
                    }
                    AddPart("InfernoSeal", CompositeSpellVfx.DiscMesh(), false, 2f, lava, gold, 0.96f, new Vector3(0, 0.12f, 0), new Vector3(0, 0.12f, 0), Quaternion.identity, Vector3.one * 8.0f, Vector3.up, -45f);
                    break;
                }
                case ForbiddenArtKind.LeviathanTsunami: // 【深海怒涛 · 利维坦海啸】
                {
                    Color sea = new Color(0.10f, 0.62f, 1.0f);
                    Color foam = new Color(0.52f, 0.94f, 1.0f);
                    lightCol = sea;
                    AddPart("KrakenMaelstrom", SpellSculptureForge.GetSculpture((int)SpellFormKind.KrakenTentacles), true, 0f, sea, foam, 1f, Vector3.zero, Vector3.zero, Quaternion.identity, Vector3.one * 3.8f, Vector3.up, 52f);
                    for (int i = 0; i < 4; i++)
                        AddPart("TsunamiWall_" + i, SpellSculptureForge.GetSculpture((int)SpellFormKind.TsunamiCrest), false, 1f, sea, foam, 0.82f,
                            Quaternion.Euler(0, i*90f, 0) * new Vector3(0, 0.2f, 4.5f), Quaternion.Euler(0, i*90f, 0) * new Vector3(0, 0.2f, 4.5f),
                            Quaternion.Euler(0, i*90f, 0), Vector3.one * 2.8f, Vector3.up, 0f);
                    AddPart("SeaSeal", CompositeSpellVfx.DiscMesh(), false, 2f, sea, foam, 0.92f, new Vector3(0, 0.12f, 0), new Vector3(0, 0.12f, 0), Quaternion.identity, Vector3.one * 8.4f, Vector3.up, -65f);
                    break;
                }
                case ForbiddenArtKind.WorldTreeGenesis: // 【森罗万象 · 圣莲树界降诞】
                {
                    Color jade = new Color(0.20f, 0.92f, 0.56f);
                    Color rose = new Color(0.98f, 0.62f, 0.82f);
                    lightCol = jade;
                    AddPart("GenesisLotus", CompositeSpellVfx.LotusMesh(), true, 0f, rose, jade, 1f, Vector3.zero, Vector3.zero, Quaternion.identity, Vector3.one * 3.8f, Vector3.up, 18f);
                    AddPart("SakuraCrown", SpellSculptureForge.GetSculpture((int)SpellFormKind.SakuraCanopy), true, 0f, rose, Color.white, 0.96f, new Vector3(0, 2.5f, 0), new Vector3(0, 2.5f, 0), Quaternion.identity, Vector3.one * 3.6f, Vector3.up, -24f);
                    AddPart("BambooRing", SpellSculptureForge.GetSculpture((int)SpellFormKind.BambooSpearForest), true, 0f, jade, rose, 0.94f, new Vector3(0, -2f, 0), Vector3.zero, Quaternion.identity, Vector3.one * 3.8f, Vector3.up, 0f, 0.1f, 0.8f);
                    AddPart("GenesisSeal", CompositeSpellVfx.DiscMesh(), false, 2f, jade, rose, 0.94f, new Vector3(0, 0.12f, 0), new Vector3(0, 0.12f, 0), Quaternion.identity, Vector3.one * 8.2f, Vector3.up, 30f);
                    break;
                }
                case ForbiddenArtKind.GalacticRailgun: // 【虚空星门 · 银河星炮】
                {
                    Color star = new Color(0.58f, 0.34f, 1.0f);
                    Color cyan = new Color(0.24f, 0.92f, 1.0f);
                    lightCol = cyan;
                    AddPart("DimensionalArch", CompositeSpellVfx.DimensionalGateMesh(), true, 0f, star, cyan, 1f, Vector3.zero, Vector3.zero, Quaternion.identity, Vector3.one * 3.8f, Vector3.up, 0f);
                    AddPart("SpiralGalaxyCore", SpellSculptureForge.GetSculpture((int)SpellFormKind.GalaxySpiral), true, 4f, cyan, star, 0.96f, new Vector3(0, 3.8f, 0.2f), new Vector3(0, 3.8f, 0.2f), Quaternion.Euler(90, 0, 0), Vector3.one * 3.8f, Vector3.up, 95f);
                    AddPart("DysonCore", SpellSculptureForge.GetSculpture((int)SpellFormKind.DysonSphere), true, 0f, cyan, Color.white, 1f, new Vector3(0, 3.8f, 1.2f), new Vector3(0, 3.8f, 1.2f), Quaternion.identity, Vector3.one * 2.2f, Vector3.up, -75f);
                    AddPart("GateSeal", CompositeSpellVfx.DiscMesh(), false, 2f, star, cyan, 0.94f, new Vector3(0, 0.12f, 0), new Vector3(0, 0.12f, 0), Quaternion.identity, Vector3.one * 7.8f, Vector3.up, 44f);
                    break;
                }
                default: // SanctuaryBellDoom 【镇魂钟鸣 · 万象归元灭劫】
                {
                    Color gold = new Color(1.0f, 0.84f, 0.26f);
                    Color viol = new Color(0.70f, 0.34f, 1.0f);
                    lightCol = gold;
                    AddPart("DoomBell", CompositeSpellVfx.SanctuaryBellMesh(), true, 0f, gold, viol, 1f, new Vector3(0, 4.2f, 0), new Vector3(0, 4.2f, 0), Quaternion.identity, Vector3.one * 3.8f, Vector3.up, 28f);
                    AddPart("CathedralRing", SpellSculptureForge.GetSculpture((int)SpellFormKind.CathedralArchRing), true, 0f, gold, Color.white, 0.92f, Vector3.zero, Vector3.zero, Quaternion.identity, Vector3.one * 4.2f, Vector3.up, -12f);
                    AddPart("BellSonicA", CompositeSpellVfx.DiscMesh(), false, 2f, gold, viol, 0.96f, new Vector3(0, 0.15f, 0), new Vector3(0, 0.15f, 0), Quaternion.identity, Vector3.one * 8.8f, Vector3.up, 40f);
                    AddPart("BellSonicB", CompositeSpellVfx.DiscMesh(), false, 2f, viol, gold, 0.84f, new Vector3(0, 3.8f, 0), new Vector3(0, 3.8f, 0), Quaternion.identity, Vector3.one * 7.0f, Vector3.up, -52f);
                    break;
                }
            }

            currents=SpellFlow.Create(transform,SpellFlow.Stage.Impact,ElementForArt(kind));
            bool singularity=kind==ForbiddenArtKind.BlackHole;
            currents.transform.localPosition=Vector3.up*(singularity?4.35f:.1f);
            currents.transform.localScale=Vector3.one*(singularity?3.2f:2.35f);
            disk=GetComponentInChildren<AccretionDisc>();
            if(showcase && disk)disk.enabled=false;
            if(showcase)return;
            var lgo = new GameObject("ForbiddenArtLight");
            lgo.transform.SetParent(transform, false);
            lgo.transform.localPosition = new Vector3(0, 4.5f, 0);
            domainLight = lgo.AddComponent<Light>();
            domainLight.type = LightType.Point;
            domainLight.color = lightCol;
            baseLightInt = 9.5f;
            domainLight.intensity = baseLightInt;
            domainLight.range = 24f;
            domainLight.shadows = LightShadows.None;
        }

        public void SampleShowcase(float seconds)
        {
            if(!showcase)return;
            Pose(seconds,1-Mathf.InverseLerp(duration-1,duration,seconds));
            if(disk)disk.Sample(seconds);
        }
        void Pose(float seconds,float fade)
        {
            currents.Sample(Mathf.Repeat(seconds*.68f,1),fade*.88f);
            // Animate all cataclysm meshes
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                if (!p.tr) continue;
                if (Mathf.Abs(p.spinSpeed) > 0.01f) p.tr.localRotation=p.startRotation*Quaternion.AngleAxis(p.spinSpeed*seconds,p.spinAxis);
                if (p.moveDur > 0.001f)
                {
                    float mt = Mathf.Clamp01((seconds - p.delay) / p.moveDur);
                    p.tr.localPosition = Vector3.Lerp(p.startPos, p.endPos, mt * mt);
                    if (!showcase && mt >= 1f && !p.struck)
                    {
                        p.struck = true;
                        parts[i] = p;
                        SpellImpactEffects.Spawn(p.tr.position, Vector3.down, ElementForArt(art), 3, true);
                    }
                }
                if (p.mr && p.mpb != null)
                {
                    p.mpb.SetFloat(AlphaId, p.alphaBase * fade);
                    p.mr.SetPropertyBlock(p.mpb);
                }
            }

        }

        void Update()
        {
            if (showcase) return;
            float dt = Time.deltaTime;
            age += dt;
            float fade = 1f - Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(duration-1.1f,duration,age));

            Pose(age,fade);
            // Continuous real-world physics interaction against ALL Palworld Bosses & Mobs inside the 16m Forbidden Domain!
            if (art == ForbiddenArtKind.BlackHole && age < duration - 1.0f)
                PalEcosystem.ApplyGravityPull(transform.position + Vector3.up * 0.5f, 16.5f, 7.2f, dt);

            tickTimer -= dt;
            if (tickTimer <= 0f && age < duration - 0.8f)
            {
                tickTimer = 0.72f;
                waveCount++;
                int elemKind = MixKindForArt(art);
                var mix = new SpellMix { kind = elemKind, power = 3, weave = 200 + (int)art, form = SpellForms.Bolt };
                PalEcosystem.ApplyAreaDamage(transform.position, 15.5f, mix, fx, 1.35f, art == ForbiddenArtKind.ChronoStasis);
                if (waveCount % 2 == 1)
                    SpellImpactEffects.Spawn(transform.position + new Vector3(Random.Range(-3f, 3f), 0.5f, Random.Range(-3f, 3f)), Vector3.down, ElementForArt(art), 3, true);
            }

            // Cataclysmic Finale Supernova Explosion!
            if (!finaleDone && age >= duration - 1.0f)
            {
                finaleDone = true;
                SpellImpactEffects.Spawn(transform.position + Vector3.up * 1.5f, Vector3.up, ElementForArt(art), 3, true);
                var finMix = new SpellMix { kind = MixKindForArt(art), power = 3, weave = 240, form = SpellForms.Dragon };
                PalEcosystem.ApplyAreaDamage(transform.position, 18.0f, finMix, fx, 2.65f, false);
                if (uiFont)
                    DamagePopup.Spawn(transform.position + Vector3.up * 5.0f, $"✦ 禁咒终焉爆发！【{TitleForArt(art)}】", new Color(1f, 0.88f, 0.30f), uiFont, true);
            }

            if (domainLight) domainLight.intensity = baseLightInt * fade;
            if (age >= duration) Destroy(gameObject);
        }

        public static int ElementForArt(ForbiddenArtKind k)
        {
            switch (k)
            {
                case ForbiddenArtKind.BlackHole: return 16;
                case ForbiddenArtKind.SkyMeteor: return 9;
                case ForbiddenArtKind.SwordDomain: return 12;
                case ForbiddenArtKind.AbsoluteZero: return 10;
                case ForbiddenArtKind.CelestialThunder: return 12;
                case ForbiddenArtKind.ChronoStasis: return 13;
                case ForbiddenArtKind.SeraphJudgment: return 14;
                case ForbiddenArtKind.DragonApocalypse: return 4;
                case ForbiddenArtKind.LeviathanTsunami: return 2;
                case ForbiddenArtKind.WorldTreeGenesis: return 3;
                case ForbiddenArtKind.GalacticRailgun: return 5;
                default: return 14;
            }
        }

        public static int MixKindForArt(ForbiddenArtKind k)
        {
            switch (k)
            {
                case ForbiddenArtKind.BlackHole: return 5;
                case ForbiddenArtKind.SkyMeteor: return 8;
                case ForbiddenArtKind.SwordDomain: return 3;
                case ForbiddenArtKind.AbsoluteZero: return 10;
                case ForbiddenArtKind.CelestialThunder: return 5;
                case ForbiddenArtKind.ChronoStasis: return 7;
                case ForbiddenArtKind.SeraphJudgment: return 4;
                case ForbiddenArtKind.DragonApocalypse: return 9;
                case ForbiddenArtKind.LeviathanTsunami: return 2;
                case ForbiddenArtKind.WorldTreeGenesis: return 6;
                case ForbiddenArtKind.GalacticRailgun: return 5;
                default: return 1;
            }
        }

        public static string TitleForArt(ForbiddenArtKind k)
        {
            switch (k)
            {
                case ForbiddenArtKind.BlackHole: return "黑洞·终焉奇点坍缩";
                case ForbiddenArtKind.SkyMeteor: return "天碍震星·灭世陨星";
                case ForbiddenArtKind.SwordDomain: return "万剑天罚·剑域降临";
                case ForbiddenArtKind.AbsoluteZero: return "永冬绝域·绝对零度";
                case ForbiddenArtKind.CelestialThunder: return "九霄神雷·紫微天劫";
                case ForbiddenArtKind.ChronoStasis: return "时停沙漏·永恒时域";
                case ForbiddenArtKind.SeraphJudgment: return "炽天审判·圣翼焚天";
                case ForbiddenArtKind.DragonApocalypse: return "红莲业火·三龙灭世";
                case ForbiddenArtKind.LeviathanTsunami: return "深海怒涛·利维坦海啸";
                case ForbiddenArtKind.WorldTreeGenesis: return "森罗万象·树界降诞";
                case ForbiddenArtKind.GalacticRailgun: return "虚空星门·银河星炮";
                default: return "镇魂钟鸣·万象归元";
            }
        }
    }
}
