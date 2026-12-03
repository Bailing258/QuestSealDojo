using System.Collections.Generic;
using QuestSealDojo;
using UnityEditor.Build;
using UnityEngine;

public static class WandChecks
{
    static readonly Vector2[] Triangle =
    {
        new Vector2(1f, 0f),
        new Vector2(-.5f, .8660254f),
        new Vector2(-.5f, -.8660254f)
    };

    static readonly Vector2[] Square =
    {
        new Vector2(1f, 0f),
        new Vector2(0f, 1f),
        new Vector2(-1f, 0f),
        new Vector2(0f, -1f)
    };

    static readonly Vector2[] Zigzag =
    {
        new Vector2(.72f, 1f),
        new Vector2(.13f, .43f),
        new Vector2(.84f, .55f),
        new Vector2(.24f, 0f)
    };

    static readonly Vector2[] Circle = BuildCircle(48);

    public static void Verify()
    {
        VerifyRuneShapes();
        VerifyFallbacks();
        VerifyRecipeMixes();
        Debug.Log("Wand checks passed: dense transformed and reversed rune shapes, dot/line/scribble fallbacks, " +
                  "Water+Fire in both orders, and 250 deterministic order-independent recipe mixes.");
    }

    static Vector2[] BuildCircle(int points)
    {
        var circle = new Vector2[points];
        for (int i = 0; i < points; i++)
        {
            float angle = 2f * Mathf.PI * i / points;
            circle[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }
        return circle;
    }

    static List<Vector3> DenseStroke(Vector2[] controls, bool closed, int perSegment,
        Quaternion rotation, Vector3 offset, float scale, bool reverse)
    {
        var stroke = new List<Vector3>();
        int segments = closed ? controls.Length : controls.Length - 1;
        for (int segment = 0; segment < segments; segment++)
        {
            Vector2 a = controls[segment];
            Vector2 b = controls[(segment + 1) % controls.Length];
            for (int step = 0; step < perSegment; step++)
            {
                Vector2 point = Vector2.Lerp(a, b, step / (float)perSegment);
                stroke.Add(rotation * (new Vector3(point.x, point.y, 0f) * scale) + offset);
            }
        }

        Vector2 last = closed ? controls[0] : controls[controls.Length - 1];
        stroke.Add(rotation * (new Vector3(last.x, last.y, 0f) * scale) + offset);
        if (reverse) stroke.Reverse();
        return stroke;
    }

    static void VerifyRuneShapes()
    {
        CheckShape("triangle", Triangle, true, Glyph.Earth);
        CheckShape("circle", Circle, true, Glyph.Water);
        CheckShape("square", Square, true, Glyph.Wind);
        CheckShape("zigzag", Zigzag, false, Glyph.Fire);
    }

    static void CheckShape(string shape, Vector2[] controls, bool closed, Glyph expected)
    {
        string[] transformNames = { "identity", "z-rotation", "three-dimensional rotation" };
        Quaternion[] rotations =
        {
            Quaternion.identity,
            Quaternion.Euler(0f, 0f, 53f),
            Quaternion.Euler(31f, -47f, 112f)
        };
        Vector3[] offsets =
        {
            Vector3.zero,
            new Vector3(.35f, -.7f, .9f),
            new Vector3(-1.2f, .6f, -.4f)
        };
        float[] scales = { 1f, .7f, 1.3f };

        for (int transform = 0; transform < rotations.Length; transform++)
        {
            for (int direction = 0; direction < 2; direction++)
            {
                bool reverse = direction == 1;
                var stroke = DenseStroke(controls, closed, 32, rotations[transform], offsets[transform], scales[transform], reverse);
                Glyph actual = WandRunes.Read(stroke);
                Check(actual == expected,
                    "Dense " + shape + " under " + transformNames[transform] + (reverse ? " and reversed" : "") +
                    " should read " + expected + ", but read " + actual + " (" + stroke.Count + " points).");
            }
        }
    }

    static void VerifyFallbacks()
    {
        var dot = new List<Vector3>();
        for (int i = 0; i < 12; i++)
        {
            float angle = i * .6f;
            dot.Add(new Vector3(Mathf.Cos(angle) * .012f, Mathf.Sin(angle) * .012f, Mathf.Sin(angle * 1.7f) * .006f));
        }
        Glyph dotGlyph = WandRunes.Read(dot);
        Check(dotGlyph == Glyph.Wild, "A dot stroke should fall back to Wild, but read " + dotGlyph + ".");

        var straight = new List<Vector3>();
        for (int i = 0; i < 80; i++) straight.Add(new Vector3(0f, 0f, i / 79f));
        Glyph straightGlyph = WandRunes.Read(straight);
        Check(straightGlyph == Glyph.Wild, "A straight stroke should fall back to Wild, but read " + straightGlyph + ".");

        var scribble = new List<Vector3>();
        var rng = new System.Random(424242);
        for (int i = 0; i < 72; i++)
        {
            float t = i / 71f;
            float x = t * 3f + (float)(rng.NextDouble() - .5) * 1.1f;
            float y = Mathf.Sin(t * 19.7f) * 1.1f + (float)(rng.NextDouble() - .5) * .8f;
            scribble.Add(new Vector3(x, y, 0f));
        }
        Glyph scribbleGlyph = WandRunes.Read(scribble);
        Check(scribbleGlyph == Glyph.Wild, "An unstructured scribble should fall back to Wild, but read " + scribbleGlyph + ".");
    }

    static void VerifyRecipeMixes()
    {
        var waterFire = new WandRecipe();
        waterFire.Add(Glyph.Water);
        waterFire.Add(Glyph.Fire);
        Check(waterFire.Count == 2, "Water+Fire recipe should contain 2 glyphs, but contained " + waterFire.Count + ".");
        var waterFireMix = waterFire.Mix();
        ValidateMix(waterFireMix, "Water+Fire");
        Check(waterFireMix.kind == 9, "Water+Fire should mix to kind 9, but mixed to " + waterFireMix.kind + ".");

        var fireWater = new WandRecipe();
        fireWater.Add(Glyph.Fire);
        fireWater.Add(Glyph.Water);
        Check(fireWater.Count == 2, "Fire+Water recipe should contain 2 glyphs, but contained " + fireWater.Count + ".");
        var fireWaterMix = fireWater.Mix();
        ValidateMix(fireWaterMix, "Fire+Water");
        Check(fireWaterMix.kind == 9, "Fire+Water should mix to kind 9, but mixed to " + fireWaterMix.kind + ".");

        for (int seed = 1; seed <= 250; seed++)
        {
            var rng = new System.Random(seed);
            int length = rng.Next(1, 17);
            var sequence = new List<Glyph>(length);
            for (int i = 0; i < length; i++) sequence.Add((Glyph)rng.Next(5));

            var recipe = new WandRecipe();
            foreach (Glyph glyph in sequence) recipe.Add(glyph);
            Check(recipe.Count == length,
                "Seed " + seed + " recipe should contain " + length + " glyphs, but contained " + recipe.Count + ".");

            SpellMix first = recipe.Mix();
            SpellMix second = recipe.Mix();
            ValidateMix(first, "seed " + seed + " original sequence");
            Check(Same(first, second),
                "Seed " + seed + " mix is not deterministic: " + Describe(first) + " then " + Describe(second) + ".");

            var permuted = new List<Glyph>(sequence);
            for (int i = permuted.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                Glyph swap = permuted[i];
                permuted[i] = permuted[j];
                permuted[j] = swap;
            }

            var permutedRecipe = new WandRecipe();
            foreach (Glyph glyph in permuted) permutedRecipe.Add(glyph);
            SpellMix permutedMix = permutedRecipe.Mix();
            ValidateMix(permutedMix, "seed " + seed + " permuted sequence");
            Check(Same(first, permutedMix),
                "Seed " + seed + " changed mix when glyph order was permuted: " + Describe(first) + " versus " + Describe(permutedMix) + ".");
        }
    }

    static void ValidateMix(SpellMix mix, string context)
    {
        Check(mix.kind >= 1 && mix.kind <= 11, context + ": kind must be in 1..11, but was " + mix.kind + ".");
        Check(mix.power >= 1 && mix.power <= 3, context + ": power must be in 1..3, but was " + mix.power + ".");
        Check(mix.power != 0, context + ": power must be nonzero, but was " + mix.power + ".");
        Check(!float.IsNaN(mix.power) && !float.IsInfinity(mix.power),
            context + ": power must be finite, but was " + mix.power + ".");
        Check(mix.weave >= 0 && mix.weave <= 255, context + ": weave must be a byte, but was " + mix.weave + ".");
        Check(!float.IsNaN(mix.weave) && !float.IsInfinity(mix.weave),
            context + ": weave must be finite, but was " + mix.weave + ".");

        Color tint = mix.Tint;
        Check(IsUnit(tint.r) && IsUnit(tint.g) && IsUnit(tint.b) && IsUnit(tint.a),
            context + ": tint must be finite with components in 0..1, but was (" +
            tint.r + ", " + tint.g + ", " + tint.b + ", " + tint.a + ").");
        Check(!string.IsNullOrEmpty(mix.Name), context + ": spell name must not be empty.");
    }

    static bool IsUnit(float value)
    {
        return value >= 0f && value <= 1f && !float.IsNaN(value) && !float.IsInfinity(value);
    }

    static bool Same(SpellMix a, SpellMix b)
    {
        return a.kind == b.kind && a.power == b.power && a.weave == b.weave;
    }

    static string Describe(SpellMix mix)
    {
        return "kind=" + mix.kind + ", power=" + mix.power + ", weave=" + mix.weave;
    }

    static void Check(bool condition, string message)
    {
        if (!condition) throw new BuildFailedException("Wand check failed: " + message);
    }
}
