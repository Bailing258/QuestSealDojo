using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace QuestSealDojo
{
    /// <summary>
    /// 3D 实体交互式 VR 魔法书《星陨奇幻魔典》：
    /// 1) 挂于玩家左手掌心上方（按住左扳机即可随时翻开，左摇杆翻章/选咒，X 装配直放，Y 熔炼双形态禁咒）；
    /// 2) 同步立于王城营地魔典祭坛上（实时展示当前 36 咒解锁进度与选中法术档案，支持编辑态静态预览截图）。
    /// </summary>
    public sealed class GrimoireBookUI : MonoBehaviour
    {
        public Font font;
        public bool isLecternDisplay;
        public int previewChapter = 4; // 营地祭坛默认翻开第5章【帕鲁领主禁咒】或第1章供观赏
        public int previewRow = 0;

        GrimoireProgression progression;
        int currentChapter;
        int currentRow;
        int fusionPendingId = -1;
        bool isOpen;
        float pageAnim;
        float navCooldown;
        bool prevX, prevY;

        Transform bookVisual;
        Transform haloRing;
        BookSpellPreview performance;
        int shownId=-1;
        Camera reader;

        void Start()
        {
            // The camp book has serialized page objects; a handheld copy calls Initialize at runtime.
            if(!isLecternDisplay || bookVisual)return;
            bookVisual=transform.Find("GrimoireMeshRoot");
            currentChapter=previewChapter;currentRow=previewRow;isOpen=true;
            if(!bookVisual)return;
            haloRing=bookVisual.Find("GrimoireMandalaHalo");
            Text Page(string path)=>bookVisual.Find(path)?.GetComponent<Text>();
            leftHeaderText=Page("LeftPageCanvas/Header");leftBodyText=Page("LeftPageCanvas/Body");
            leftFooterText=Page("LeftPageCanvas/Footer");rightTitleText=Page("RightPageCanvas/Header");
            rightBodyText=Page("RightPageCanvas/Body");rightFooterText=Page("RightPageCanvas/Footer");
            LayoutPerformancePage();
            GrimoireProgression.OnChanged+=HandleChanged;
            RefreshPages();
        }

        internal void PresentSelection()
        {
            if(!isOpen || !bookVisual)return;
            if(isLecternDisplay)
            {
                if(!reader)reader=Camera.main;
                bool near=reader && (reader.transform.position-transform.position).sqrMagnitude<25f;
                if(!near){if(performance)performance.gameObject.SetActive(false);return;}
            }
            var selected=GetSelectedSpell();
            if(selected==null)return;
            if(performance && shownId==selected.id)
            {
                if(!performance.gameObject.activeSelf)performance.gameObject.SetActive(true);
                return;
            }
            if(performance){performance.gameObject.SetActive(false);SpellForms.DestroyObject(performance.gameObject);}
            performance=BookSpellPreview.Create(bookVisual,selected,isLecternDisplay?1.55f:1.05f);
            shownId=selected.id;
        }
        Text leftHeaderText;
        Text leftBodyText;
        Text leftFooterText;
        Text rightTitleText;
        Text rightBodyText;
        Text rightFooterText;

        public bool IsOpen => isOpen;
        public int CurrentChapter => currentChapter;
        public int CurrentRow => currentRow;

        public void Initialize(GrimoireProgression prog, Font uiFont, GameObject bookPrefab, Material mandalaMat, bool lectern)
        {
            progression = prog;
            font = uiFont;
            isLecternDisplay = lectern;
            currentChapter = lectern ? previewChapter : 0;
            currentRow = lectern ? previewRow : 0;
            isOpen = lectern;

            BuildVisuals(bookPrefab, mandalaMat);
            RefreshPages();
            if (!lectern) gameObject.SetActive(false);

            GrimoireProgression.OnChanged += HandleChanged;
        }

        void OnDestroy()
        {
            GrimoireProgression.OnChanged -= HandleChanged;
        }

        void HandleChanged()
        {
            RefreshPages();
        }

        void BuildVisuals(GameObject bookPrefab, Material mandalaMat)
        {
            // Clean any previous generated children
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(c);
                else DestroyImmediate(c);
            }

            bookVisual = new GameObject("GrimoireMeshRoot").transform;
            bookVisual.SetParent(transform, false);

            if (bookPrefab)
            {
                var inst = Instantiate(bookPrefab, bookVisual, false);
                inst.name = "GrimoireBook3D";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one * (isLecternDisplay ? 1.55f : 1.05f);
                foreach (var col in inst.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            }
            else
            {
                // Fallback clean leather board if prefab unavailable
                var bg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bg.transform.SetParent(bookVisual, false);
                bg.transform.localScale = new Vector3(0.52f, 0.35f, 0.025f) * (isLecternDisplay ? 1.55f : 1.05f);
                var col = bg.GetComponent<Collider>();
                if (col) { if (Application.isPlaying) Destroy(col); else DestroyImmediate(col); }
            }

            // Rotating 1024px golden arcane mandala aura floating subtly behind the open grimoire!
            if (mandalaMat)
            {
                var hgo = new GameObject("GrimoireMandalaHalo");
                hgo.transform.SetParent(bookVisual, false);
                hgo.transform.localPosition = new Vector3(0f, 0f, -0.075f) * (isLecternDisplay ? 1.55f : 1.05f);
                hgo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                hgo.transform.localScale = Vector3.one * (isLecternDisplay ? 0.50f : 0.34f);
                hgo.AddComponent<MeshFilter>().sharedMesh = CompositeSpellVfx.DiscMesh();
                var mr = hgo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mandalaMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor("_Tint", new Color(1.0f, 0.84f, 0.34f));
                mpb.SetColor("_Tint2", new Color(0.28f, 0.90f, 1.0f));
                mpb.SetFloat("_Style", 2f);
                mpb.SetFloat("_Alpha", 0.36f);
                mr.SetPropertyBlock(mpb);
                haloRing = hgo.transform;
            }

            // Warm subtle lantern glow illuminating the open grimoire pages
            var lg = new GameObject("GrimoireLight");
            lg.transform.SetParent(bookVisual, false);
            lg.transform.localPosition = new Vector3(0f, 0.08f, 0.16f);
            var lt = lg.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.0f, 0.86f, 0.52f);
            lt.intensity = isLecternDisplay ? 1.5f : 0.85f;
            lt.range = isLecternDisplay ? 2.8f : 1.4f;
            lt.shadows = LightShadows.None;

            float s = isLecternDisplay ? 1.55f : 1.05f;
            // Book open pages face +Z; reader stands at +Z looking toward -Z (reader Left = +X, Right = -X; Canvas front faces -Z -> yaw 180!)
            BuildPageCanvas(bookVisual, "LeftPageCanvas", new Vector3(0.126f * s, 0.004f * s, 0.068f * s),
                Quaternion.Euler(0f, 190f, 0f), 0.00043f * s,
                out leftHeaderText, out leftBodyText, out leftFooterText);

            BuildPageCanvas(bookVisual, "RightPageCanvas", new Vector3(-0.126f * s, 0.004f * s, 0.068f * s),
                Quaternion.Euler(0f, 170f, 0f), 0.00043f * s,
                out rightTitleText, out rightBodyText, out rightFooterText);
            LayoutPerformancePage();
        }

        void LayoutPerformancePage()
        {
            if(!rightBodyText)return;
            var page=rightBodyText.rectTransform.parent;
            if(!page.Find("Illuminated panel"))
            {
                var panel=new GameObject("Illuminated panel",typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage));
                var rect=(RectTransform)panel.transform;
                rect.SetParent(page,false);rect.SetSiblingIndex(1);
                rect.anchoredPosition=new Vector2(0,62);
                rect.sizeDelta=new Vector2(477,302);
                var image=panel.GetComponent<RawImage>();
                image.texture=Resources.Load<Texture2D>("ElementalVfx/BookTheater");
                image.raycastTarget=false;
            }
            rightBodyText.rectTransform.anchoredPosition=new Vector2(0,-184);
            rightBodyText.rectTransform.sizeDelta=new Vector2(460,168);
            rightBodyText.fontSize=19;rightBodyText.lineSpacing=1.04f;
            if(haloRing)
            {
                var block=new MaterialPropertyBlock();
                var halo=haloRing.GetComponent<Renderer>();
                halo.GetPropertyBlock(block);block.SetFloat("_Alpha",.075f);halo.SetPropertyBlock(block);
            }
        }

        void BuildPageCanvas(Transform parent, string name, Vector3 localPos, Quaternion localRot, float scale,
            out Text header, out Text body, out Text footer)
        {
            var cgo = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            var rect = (RectTransform)cgo.transform;
            rect.SetParent(parent, false);
            rect.localPosition = localPos;
            rect.localRotation = localRot;
            rect.localScale = Vector3.one * scale;
            rect.sizeDelta = new Vector2(520f, 680f);
            cgo.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

            // Rich parchment backing panel with dark royal-gold border
            var panel = new GameObject("ParchmentBg", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var pr = (RectTransform)panel.transform;
            pr.SetParent(rect, false);
            pr.anchorMin = Vector2.zero; pr.anchorMax = Vector2.one;
            pr.offsetMin = pr.offsetMax = Vector2.zero;
            panel.GetComponent<Image>().color = new Color(0.11f, 0.09f, 0.16f, 0.92f);

            header = MakePageText(rect, "Header", new Vector2(0, 270), new Vector2(480, 100), 31, TextAnchor.MiddleCenter, new Color(1f, 0.87f, 0.45f));
            body   = MakePageText(rect, "Body",   new Vector2(0, -14), new Vector2(476, 445), 22, TextAnchor.UpperLeft,    new Color(0.95f, 0.96f, 1.0f));
            body.lineSpacing = 1.32f;
            footer = MakePageText(rect, "Footer", new Vector2(0, -288),new Vector2(476, 82),  20, TextAnchor.MiddleCenter, new Color(0.45f, 0.94f, 0.98f));
        }

        Text MakePageText(RectTransform parent, string name, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Color color)
        {
            var tgo = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Outline));
            var tr = (RectTransform)tgo.transform;
            tr.SetParent(parent, false);
            tr.anchoredPosition = pos;
            tr.sizeDelta = size;
            var t = tgo.GetComponent<Text>();
            t.font = font;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1.15f;
            var ol = tgo.GetComponent<Outline>();
            ol.effectColor = new Color(0.03f, 0.02f, 0.06f, 0.95f);
            ol.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        public void SetOpen(bool open)
        {
            if (isLecternDisplay) return;
            if (isOpen == open) return;
            isOpen = open;
            gameObject.SetActive(isOpen);
            if (isOpen) RefreshPages();
        }

        public string TickLeftHand(Vector3 leftHandPos, Transform head, Vector2 stick, bool xDown, bool yDown, float dt)
        {
            if (!isOpen || !head) return "";

            // Float gracefully above left palm, angled gently toward player's eyes for effortless VR reading
            Vector3 toEye = head.position - leftHandPos;
            Vector3 flatToEye = Vector3.ProjectOnPlane(toEye, Vector3.up);
            if (flatToEye.sqrMagnitude < 0.001f) flatToEye = -head.forward;
            Vector3 targetPos = leftHandPos + Vector3.up * 0.16f + flatToEye.normalized * 0.06f;
            // Book open pages face +Z, so +Z aims straight at the player's eyes!
            Quaternion targetRot = Quaternion.LookRotation(toEye.normalized, Vector3.up) * Quaternion.Euler(-12f, 0f, 0f);
            transform.position = Vector3.Lerp(transform.position, targetPos, 1f - Mathf.Exp(-18f * dt));
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-14f * dt));

            if (haloRing) haloRing.Rotate(Vector3.up, 32f * dt, Space.Self);
            if (pageAnim > 0f)
            {
                pageAnim = Mathf.Max(0f, pageAnim - dt * 4.5f);
                if (bookVisual) bookVisual.localRotation = Quaternion.Euler(0f, Mathf.Sin(pageAnim * Mathf.PI) * 14f, 0f);
            }

            navCooldown -= dt;
            string feedback = "";
            if (navCooldown <= 0f)
            {
                int totalPages = GrimoireRegistry.TotalPages;
                if (stick.x > 0.65f)
                {
                    currentChapter = (currentChapter + 1) % totalPages;
                    currentRow = 0; pageAnim = 1f; navCooldown = 0.22f;
                    ArcaneAudioHaptics.PlayPageFlip();
                    RefreshPages();
                }
                else if (stick.x < -0.65f)
                {
                    currentChapter = (currentChapter + totalPages - 1) % totalPages;
                    currentRow = 0; pageAnim = 1f; navCooldown = 0.22f;
                    ArcaneAudioHaptics.PlayPageFlip();
                    RefreshPages();
                }
                else if (stick.y < -0.65f)
                {
                    currentRow = (currentRow + 1) % GrimoireRegistry.SpellsPerPage;
                    navCooldown = 0.16f;
                    ArcaneAudioHaptics.PlayPageFlip();
                    RefreshPages();
                }
                else if (stick.y > 0.65f)
                {
                    currentRow = (currentRow + GrimoireRegistry.SpellsPerPage - 1) % GrimoireRegistry.SpellsPerPage;
                    navCooldown = 0.16f;
                    ArcaneAudioHaptics.PlayPageFlip();
                    RefreshPages();
                }
            }

            var selected = GetSelectedSpell();
            if (xDown && !prevX && selected != null && progression != null)
            {
                if (progression.IsUnlocked(selected.id))
                {
                    if (progression.EquippedId == selected.id)
                    {
                        progression.Equip(-1);
                        feedback = "已切回自由画符模式";
                    }
                    else
                    {
                        progression.Equip(selected.id);
                        feedback = $"魔典装配：【{selected.name}】· 右手按 A 直放";
                    }
                    fusionPendingId = -1;
                    RefreshPages();
                }
                else
                {
                    feedback = $"尚未解锁：{selected.unlockHint}";
                }
            }

            if (yDown && !prevY && selected != null && progression != null)
            {
                if (!progression.IsUnlocked(selected.id))
                {
                    feedback = $"需先解锁才能熔炼：{selected.unlockHint}";
                }
                else if (fusionPendingId < 0 || fusionPendingId == selected.id)
                {
                    fusionPendingId = selected.id;
                    feedback = $"熔炼主咒已定：【{selected.name}】· 请选第2咒再按 Y";
                    RefreshPages();
                }
                else
                {
                    var first = GrimoireRegistry.Get(fusionPendingId);
                    if (progression.ForgeFusion(fusionPendingId, selected.id))
                        feedback = $"双咒熔炼成功！【{first.name}×{selected.name}】按 A 施放";
                    fusionPendingId = -1;
                    RefreshPages();
                }
            }

            prevX = xDown;
            prevY = yDown;
            return feedback;
        }

        void Update()
        {
            PresentSelection();
            if (isLecternDisplay)
            {
                if (bookVisual)
                {
                    float bob = Mathf.Sin(Time.time * 1.9f) * 0.035f;
                    bookVisual.localPosition = new Vector3(0f, bob, 0f);
                }
                if (haloRing) haloRing.Rotate(Vector3.up, 26f * Time.deltaTime, Space.Self);
            }
        }

        public GrimoireSpellDef GetSelectedSpell()
        {
            int id = currentChapter * GrimoireRegistry.SpellsPerPage + currentRow;
            return GrimoireRegistry.Get(id);
        }

        public void RefreshPages()
        {
            if (!leftHeaderText || !leftBodyText || !rightTitleText || !rightBodyText) return;
            var prog = progression ?? GrimoireProgression.Active;
            int unlockedCount = prog != null ? prog.UnlockedCount : 6;
            int totalCount = GrimoireRegistry.All.Length;

            // Left Page: Chapter header + 6 spell entries (60 pages × 6 = 360 named spells!)
            leftHeaderText.text = $"《星陨奇幻魔典》\n{GrimoireRegistry.ChapterNameForPage(currentChapter)}  ({unlockedCount}/{totalCount})";

            var lines = new List<string>(8);
            int baseId = currentChapter * GrimoireRegistry.SpellsPerPage;
            for (int r = 0; r < GrimoireRegistry.SpellsPerPage; r++)
            {
                var sp = GrimoireRegistry.Get(baseId + r);
                if (sp == null) continue;
                bool ok = prog != null ? prog.IsUnlocked(sp.id) : (sp.unlockMode == GrimoireUnlockMode.Starter);
                bool eq = prog != null && prog.EquippedId == sp.id;
                bool fp = fusionPendingId == sp.id;
                string cursor = r == currentRow ? "▶ " : "   ";
                string status = !ok ? "[未解锁]" : (eq ? "[★已装配]" : (fp ? "[⚡主熔槽]" : "[已领悟]"));
                lines.Add($"{cursor}{sp.id + 1:000}. {sp.name}  {status}");
            }
            leftBodyText.text = string.Join("\n", lines);
            leftFooterText.text = isLecternDisplay
                ? "左手扳机翻魔典 · 372法术(含12禁咒) · B掷帕鲁球 · 左握把+A放黑洞"
                : "[摇杆←→]翻页(共62页)  [↑↓]选咒  [X]装配  [Y]熔炼";

            // Right Page: Selected spell full arcane dossier
            var sel = GetSelectedSpell();
            if (sel != null)
            {
                bool ok = prog != null ? prog.IsUnlocked(sel.id) : (sel.unlockMode == GrimoireUnlockMode.Starter);
                string elemA = SpellVfxCatalog.ElementNames[Mathf.Clamp(sel.primaryElement, 1, 16)];
                string elemB = SpellVfxCatalog.ElementNames[Mathf.Clamp(sel.secondaryElement, 1, 16)];
                string formName = SpellVfxCatalog.FormNames[Mathf.Clamp((int)sel.primaryForm, 0, SpellVfxCatalog.FormCount - 1)];
                string chainStr = sel.secondaryForm >= 0
                    ? $"二段连锁：【{SpellVfxCatalog.FormNames[Mathf.Clamp(sel.secondaryForm, 0, SpellVfxCatalog.FormCount - 1)]}】"
                    : "";

                rightTitleText.text = ok ? $"★ {sel.name} ★\n{sel.subtitle}" : $"【封印中】{sel.name}\n{sel.subtitle}";
                rightBodyText.text =
                    $"{elemA} × {elemB}　·　{formName}\n\n" +
                    (sel.forbiddenArt==ForbiddenArtKind.None ? SpellFlow.MotionText(sel.primaryElement)+"\n" : "") +
                    (chainStr.Length>0 ? chainStr+"\n" : "") +
                    $"威力 ×{sel.damageMultiplier:F2}　{sel.unlockHint}";

                if (prog != null && prog.TryGetActiveSpec(out var activeSpec, out _, out _))
                    rightFooterText.text = $"当前装配：【{activeSpec.name}】· 按 A 直放";
                else
                    rightFooterText.text = "当前模式：右手画符自由组合施法";
            }
        }
    }

}
