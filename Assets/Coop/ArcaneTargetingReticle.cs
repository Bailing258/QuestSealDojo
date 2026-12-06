using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace QuestSealDojo
{
    /// <summary>
    /// VR 立体魔法瞄准准星与磁吸锁定系统：
    /// 1) 魔杖尖端旋转蓄力法阵；
    /// 2) 28 段弧形双元素奥术瞄准光束（最长 38m）；
    /// 3) 贴合地形/建筑表面的 3D 范围（AOE）星界曼陀罗落点准星 + 十字准星标；
    /// 4) 帕鲁巨兽与小怪磁吸锁定菱形框 + 距离/克制实时提示，自动辅助弹道精准命中目标！
    /// </summary>
    public sealed class ArcaneTargetingReticle : MonoBehaviour
    {
        const int BeamSegments = 28;
        const float MaxRange = 38f;

        LineRenderer beamLine;
        Transform tipSeal;
        MeshRenderer tipSealMr;
        Transform groundReticle;
        MeshRenderer groundRingMr, groundInnerMr;
        Transform groundBeacon;
        Transform lockBracket;
        MeshRenderer[] lockCorners;
        Text lockLabel;

        MaterialPropertyBlock tipMpb, ringMpb, innerMpb, lockMpb;
        Material beamMat, lockMat;
        Font uiFont;

        public Vector3 AimPoint { get; private set; }
        public Vector3 AimDirection { get; private set; }
        public PalCreatureAgent LockedPal { get; private set; }
        public bool HasTarget => LockedPal != null && LockedPal.IsAlive;

        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int Tint2Id = Shader.PropertyToID("_Tint2");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int StyleId = Shader.PropertyToID("_Style");

        public static ArcaneTargetingReticle Create(Transform parent, Font font)
        {
            var go = new GameObject("ArcaneTargetingReticle");
            go.transform.SetParent(parent, false);
            var r = go.AddComponent<ArcaneTargetingReticle>();
            r.Build(font);
            return r;
        }

        void Build(Font font)
        {
            uiFont = font;
            var formMat = SpellForms.Material(null);
            var unlitSh = Shader.Find("Universal Render Pipeline/Unlit");
            if (!unlitSh) unlitSh = Shader.Find("Sprites/Default");

            if (unlitSh)
            {
                beamMat = new Material(unlitSh) { name = "ArcaneAimBeamMat" };
                beamMat.SetColor("_BaseColor", Color.white);
                lockMat = new Material(unlitSh) { name = "ArcaneLockBracketMat" };
                lockMat.SetColor("_BaseColor", new Color(1.0f, 0.86f, 0.25f));
            }
            else if (formMat)
            {
                beamMat = formMat;
                lockMat = formMat;
            }

            // 1. 28-point curved arcane aim beam
            var bgo = new GameObject("AimArcBeam");
            bgo.transform.SetParent(transform, false);
            beamLine = bgo.AddComponent<LineRenderer>();
            beamLine.useWorldSpace = true;
            beamLine.positionCount = BeamSegments;
            beamLine.widthCurve = new AnimationCurve(
                new Keyframe(0f, 0.007f),
                new Keyframe(0.5f, 0.013f),
                new Keyframe(1f, 0.005f));
            beamLine.sharedMaterial = beamMat;
            beamLine.numCapVertices = 4;
            beamLine.shadowCastingMode = ShadowCastingMode.Off;
            beamLine.receiveShadows = false;

            // 2. Wand-tip rotating spell charge mandala
            var tgo = new GameObject("WandTipChargeSeal");
            tgo.transform.SetParent(transform, false);
            tgo.AddComponent<MeshFilter>().sharedMesh = CompositeSpellVfx.DiscMesh();
            tipSealMr = tgo.AddComponent<MeshRenderer>();
            tipSealMr.sharedMaterial = formMat;
            SpellForms.SetupRenderer(tipSealMr);
            tipMpb = new MaterialPropertyBlock();
            tipMpb.SetFloat(StyleId, 2f);
            tipMpb.SetFloat(AlphaId, 0.56f);
            tipSeal = tgo.transform;
            tipSeal.localScale = Vector3.one * 0.082f;

            // 3. 3D Surface / Ground AOE Impact Reticle (Outer Mandala + Inner Precision Crosshair + Vertical Beacon)
            var ggo = new GameObject("GroundImpactReticle");
            ggo.transform.SetParent(transform, false);
            groundReticle = ggo.transform;

            var outer = new GameObject("AoeOuterMandala");
            outer.transform.SetParent(groundReticle, false);
            outer.AddComponent<MeshFilter>().sharedMesh = CompositeSpellVfx.DiscMesh();
            groundRingMr = outer.AddComponent<MeshRenderer>();
            groundRingMr.sharedMaterial = formMat;
            SpellForms.SetupRenderer(groundRingMr);
            ringMpb = new MaterialPropertyBlock();
            ringMpb.SetFloat(StyleId, 2f);
            ringMpb.SetFloat(AlphaId, 0.92f);

            var inner = new GameObject("PrecisionCrosshair");
            inner.transform.SetParent(groundReticle, false);
            inner.transform.localPosition = Vector3.up * 0.025f;
            inner.transform.localScale = Vector3.one * 0.36f;
            inner.AddComponent<MeshFilter>().sharedMesh = CompositeSpellVfx.DiscMesh();
            groundInnerMr = inner.AddComponent<MeshRenderer>();
            groundInnerMr.sharedMaterial = formMat;
            SpellForms.SetupRenderer(groundInnerMr);
            innerMpb = new MaterialPropertyBlock();
            innerMpb.SetFloat(StyleId, 2f);
            innerMpb.SetFloat(AlphaId, 0.98f);

            var beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beacon.name = "ReticleBeacon";
            beacon.transform.SetParent(groundReticle, false);
            beacon.transform.localPosition = Vector3.up * 0.45f;
            beacon.transform.localScale = new Vector3(0.035f, 0.45f, 0.035f);
            var bc = beacon.GetComponent<Collider>();
            if (bc) { if (Application.isPlaying) Destroy(bc); else DestroyImmediate(bc); }
            var bmr = beacon.GetComponent<MeshRenderer>();
            bmr.sharedMaterial = lockMat;
            bmr.shadowCastingMode = ShadowCastingMode.Off;
            groundBeacon = beacon.transform;

            // 4. Magnetic 3D Diamond Target Lock-On Bracket around Palworld Boss / Mob!
            var lgo = new GameObject("TargetLockBracket");
            lgo.transform.SetParent(transform, false);
            lockBracket = lgo.transform;
            lockMpb = new MaterialPropertyBlock();
            lockCorners = new MeshRenderer[4];
            for (int i = 0; i < 4; i++)
            {
                float ang = i * 90f + 45f;
                var cgo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cgo.name = "LockCorner_" + i;
                cgo.transform.SetParent(lockBracket, false);
                cgo.transform.localPosition = new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad), 0f) * 0.72f;
                cgo.transform.localRotation = Quaternion.Euler(0f, 0f, ang + 45f);
                cgo.transform.localScale = new Vector3(0.34f, 0.055f, 0.055f);
                var cc = cgo.GetComponent<Collider>();
                if (cc) { if (Application.isPlaying) Destroy(cc); else DestroyImmediate(cc); }
                var cmr = cgo.GetComponent<MeshRenderer>();
                cmr.sharedMaterial = lockMat;
                cmr.shadowCastingMode = ShadowCastingMode.Off;
                lockCorners[i] = cmr;
            }

            if (uiFont)
            {
                lockLabel = WandPlay.Label(lockBracket, uiFont, new Vector3(0f, 1.05f, 0f), 0.0032f, 760, 120, 42);
                lockLabel.color = new Color(1f, 0.92f, 0.36f);
                lockLabel.text = "";
            }

            SetVisible(false);
        }

        public void SetVisible(bool show)
        {
            if (beamLine) beamLine.enabled = show;
            if (tipSeal) tipSeal.gameObject.SetActive(show);
            if (groundReticle) groundReticle.gameObject.SetActive(show);
            if (lockBracket && !show) lockBracket.gameObject.SetActive(false);
        }

        public void UpdateReticle(Vector3 wandTip, Vector3 wandForward, Transform eye, bool active, Color c1, Color c2, int spellKind, float aoeRadius, float dt)
        {
            if (!active)
            {
                LockedPal = null;
                AimDirection = wandForward.normalized;
                AimPoint = wandTip + AimDirection * 18f;
                SetVisible(false);
                return;
            }

            SetVisible(true);
            Vector3 fwd = wandForward.sqrMagnitude > 0.0001f ? wandForward.normalized : Vector3.forward;

            // 1. Magnetic scan for Palworld Boss / Mob inside aim cone (9.5 deg, 38m)
            LockedPal = PalEcosystem.FindAimTarget(wandTip, fwd, MaxRange, 9.5f);

            Vector3 hitPoint;
            Vector3 hitNormal = Vector3.up;
            if(GiantHunt.Active && GiantHunt.Active.Aim(wandTip,wandTip+fwd*MaxRange,0,out var giantPoint) &&
               !Physics.Linecast(wandTip,giantPoint,(1<<SealEffects.FieldLayer)|(1<<GestureTravel.ObstacleLayer),QueryTriggerInteraction.Ignore)){
                LockedPal=null;hitPoint=giantPoint;AimDirection=fwd;
            }
            else if (LockedPal)
            {
                hitPoint = LockedPal.CenterWorld;
                AimDirection = (hitPoint - wandTip).normalized;
            }
            else
            {
                int mask = (1 << SealEffects.FieldLayer) | (1 << GestureTravel.ObstacleLayer);
                if (Physics.Raycast(wandTip, fwd, out var hit, MaxRange, mask, QueryTriggerInteraction.Ignore))
                {
                    hitPoint = hit.point;
                    hitNormal = hit.normal;
                }
                else
                {
                    hitPoint = wandTip + fwd * 22f;
                }
                AimDirection = (hitPoint - wandTip).normalized;
            }
            AimPoint = hitPoint;

            // 2. Curved 28-point arcane aim arc (gentle upward magic loft that lands dead-on AimPoint!)
            float dist = Vector3.Distance(wandTip, hitPoint);
            float arch = Mathf.Clamp(dist * 0.055f, 0.04f, 0.85f);
            Vector3 mid = (wandTip + hitPoint) * 0.5f + Vector3.up * arch;
            for (int i = 0; i < BeamSegments; i++)
            {
                float t = i / (float)(BeamSegments - 1);
                float omt = 1f - t;
                Vector3 p = omt * omt * wandTip + 2f * omt * t * mid + t * t * hitPoint;
                beamLine.SetPosition(i, p);
            }
            Color beamEndCol = LockedPal ? new Color(1f, 0.88f, 0.28f) : c2;
            beamLine.startColor = Color.Lerp(c1, Color.white, 0.25f);
            beamLine.endColor = beamEndCol;

            // 3. Wand-tip rotating charge mandala
            tipSeal.position = wandTip + fwd * 0.04f;
            tipSeal.rotation = Quaternion.LookRotation(fwd) * Quaternion.Euler(90f, Time.time * 145f, 0f);
            tipMpb.SetColor(TintId, c1); tipMpb.SetColor(Tint2Id, c2);
            tipSealMr.SetPropertyBlock(tipMpb);

            // 4. 3D Ground/Surface AOE Impact Reticle
            Vector3 groundPt = LockedPal ? LockedPal.transform.position + Vector3.up * 0.06f : hitPoint + hitNormal * 0.05f;
            groundReticle.position = groundPt;
            groundReticle.rotation = Quaternion.FromToRotation(Vector3.up, hitNormal);
            float rScale = Mathf.Clamp(aoeRadius, 0.85f, 3.2f) * (1f + Mathf.Sin(Time.time * 5f) * 0.04f);
            groundRingMr.transform.localScale = Vector3.one * rScale;
            groundRingMr.transform.Rotate(Vector3.up, 72f * dt, Space.Self);
            groundInnerMr.transform.Rotate(Vector3.up, -135f * dt, Space.Self);
            ringMpb.SetColor(TintId, LockedPal ? new Color(1f, 0.82f, 0.22f) : c1);
            ringMpb.SetColor(Tint2Id, c2);
            groundRingMr.SetPropertyBlock(ringMpb);
            innerMpb.SetColor(TintId, Color.white);
            innerMpb.SetColor(Tint2Id, c1);
            groundInnerMr.SetPropertyBlock(innerMpb);
            if (groundBeacon) groundBeacon.gameObject.SetActive(!LockedPal);

            // 5. Magnetic Lock-On Diamond Bracket around target Palworld Boss/Mob!
            if (LockedPal)
            {
                lockBracket.gameObject.SetActive(true);
                lockBracket.position = LockedPal.CenterWorld;
                Vector3 lookDir = eye ? (LockedPal.CenterWorld - eye.position) : AimDirection;
                if (lookDir.sqrMagnitude > 0.001f)
                    lockBracket.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                float bracketSize = Mathf.Clamp(LockedPal.baseScale * 0.48f, 0.65f, 2.65f);
                lockBracket.localScale = Vector3.one * bracketSize;
                float spin = Time.time * 95f;
                for (int i = 0; i < lockCorners.Length; i++)
                {
                    float ang = (i * 90f + 45f + spin) * Mathf.Deg2Rad;
                    lockCorners[i].transform.localPosition = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f) * 0.68f;
                    lockCorners[i].transform.localRotation = Quaternion.Euler(0f, 0f, i * 90f + 90f + spin);
                }
                int react = Affinities.Reaction(spellKind, LockedPal.affinity);
                Color col = react > 0 ? new Color(1f, 0.86f, 0.18f) : (react < 0 ? new Color(0.65f, 0.78f, 1f) : new Color(0.32f, 0.96f, 1f));
                lockMpb.SetColor("_BaseColor", col);
                foreach (var c in lockCorners) c.SetPropertyBlock(lockMpb);
                if (lockLabel)
                {
                    string tag = react > 0 ? "【属性克制暴击！】" : (react < 0 ? "【元素抵抗】" : "【已锁定】");
                    lockLabel.color = col;
                    lockLabel.text = $"◎ {LockedPal.speciesName} · {dist:F1}m\n{tag}";
                }
            }
            else
            {
                lockBracket.gameObject.SetActive(false);
            }
        }

        /// <summary>编辑态 1080p 截图演示：直接从魔杖尖端拉出弧形奥术准星光束、地面 AOE 法阵并磁吸锁定前方巨型帕鲁 Boss！</summary>
        public void ShowcaseLockOnto(Vector3 wandTip, Vector3 eyePos, PalCreatureAgent target, Color c1, Color c2, int spellKind)
        {
            if (!target) return;
            var eyeGo = new GameObject("TmpEye");
            eyeGo.transform.position = eyePos;
            Vector3 dir = (target.CenterWorld - wandTip).normalized;
            UpdateReticle(wandTip, dir, eyeGo.transform, true, c1, c2, spellKind, 1.85f, 0.016f);
            // Force exact lock onto target even in EditMode where OnEnable list may not be populated
            LockedPal = target;
            AimPoint = target.CenterWorld;
            AimDirection = dir;
            float dist = Vector3.Distance(wandTip, AimPoint);
            float arch = Mathf.Clamp(dist * 0.055f, 0.04f, 0.85f);
            Vector3 mid = (wandTip + AimPoint) * 0.5f + Vector3.up * arch;
            for (int i = 0; i < BeamSegments; i++)
            {
                float t = i / (float)(BeamSegments - 1);
                float omt = 1f - t;
                beamLine.SetPosition(i, omt * omt * wandTip + 2f * omt * t * mid + t * t * AimPoint);
            }
            groundReticle.position = target.transform.position + Vector3.up * 0.08f;
            groundReticle.rotation = Quaternion.identity;
            groundRingMr.transform.localScale = Vector3.one * 2.1f;
            lockBracket.gameObject.SetActive(true);
            lockBracket.position = target.CenterWorld;
            lockBracket.rotation = Quaternion.LookRotation((target.CenterWorld - eyePos).normalized, Vector3.up);
            lockBracket.localScale = Vector3.one * Mathf.Clamp(target.baseScale * 0.44f, 0.7f, 2.3f);
            if (lockLabel) lockLabel.text = $"◎ 锁定：{target.speciesName} · {dist:F1}m\n【属性克制暴击！】";
            DestroyImmediate(eyeGo);
        }
    }
}
