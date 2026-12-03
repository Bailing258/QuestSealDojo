using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace QuestSealDojo
{
    public enum VrMenuAction
    {
        None = 0,
        StartAdventure = 1,
        StartForbiddenShowcase = 2,
        ResetToTerrace = 3,
        OpenLanKeyboard = 4,
        QuitGame = 5,
        FirelightPractice = 6
    }

    /// <summary>
    /// 3D 空间沉浸式 VR 主标题 / 开始游戏与暂停菜单（《星陨幻境 · VR 魔典物语》）：
    /// 悬浮于王城观景台实景之前，支持右手魔杖激光点选、摇杆上下切换、扳机/A键确认，
    /// 涵盖【开始冒险】【禁咒黑洞直玩】【键位与联机说明】【退出游戏】及游玩中暂停呼出。
    /// </summary>
    public sealed class VrTitleMenuUI : MonoBehaviour
    {
        public bool IsMenuOpen { get; private set; } = true;
        public bool IsPauseMode { get; private set; }

        Font uiFont;
        bool showingGuide;
        int selectedIndex;
        float navCooldown;
        bool prevConfirm, prevBack;
        bool showcase;
        float floatPhase;

        Transform panelRoot;
        Transform haloRing;
        Text titleText;
        Text subtitleText;
        Text guideBodyText;
        Text footerHintText;
        GameObject mainListRoot;
        GameObject guidePanelRoot;
        Image[] buttonBgs;
        Text[] buttonLabels;
        LineRenderer menuLaser;

        static readonly string[] TitleLabels =
        {
            "▶   开 始 冒 险   ·   踏 入 王 城 翠 谷",
            "✦   禁 咒 试 玩   ·   黑 洞 奇 点 直 放",
            "火 光 回 廊   ·   杖 尖 火 焰 练 习",
            "⚙   键 位 总 览 与 双 人 局 域 网 联 机",
            "✕   退 出 游 戏"
        };

        static readonly string[] PauseLabels =
        {
            "▶   继 续 冒 险",
            "✦   传 送 回 王 城 观 景 台",
            "火 光 回 廊   ·   杖 尖 火 焰 练 习",
            "⚙   键 位 总 览 与 联 机 房 间 IP",
            "✕   退 出 游 戏"
        };

        public static VrTitleMenuUI Create(Transform parent, Font font, bool startOpen)
        {
            var go = new GameObject("VrTitleMenuUI");
            go.transform.SetParent(parent, false);
            var ui = go.AddComponent<VrTitleMenuUI>();
            ui.uiFont = font;
            ui.IsMenuOpen = startOpen;
            ui.BuildVisuals();
            ui.RefreshVisuals();
            go.SetActive(startOpen);
            return ui;
        }

        public static VrTitleMenuUI SpawnShowcase(Transform parent, Vector3 worldPos, Quaternion worldRot, Font font)
        {
            var go = new GameObject("ShowcaseTitleMenu") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPos, worldRot);
            var ui = go.AddComponent<VrTitleMenuUI>();
            ui.uiFont = font;
            ui.showcase = true;
            ui.IsMenuOpen = true;
            ui.selectedIndex = 0;
            ui.BuildVisuals();
            ui.RefreshVisuals();
            return ui;
        }

        void BuildVisuals()
        {
            panelRoot = new GameObject("MenuPanelRoot").transform;
            panelRoot.SetParent(transform, false);

            // Subtle translucent golden arcane crest behind the title header
            var formMat = SpellForms.Material(null);
            if (formMat)
            {
                var hgo = new GameObject("TitleArcaneCrest");
                hgo.transform.SetParent(panelRoot, false);
                hgo.transform.localPosition = new Vector3(0f, 0.28f, 0.045f);
                hgo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                hgo.transform.localScale = Vector3.one * 0.48f;
                hgo.AddComponent<MeshFilter>().sharedMesh = CompositeSpellVfx.DiscMesh();
                var mr = hgo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = formMat;
                SpellForms.SetupRenderer(mr);
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor("_Tint", new Color(1.0f, 0.84f, 0.34f));
                mpb.SetColor("_Tint2", new Color(0.24f, 0.88f, 1.0f));
                mpb.SetFloat("_Style", 2f);
                mpb.SetFloat("_Alpha", 0.32f);
                mr.SetPropertyBlock(mpb);
                haloRing = hgo.transform;
            }

            // World-space frosted obsidian-and-gold glass VR menu canvas
            var cgo = new GameObject("TitleCanvas", typeof(RectTransform), typeof(Canvas));
            var rect = (RectTransform)cgo.transform;
            rect.SetParent(panelRoot, false);
            rect.localPosition = Vector3.zero;
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one * 0.00125f;
            rect.sizeDelta = new Vector2(1060f, 780f);
            cgo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

            // Outer antique-gold hairline border
            var border = MakeImage(rect, "GoldBorder", Vector2.zero, new Vector2(1060f, 780f), new Color(0.88f, 0.72f, 0.34f, 0.82f));
            // Inner translucent royal obsidian glass backdrop
            MakeImage(border.rectTransform, "ObsidianGlass", Vector2.zero, new Vector2(1046f, 766f), new Color(0.06f, 0.08f, 0.14f, 0.84f));
            // Subtle golden top divider bar
            MakeImage(rect, "TopRule", new Vector2(0f, 168f), new Vector2(760f, 3f), new Color(0.95f, 0.80f, 0.40f, 0.75f));

            // Grand Game Title & Subtitle
            titleText = MakeText(rect, "Title", new Vector2(0f, 272f), new Vector2(960f, 120f), 64, TextAnchor.MiddleCenter, new Color(1.0f, 0.93f, 0.68f));
            subtitleText = MakeText(rect, "Subtitle", new Vector2(0f, 202f), new Vector2(940f, 64f), 26, TextAnchor.MiddleCenter, new Color(0.68f, 0.90f, 1.0f));

            // Main 4-Button Stack
            mainListRoot = new GameObject("MainButtons", typeof(RectTransform));
            var mlr = (RectTransform)mainListRoot.transform;
            mlr.SetParent(rect, false);
            mlr.anchoredPosition = new Vector2(0f, -40f);
            mlr.sizeDelta = new Vector2(780f, 410f);

            buttonBgs = new Image[TitleLabels.Length];
            buttonLabels = new Text[TitleLabels.Length];
            for (int i = 0; i < TitleLabels.Length; i++)
            {
                float y = 155f - i * 85f;
                var frame = MakeImage(mlr, "BtnFrame_" + i, new Vector2(0f, y), new Vector2(740f, 76f), new Color(0.90f, 0.76f, 0.38f, 0.55f));
                buttonBgs[i] = MakeImage(frame.rectTransform, "BtnBg_" + i, Vector2.zero, new Vector2(732f, 68f), new Color(0.11f, 0.14f, 0.24f, 0.90f));
                buttonLabels[i] = MakeText(buttonBgs[i].rectTransform, "BtnText_" + i, Vector2.zero, new Vector2(700f, 62f), 30, TextAnchor.MiddleCenter, Color.white);
            }

            // Sub-panel: Controls & Co-op LAN Guide
            guidePanelRoot = new GameObject("GuidePanel", typeof(RectTransform));
            var gpr = (RectTransform)guidePanelRoot.transform;
            gpr.SetParent(rect, false);
            gpr.anchoredPosition = new Vector2(0f, -48f);
            gpr.sizeDelta = new Vector2(880f, 400f);
            MakeImage(gpr, "GuideBg", Vector2.zero, new Vector2(880f, 385f), new Color(0.08f, 0.11f, 0.18f, 0.90f));
            guideBodyText = MakeText(gpr, "GuideBody", new Vector2(0f, 6f), new Vector2(820f, 340f), 25, TextAnchor.UpperLeft, new Color(0.94f, 0.96f, 1.0f));
            guideBodyText.lineSpacing = 1.35f;
            guideBodyText.text =
                "【Quest 3 魔杖核心键位】\n" +
                "• 右手扳机：空中画符（地/水/风/火/星尘自由叠咒，S形唤龙，竖划唤柱）\n" +
                "• 右手 A 键：施放当前法术 / 魔典已装配法术   |   左握把 + A：瞬发【黑洞禁咒】\n" +
                "• 右手 B 键：未画符时掷出【帕鲁球】收服帕鲁（残血收服率 95%！）\n" +
                "• 挥动魔杖：迎面格挡领主元素弹幕触发【✦ 完美弹反】2.4倍反击！\n" +
                "• 按住左手扳机：展开左手 3D《星陨奇幻魔典》（372 法术 · 摇杆翻页 · X装配 · Y熔炼）\n" +
                "• 左手 Y 键：与王城守望者对话，或在巨鹰雕像旁进行 4 大地标快速传送\n\n" +
                "【双人局域网联机】按左摇杆按下输入房间 IP（留空自动发现） · 按 [A] 立即输入 IP · 按 [B] 返回";
            guidePanelRoot.SetActive(false);

            footerHintText = MakeText(rect, "FooterHint", new Vector2(0f, -332f), new Vector2(960f, 56f), 22, TextAnchor.MiddleCenter, new Color(0.55f, 0.88f, 0.98f));

            // Sleek thin golden laser pointer used only when menu is open!
            if (!showcase)
            {
                var lgo = new GameObject("MenuWandLaser");
                lgo.transform.SetParent(transform, false);
                menuLaser = lgo.AddComponent<LineRenderer>();
                menuLaser.useWorldSpace = true;
                menuLaser.positionCount = 0;
                menuLaser.widthMultiplier = 0.0045f;
                var unlit = Shader.Find("Universal Render Pipeline/Unlit");
                if (!unlit) unlit = Shader.Find("Sprites/Default");
                if (unlit)
                {
                    var lm = new Material(unlit);
                    lm.SetColor("_BaseColor", new Color(1.0f, 0.88f, 0.42f));
                    menuLaser.sharedMaterial = lm;
                }
                menuLaser.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        Image MakeImage(RectTransform parent, string name, Vector2 pos, Vector2 size, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.color = col;
            img.raycastTarget = false;
            return img;
        }

        Text MakeText(RectTransform parent, string name, Vector2 pos, Vector2 size, int sizePx, TextAnchor align, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Outline));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            var t = go.GetComponent<Text>();
            t.font = uiFont;
            t.fontSize = sizePx;
            t.alignment = align;
            t.color = col;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var ol = go.GetComponent<Outline>();
            ol.effectColor = new Color(0.02f, 0.02f, 0.05f, 0.95f);
            ol.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        public void Open(bool pauseMode, Transform head)
        {
            IsMenuOpen = true;
            IsPauseMode = pauseMode;
            showingGuide = false;
            selectedIndex = 0;
            gameObject.SetActive(true);
            SnapInFrontOf(head);
            RefreshVisuals();
        }

        public void Close()
        {
            IsMenuOpen = false;
            showingGuide = false;
            if (menuLaser) menuLaser.positionCount = 0;
            gameObject.SetActive(false);
        }

        public void SnapInFrontOf(Transform head)
        {
            if (!head) return;
            Vector3 flatFwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (flatFwd.sqrMagnitude < 0.001f) flatFwd = Vector3.forward;
            flatFwd.Normalize();
            transform.position = head.position + flatFwd * 1.95f + Vector3.down * 0.04f;
            transform.rotation = Quaternion.LookRotation(flatFwd, Vector3.up);
        }

        void RefreshVisuals()
        {
            if (!titleText) return;
            titleText.text = IsPauseMode ? "《星 陨 幻 境》 · 冒 险 暂 停" : "《星 陨 幻 境 · VR 魔 典 物 语》";
            subtitleText.text = IsPauseMode
                ? $"当前护盾 {PlayerVitality.Hp}/100  ·  已收服帕鲁 {PlayerVitality.CapturedCount} 只  ·  完美弹反 {PlayerVitality.ParryCount} 次"
                : "Unity 6 奇幻王城开放世界  ·  372 法术魔典  ·  12 太古禁咒  ·  10 种活体帕鲁生态";

            if (mainListRoot) mainListRoot.SetActive(!showingGuide);
            if (guidePanelRoot) guidePanelRoot.SetActive(showingGuide);

            var labels = IsPauseMode ? PauseLabels : TitleLabels;
            for (int i = 0; i < TitleLabels.Length; i++)
            {
                bool sel = i == selectedIndex;
                buttonLabels[i].text = labels[i];
                buttonLabels[i].color = sel ? new Color(1.0f, 0.96f, 0.72f) : new Color(0.84f, 0.88f, 0.96f);
                buttonBgs[i].color = sel
                    ? new Color(0.24f, 0.34f, 0.56f, 0.96f)
                    : new Color(0.10f, 0.13f, 0.22f, 0.86f);
            }

            footerHintText.text = showingGuide
                ? "按 [A / 扳机] 输入局域网房间 IP   ·   按 [B] 返回主菜单"
                : "魔杖激光瞄准 或 摇杆 [↑↓] 选择   ·   右手 [A / 扳机] 确认进入";
        }

        public VrMenuAction TickMenu(Transform head, bool hasRight, Vector3 wandOrigin, Vector3 wandForward,
            Vector2 stick, bool confirmDown, bool backDown, float dt)
        {
            if (!IsMenuOpen || showcase) return VrMenuAction.None;

            // Gentle breathing float & smooth follow if player turns > 55 deg away
            floatPhase += dt;
            if (panelRoot) panelRoot.localPosition = new Vector3(0f, Mathf.Sin(floatPhase * 1.6f) * 0.015f, 0f);
            if (haloRing) haloRing.Rotate(Vector3.up, 22f * dt, Space.Self);
            if (head)
            {
                Vector3 toPanel = Vector3.ProjectOnPlane(transform.position - head.position, Vector3.up);
                Vector3 headFwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
                if (toPanel.sqrMagnitude < 0.2f || Vector3.Angle(headFwd, toPanel) > 55f)
                    SnapInFrontOf(head);
            }

            // 1. Wand laser hover selection against the 4 menu rows!
            if (menuLaser)
            {
                if (hasRight)
                {
                    var plane = new Plane(-transform.forward, transform.position);
                    var ray = new Ray(wandOrigin, wandForward);
                    if (plane.Raycast(ray, out float enter) && enter > 0.1f && enter < 6f)
                    {
                        Vector3 hit = ray.GetPoint(enter);
                        menuLaser.positionCount = 2;
                        menuLaser.SetPosition(0, wandOrigin);
                        menuLaser.SetPosition(1, hit);

                        if (!showingGuide)
                        {
                            Vector3 local = panelRoot.InverseTransformPoint(hit);
                            // Convert local meters to canvas pixels (scale = 0.00125)
                            float px = local.x / 0.00125f;
                            float py = local.y / 0.00125f + 40f; // offset of MainButtons container
                            if (Mathf.Abs(px) <= 380f)
                            {
                                for (int i = 0; i < TitleLabels.Length; i++)
                                {
                                    float rowY = 155f - i * 85f;
                                    if (Mathf.Abs(py - rowY) <= 42f && selectedIndex != i)
                                    {
                                        selectedIndex = i;
                                        ArcaneAudioHaptics.PlayPageFlip();
                                        RefreshVisuals();
                                    }
                                }
                            }
                        }
                    }
                    else
                    {
                        menuLaser.positionCount = 2;
                        menuLaser.SetPosition(0, wandOrigin);
                        menuLaser.SetPosition(1, wandOrigin + wandForward * 2.2f);
                    }
                }
                else menuLaser.positionCount = 0;
            }

            // 2. Thumbstick up/down navigation
            navCooldown -= dt;
            if (!showingGuide && navCooldown <= 0f)
            {
                if (stick.y < -0.55f)
                {
                    selectedIndex = (selectedIndex + 1) % TitleLabels.Length;
                    navCooldown = 0.20f;
                    ArcaneAudioHaptics.PlayPageFlip();
                    RefreshVisuals();
                }
                else if (stick.y > 0.55f)
                {
                    selectedIndex = (selectedIndex + TitleLabels.Length - 1) % TitleLabels.Length;
                    navCooldown = 0.20f;
                    ArcaneAudioHaptics.PlayPageFlip();
                    RefreshVisuals();
                }
            }

            // 3. Back / Confirm actions
            VrMenuAction action = VrMenuAction.None;
            if (backDown && !prevBack)
            {
                if (showingGuide)
                {
                    showingGuide = false;
                    ArcaneAudioHaptics.PlayPageFlip();
                    RefreshVisuals();
                }
                else if (IsPauseMode)
                {
                    Close();
                    ArcaneAudioHaptics.PlayPageFlip();
                }
            }
            else if (confirmDown && !prevConfirm)
            {
                if (showingGuide)
                {
                    action = VrMenuAction.OpenLanKeyboard;
                }
                else
                {
                    switch (selectedIndex)
                    {
                        case 0:
                            Close();
                            ArcaneAudioHaptics.PlayUnlockFanfare();
                            action = VrMenuAction.StartAdventure;
                            break;
                        case 1:
                            Close();
                            ArcaneAudioHaptics.PlayUnlockFanfare();
                            action = IsPauseMode ? VrMenuAction.ResetToTerrace : VrMenuAction.StartForbiddenShowcase;
                            break;
                        case 2:
                            Close();
                            action = VrMenuAction.FirelightPractice;
                            break;
                        case 3:
                            showingGuide = true;
                            ArcaneAudioHaptics.PlayPageFlip();
                            RefreshVisuals();
                            break;
                        case 4:
                            action = VrMenuAction.QuitGame;
                            break;
                    }
                }
            }

            prevConfirm = confirmDown;
            prevBack = backDown;
            return action;
        }
    }
}
