#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using QuestSealDojo;
using Object = UnityEngine.Object;

/// <summary>
/// Headless/in-editor VR gesture-casting video capture for QuestSealDojo.
/// Drives real WandRunes + ArcaneBook gesture recognition inside FirelightCloister
/// and records a 3-sequence showcase:
///   1. Lightning stroke -> Glyph.Fire -> Molten Fireball
///   2. Circle stroke -> Glyph.Water -> Tidal Orb
///   3. Lightning + S-curve combo -> Fire + Dragon Form -> Blazing Fire Dragon
/// </summary>
[InitializeOnLoad]
public static class GestureCastCapture
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    const int Rate = 30;
    const int Width = 1280;
    const int Height = 720;

    static string outputDir;
    static Camera cam;
    static RenderTexture rt;
    static Texture2D pixels;
    static Transform wand;
    static WandPlay play;
    static SpellFlow charge;
    static Vector3 origin, target;
    static Material glowMat;
    static LineRenderer activeCore, activeHalo;
    static readonly List<LineRenderer> lockedLines = new List<LineRenderer>();

    static int beatIndex;
    static int beatFrame;
    static int totalFrame;
    static int lastTick = -1;
    static int initWait;
    static bool recording;

    static List<Vector3> strokeA;
    static List<Vector3> strokeB;
    static bool strokeADone;
    static bool strokeBDone;
    static bool castDone;
    static bool hitSeen;

    static readonly Vector2[] Zigzag2D =
    {
        new Vector2(0.72f, 1.00f),
        new Vector2(0.13f, 0.43f),
        new Vector2(0.84f, 0.55f),
        new Vector2(0.24f, 0.00f)
    };

    static GestureCastCapture()
    {
        EditorApplication.update += Tick;
    }

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Coop/WandPrairie.unity");
        var stone = Resources.Load<Shader>("Firelight/FirelightSurface");
        if (!stone || ShaderUtil.ShaderHasError(stone) || !stone.isSupported)
            throw new Exception("FirelightSurface shader unavailable");
        SessionState.SetBool("GestureCastCapture", true);
        EditorApplication.isPlaying = true;
    }

    static void Setup()
    {
        play = Object.FindFirstObjectByType<WandPlay>();
        if (!play) throw new Exception("WandPlay not found");
        var head = play.rig.centerEyeAnchor;
        typeof(WandPlay).GetMethod("EnterCloister", Private).Invoke(play, new object[] { head });

        origin = Object.FindFirstObjectByType<FirelightCloister>().transform.position;
        foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            c.enabled = false;
            c.tag = "Untagged";
        }
        foreach (var ui in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            ui.enabled = false;

        cam = new GameObject("GestureReviewCam").AddComponent<Camera>();
        cam.tag = "MainCamera";
        var uac = cam.GetUniversalAdditionalCameraData();
        uac.allowXRRendering = false;
        uac.requiresColorOption = CameraOverrideOption.On;
        uac.renderPostProcessing = false;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.065f, 0.085f, 0.12f);
        cam.fieldOfView = 50f;
        cam.nearClipPlane = 0.025f;
        cam.farClipPlane = 26f;

        rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        rt.Create();
        cam.targetTexture = rt;
        cam.aspect = (float)Width / Height;
        pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        cam.enabled = true;

        wand = WandPlay.CreateWand(null, play);
        charge = SpellFlow.Create(wand, SpellFlow.Stage.Charge, 4, 0);
        charge.EnableWandLighting();
        charge.transform.localPosition = Vector3.forward * WandPlay.TipOffset;
        charge.transform.localScale = Vector3.one * 0.086f;

        target = origin + new Vector3(1.02f, 1.66f, 5.90f);

        // Build luminous additive material for mid-air glowing rune trails
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (!shader) shader = Shader.Find("Universal Render Pipeline/Unlit");
        glowMat = shader ? new Material(shader) { hideFlags = HideFlags.DontSave } : play.ink;
        if (shader)
        {
            glowMat.SetFloat("_Surface", 1f);
            glowMat.SetFloat("_Blend", 2f); // Additive
            glowMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            glowMat.SetInt("_DstBlend", (int)BlendMode.One);
            glowMat.SetInt("_ZWrite", 0);
            glowMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glowMat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            glowMat.renderQueue = (int)RenderQueue.Transparent + 10;
            glowMat.SetColor("_BaseColor", Color.white);
        }

        activeCore = MakeLine("ActiveRuneCore", 0.0085f);
        activeHalo = MakeLine("ActiveRuneHalo", 0.026f);

        outputDir = Environment.GetEnvironmentVariable("DOJO_GESTURE_SHOTS");
        if (string.IsNullOrEmpty(outputDir))
            outputDir = @"C:\Users\14056\Documents\Codex\2026-12-03\re\outputs\gesture_frames";
        Directory.CreateDirectory(outputDir);

        Physics.SyncTransforms();
        Time.captureDeltaTime = 1f / Rate;
        beatIndex = 0;
        totalFrame = 0;
        BeginBeat(0);
        recording = true;
        Debug.Log("GESTURE_CAPTURE_READY output=" + outputDir + " gpu=" + SystemInfo.graphicsDeviceName);
    }

    static LineRenderer MakeLine(string name, float width)
    {
        var go = new GameObject(name);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.widthMultiplier = width;
        lr.sharedMaterial = glowMat;
        lr.numCapVertices = 6;
        lr.numCornerVertices = 4;
        lr.shadowCastingMode = ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.positionCount = 0;
        return lr;
    }

    static void SetLineColor(LineRenderer lr, Color color, float alpha)
    {
        var c = new Color(color.r, color.g, color.b, alpha);
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
            new[] { new GradientAlphaKey(alpha * 0.72f, 0f), new GradientAlphaKey(alpha, 0.5f), new GradientAlphaKey(alpha, 1f) }
        );
        lr.colorGradient = grad;
        var mpb = new MaterialPropertyBlock();
        mpb.SetColor("_BaseColor", c);
        lr.SetPropertyBlock(mpb);
    }

    static void ClearLockedLines()
    {
        foreach (var l in lockedLines)
            if (l) Object.Destroy(l.gameObject);
        lockedLines.Clear();
        if (activeCore) activeCore.positionCount = 0;
        if (activeHalo) activeHalo.positionCount = 0;
    }

    static void LockStroke(List<Vector3> pts, Color tint)
    {
        var core = MakeLine("LockedCore", 0.0095f);
        core.positionCount = pts.Count;
        core.SetPositions(pts.ToArray());
        SetLineColor(core, Color.Lerp(tint, Color.white, 0.65f), 0.98f);
        lockedLines.Add(core);

        var halo = MakeLine("LockedHalo", 0.032f);
        halo.positionCount = pts.Count;
        halo.SetPositions(pts.ToArray());
        SetLineColor(halo, tint, 0.55f);
        lockedLines.Add(halo);

        activeCore.positionCount = 0;
        activeHalo.positionCount = 0;
    }

    static List<Vector3> BuildZigzag(Vector3 center, float scale)
    {
        // Center the zigzag nicely around center in the camera-facing XY plane
        var pts = new List<Vector3>();
        Vector2 mid = new Vector2(0.485f, 0.50f);
        int perSeg = 22;
        for (int s = 0; s < Zigzag2D.Length - 1; s++)
        {
            for (int i = 0; i < perSeg; i++)
            {
                Vector2 p = Vector2.Lerp(Zigzag2D[s], Zigzag2D[s + 1], i / (float)perSeg) - mid;
                pts.Add(center + new Vector3(p.x * scale, p.y * scale, 0f));
            }
        }
        Vector2 end = Zigzag2D[Zigzag2D.Length - 1] - mid;
        pts.Add(center + new Vector3(end.x * scale, end.y * scale, 0f));
        return pts;
    }

    static List<Vector3> BuildCircle(Vector3 center, float radius)
    {
        var pts = new List<Vector3>();
        int n = 64;
        for (int i = 0; i <= n; i++)
        {
            float a = Mathf.PI * 0.5f - 2f * Mathf.PI * i / n;
            pts.Add(center + new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
        }
        return pts;
    }

    static List<Vector3> BuildDragonS(Vector3 center, float scale)
    {
        var pts = new List<Vector3>();
        int n = 64;
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            // Matches ArcaneBook.MakeSnake(): (-0.07*sin(2pi*t), 0.12*(1-2t), 0)
            pts.Add(center + new Vector3(-0.07f * Mathf.Sin(2f * Mathf.PI * t) * scale, 0.12f * (1f - 2f * t) * scale, 0f));
        }
        return pts;
    }

    static Vector3 SamplePolyline(List<Vector3> pts, float u, out int countIncluded)
    {
        u = Mathf.Clamp01(u);
        float f = u * (pts.Count - 1);
        int idx = Mathf.FloorToInt(f);
        int next = Mathf.Min(idx + 1, pts.Count - 1);
        countIncluded = Mathf.Clamp(idx + 1, 1, pts.Count);
        return Vector3.Lerp(pts[idx], pts[next], f - idx);
    }

    static void BeginBeat(int idx)
    {
        ClearLockedLines();
        beatFrame = 0;
        strokeADone = false;
        strokeBDone = false;
        castDone = false;
        hitSeen = false;

        Vector3 planeCenter = origin + new Vector3(0.03f, 1.54f, 0.68f);
        if (idx == 0)
        {
            // Beat 1: Fire Lightning Rune -> Fireball
            strokeA = BuildZigzag(planeCenter, 0.30f);
            strokeB = null;
            charge.SetElement(4, 0);
        }
        else if (idx == 1)
        {
            // Beat 2: Water Circle Rune -> Tidal Water Orb
            strokeA = BuildCircle(planeCenter + new Vector3(0.01f, 0.01f, 0f), 0.145f);
            strokeB = null;
            charge.SetElement(2, 0);
        }
        else
        {
            // Beat 3: Dual-Gesture Fire Lightning + S-Curve Dragon Form -> Blazing Fire Dragon
            strokeA = BuildZigzag(planeCenter + new Vector3(-0.115f, 0.01f, 0.01f), 0.25f);
            strokeB = BuildDragonS(planeCenter + new Vector3(0.125f, 0.01f, 0.01f), 1.25f);
            charge.SetElement(4, 17);
        }
    }

    static void Tick()
    {
        if (!SessionState.GetBool("GestureCastCapture", false) || !EditorApplication.isPlaying || EditorApplication.isCompiling)
            return;
        if (Time.frameCount == lastTick) return;
        lastTick = Time.frameCount;
        try
        {
            if (!recording)
            {
                if (++initWait > 8) Setup();
                return;
            }
            RenderFrame();
        }
        catch (Exception e)
        {
            Debug.LogError("GESTURE_CAPTURE_ERROR: " + e);
            SessionState.SetBool("GestureCastCapture", false);
            Time.captureDeltaTime = 0;
            EditorApplication.Exit(23);
        }
    }

    static Color BeatColor(int idx, bool secondStroke)
    {
        if (idx == 0) return new Color(1.00f, 0.42f, 0.08f);
        if (idx == 1) return new Color(0.18f, 0.82f, 1.00f);
        return secondStroke ? new Color(1.00f, 0.82f, 0.22f) : new Color(1.00f, 0.34f, 0.06f);
    }

    static void UpdateActiveTrail(List<Vector3> pts, float u, Color tint)
    {
        Vector3 head = SamplePolyline(pts, u, out int cnt);
        var arr = new Vector3[cnt + 1];
        for (int i = 0; i < cnt; i++) arr[i] = pts[i];
        arr[cnt] = head;

        activeCore.positionCount = arr.Length;
        activeCore.SetPositions(arr);
        SetLineColor(activeCore, Color.Lerp(tint, Color.white, 0.72f), 1.0f);

        activeHalo.positionCount = arr.Length;
        activeHalo.SetPositions(arr);
        SetLineColor(activeHalo, tint, 0.58f);

        // Emit crisp sparks from moving wand nib
        if (play && play.encounter && play.encounter.effects && (beatFrame % 2 == 0))
        {
            Vector3 drift = new Vector3(Mathf.Sin(totalFrame * 1.7f) * 0.14f, 0.24f, -0.06f);
            play.encounter.effects.WandParticle(head, drift, Color.Lerp(tint, Color.white, 0.35f), 0.022f, 0.36f, false, totalFrame * 27f);
        }
    }

    static void FadeLockedLines(float alphaScale)
    {
        for (int i = 0; i < lockedLines.Count; i++)
        {
            var lr = lockedLines[i];
            if (!lr) continue;
            bool isCore = (i % 2 == 0);
            bool isSecond = (i >= 2);
            Color baseCol = BeatColor(beatIndex, isSecond);
            Color c = isCore ? Color.Lerp(baseCol, Color.white, 0.65f) : baseCol;
            SetLineColor(lr, c, (isCore ? 0.98f : 0.55f) * alphaScale);
        }
    }

    static void RenderFrame()
    {
        float t = (float)beatFrame / Rate;
        bool isCombo = (beatIndex == 2);
        int beatDurationFrames = isCombo ? 174 : 132; // Beat 0: 4.4s, Beat 1: 4.4s, Beat 2: 5.8s (Total ~14.6s)

        // Timing markers (seconds)
        float drawAStart = 0.20f;
        float drawAEnd = isCombo ? 1.15f : 1.35f;
        float drawBStart = 1.32f;
        float drawBEnd = 2.25f;
        float aimStart = isCombo ? 2.40f : 1.62f;
        float castTime = isCombo ? 2.95f : 2.15f;

        Vector3 restTip = origin + new Vector3(0.09f, 1.46f, 0.56f);
        Vector3 aimTip = origin + new Vector3(0.05f, 1.50f, 0.58f);
        Vector3 handAnchor = origin + new Vector3(0.24f, 1.24f, 0.31f);

        Vector3 tip = restTip;
        float chargeLevel = 0.28f;

        if (t < drawAStart)
        {
            float p = Mathf.SmoothStep(0f, 1f, t / drawAStart);
            tip = Vector3.Lerp(restTip, strokeA[0], p);
            chargeLevel = Mathf.Lerp(0.18f, 0.55f, p);
        }
        else if (t <= drawAEnd)
        {
            float u = Mathf.SmoothStep(0f, 1f, (t - drawAStart) / (drawAEnd - drawAStart));
            tip = SamplePolyline(strokeA, u, out _);
            UpdateActiveTrail(strokeA, u, BeatColor(beatIndex, false));
            chargeLevel = 0.72f;
        }
        else
        {
            if (!strokeADone)
            {
                strokeADone = true;
                Glyph recognized = WandRunes.Read(strokeA);
                Glyph expected = (beatIndex == 1) ? Glyph.Water : Glyph.Fire;
                if (recognized != expected)
                    throw new Exception($"Beat {beatIndex} StrokeA expected {expected}, got {recognized}");
                LockStroke(strokeA, BeatColor(beatIndex, false));
                Vector3 cA = (strokeA[0] + strokeA[strokeA.Count / 2]) * 0.5f;
                play.encounter.effects.Pulse(cA, Vector3.forward, 0.20f);
                Debug.Log($"GESTURE_RECOGNIZED beat={beatIndex} stroke=A glyph={recognized}");
            }

            if (isCombo && t < drawBStart)
            {
                float p = Mathf.SmoothStep(0f, 1f, (t - drawAEnd) / (drawBStart - drawAEnd));
                tip = Vector3.Lerp(strokeA[strokeA.Count - 1], strokeB[0], p);
                chargeLevel = 0.85f;
            }
            else if (isCombo && t <= drawBEnd)
            {
                float u = Mathf.SmoothStep(0f, 1f, (t - drawBStart) / (drawBEnd - drawBStart));
                tip = SamplePolyline(strokeB, u, out _);
                UpdateActiveTrail(strokeB, u, BeatColor(beatIndex, true));
                chargeLevel = 0.92f;
            }
            else
            {
                if (isCombo && !strokeBDone)
                {
                    strokeBDone = true;
                    var sig = ArcaneBook.Signature(strokeB, Vector3.right, Vector3.up);
                    int form = ArcaneBook.Form(sig);
                    if (form != SpellForms.Dragon)
                        throw new Exception($"Beat 2 StrokeB expected Dragon form (1), got {form}");
                    LockStroke(strokeB, BeatColor(beatIndex, true));
                    Vector3 cB = (strokeB[0] + strokeB[strokeB.Count / 2]) * 0.5f;
                    play.encounter.effects.Pulse(cB, Vector3.forward, 0.26f);
                    Debug.Log($"GESTURE_RECOGNIZED beat=2 stroke=B form=Dragon({form})");
                }

                Vector3 lastDrawn = isCombo ? strokeB[strokeB.Count - 1] : strokeA[strokeA.Count - 1];
                float toAim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(aimStart - 0.15f, castTime - 0.12f, t));
                tip = Vector3.Lerp(lastDrawn, aimTip, toAim);

                // Subtle cast recoil after launch
                float recoil = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(castTime, castTime + 0.14f, t))
                             * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(castTime + 0.14f, castTime + 0.50f, t)));
                tip += new Vector3(0.01f, 0.035f, -0.055f) * recoil;

                // Hold full elemental charge until launch, then release
                chargeLevel = t < castTime
                    ? 1.0f
                    : Mathf.Lerp(1.0f, 0.25f, Mathf.InverseLerp(castTime, castTime + 0.35f, t));

                // Fade locked runes gracefully right after cast
                float runeAlpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(castTime + 0.05f, castTime + 0.55f, t));
                FadeLockedLines(runeAlpha);
            }
        }

        // Compute realistic wrist/wand orientation from ergonomic right-hand anchor to nib
        Vector3 drawDir = (tip - handAnchor).normalized;
        Vector3 aimDir = (target - tip).normalized;
        float aimBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(aimStart, castTime - 0.06f, t));
        Vector3 wandDir = Vector3.Slerp(drawDir, aimDir, aimBlend).normalized;
        wand.SetPositionAndRotation(tip - wandDir * WandPlay.TipOffset, Quaternion.LookRotation(wandDir));

        charge.Sample(totalFrame / (float)Rate + 0.65f, chargeLevel);

        // Fire the real in-game spell right at castTime
        if (!castDone && t >= castTime)
        {
            castDone = true;
            int spellId = (beatIndex == 0) ? 3 : (beatIndex == 1) ? 1 : 13;
            var def = GrimoireRegistry.Get(spellId);
            var spec = def.ToVfxSpec();
            spec.practiceElement = true;
            var mix = def.ToSpellMix();
            play.encounter.CastSpec(mix, spec, def.damageMultiplier, tip, aimDir);
            Debug.Log($"GESTURE_CAST beat={beatIndex} spell={def.name} element={spec.primaryElement} field={spec.fieldMagic}");
        }

        if (!hitSeen && castDone && Object.FindFirstObjectByType<SpellImpactEffects>() != null)
        {
            hitSeen = true;
            Debug.Log($"GESTURE_HIT beat={beatIndex} beatFrame={beatFrame}");
        }

        // Smooth VR first-person camera framing
        float sway = Mathf.Sin(totalFrame / (float)Rate * 1.15f);
        Vector3 camPos = origin + new Vector3(-0.02f + 0.018f * sway, 1.60f + 0.008f * sway, -0.04f);
        Vector3 baseLook = origin + new Vector3(0.32f, 1.56f, 3.60f);
        Vector3 aimLook = Vector3.Lerp(origin + new Vector3(0.55f, 1.62f, 5.40f), target, 0.55f);
        float lookFollow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(aimStart, castTime + 0.35f, t));
        Vector3 lookTarget = Vector3.Lerp(baseLook, aimLook, lookFollow);

        // Slight focus follow toward active rune while drawing
        if (t < aimStart)
            lookTarget = Vector3.Lerp(lookTarget, tip + Vector3.forward * 2.2f, 0.22f);

        cam.transform.position = camPos;
        cam.transform.rotation = Quaternion.LookRotation((lookTarget - camPos).normalized);
        float targetFov = isCombo && t >= castTime ? 60f : 50f;
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, 0.14f);

        RenderPipeline.SubmitRenderRequest(cam, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
        RenderTexture.active = rt;
        pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
        pixels.Apply();
        File.WriteAllBytes(Path.Combine(outputDir, $"frame-{totalFrame:D4}.jpg"), pixels.EncodeToJPG(93));
        RenderTexture.active = null;

        beatFrame++;
        totalFrame++;

        if (beatFrame >= beatDurationFrames)
        {
            beatIndex++;
            if (beatIndex >= 3)
            {
                Debug.Log($"GESTURE_CAPTURE_DONE totalFrames={totalFrame}");
                SessionState.SetBool("GestureCastCapture", false);
                Time.captureDeltaTime = 0;
                EditorApplication.Exit(0);
                return;
            }
            BeginBeat(beatIndex);
        }
    }
}
#endif
