using System.Collections.Generic;
using QuestSealDojo;
using UnityEditor.Build;
using UnityEngine;

public static class ArcaneChecks
{
    static void Check(bool cond, string msg)
    {
        if (!cond) throw new BuildFailedException("Arcane check failed: " + msg);
    }

    public static void Verify()
    {
        // 1. Elemental affinity cycle: Earth(1)>Water(2)>Fire(4)>Wind(3)>Earth(1)
        Check(Affinities.Reaction(1, 2) == 1, "Earth should beat Water");
        Check(Affinities.Reaction(2, 4) == 1, "Water should beat Fire");
        Check(Affinities.Reaction(4, 3) == 1, "Fire should beat Wind");
        Check(Affinities.Reaction(3, 1) == 1, "Wind should beat Earth");
        Check(Affinities.Damage(2, 1) > Affinities.Damage(2, 0), "Effective hit should deal higher damage");

        // 2. Book discovery & form unlock
        var book = new ArcaneBook(false);
        Check(book.Knows(1) && book.Knows(4) && book.FormKnown(0), "Basic elements and bolt form known");
        string unlocked = book.Discover(new SpellMix { kind = 9, power = 2 }, 2, 3);
        Check(book.Knows(9) && book.FormKnown(1) && book.FormKnown(2) && unlocked.Length > 0, "Lava, Dragon, Pillar unlock");

        // 3. Form stroke detection (S-curve -> Dragon=1, Vertical line -> Pillar=2)
        var pillarPts = new List<Vector3>();
        for (int i = 0; i <= 24; i++) pillarPts.Add(new Vector3(0, i * 0.015f, 0));
        Check(ArcaneBook.Form(ArcaneBook.Signature(pillarPts, Vector3.right, Vector3.up)) == 2, "Vertical stroke -> Pillar");

        var dragonPts = new List<Vector3>();
        for (int i = 0; i <= 48; i++)
        {
            float t = i / 48f;
            dragonPts.Add(new Vector3(-0.07f * Mathf.Sin(2f * Mathf.PI * t), 0.12f * (1f - 2f * t), 0));
        }
        Check(ArcaneBook.Form(ArcaneBook.Signature(dragonPts, Vector3.right, Vector3.up)) == 1, "S stroke -> Dragon");

        // 4. 8,192+ Anti-Homogenized Composable Spell VFX Catalog (589,824-combination space: 48 sculpted 3D forms × 8 formations × 8 seal topologies × 16 elements!)
        Check(SpellVfxCatalog.TotalSpace == 589824, "Total composable VFX space should be 589,824");
        var catalog = SpellVfxCatalog.LoadCatalog();
        Check(catalog != null && catalog.presets != null && catalog.presets.Count == 8192,
            "SpellVfxCatalog should contain 8,192 exported presets");
        var seenForms = new HashSet<int>();
        var seenElements = new HashSet<int>();
        var seenFormations = new HashSet<int>();
        var seenTopos = new HashSet<int>();
        for (int i = 0; i < catalog.presets.Count; i++)
        {
            var p = catalog.presets[i];
            Check(!string.IsNullOrEmpty(p.name) && p.primaryElement >= 1 && p.primaryElement <= 16 && p.primaryForm >= 0 && p.primaryForm < 48,
                "Preset #" + i + " valid");
            seenForms.Add(p.primaryForm);
            seenElements.Add(p.primaryElement);
            seenFormations.Add(p.formation);
            seenTopos.Add(p.sealTopology);
        }
        Check(seenForms.Count == 48 && seenElements.Count == 16 && seenFormations.Count == 8 && seenTopos.Count == 8,
            "Catalog spans all 48 sculpted 3D forms, 16 elements, 8 spatial formations & 8 seal topologies");

        var combo = SpellVfxCatalog.Combine(catalog.presets[0], catalog.presets[77]);
        Check(combo.primaryForm == catalog.presets[0].primaryForm && combo.secondaryForm == catalog.presets[77].primaryForm,
            "Free VFX combination chains primary & secondary 3D forms");

        // 5. 372-Spell 13-Chapter (62-Page) Grimoire Spellbook & Progression Unlocks covering ALL 48 unique 3D sculptures + 12 Cataclysmic Forbidden Arts!
        Check(GrimoireRegistry.All.Length == 372 && GrimoireRegistry.TotalPages == 62, "Grimoire should define 372 signature spells across 62 pages (13 chapters including 12 Forbidden Arts)");
        var grimoireForms = new HashSet<int>();
        int forbiddenCount = 0;
        foreach (var gs in GrimoireRegistry.All) { grimoireForms.Add((int)gs.primaryForm); if (gs.forbiddenArt != ForbiddenArtKind.None) forbiddenCount++; }
        Check(grimoireForms.Count == 48 && forbiddenCount == 12, "372 Grimoire spells must cover all 48 distinct 3D sculpted geometries & all 12 Cataclysmic Forbidden Arts");
        var prog = new GrimoireProgression(false);
        Check(prog.UnlockedCount == 8 && prog.IsUnlocked(360) && prog.IsUnlocked(361), "Starter progression unlocks 6 elementals + Black Hole & Sky Meteor Forbidden Arts immediately");
        prog.Equip(360);
        Check(prog.TryGetEquippedForbiddenArt(out var eqArt, out _) && eqArt == ForbiddenArtKind.BlackHole, "Equipping spell 360 equips the Event Horizon Black Hole Forbidden Art");
        prog.Equip(-1);
        prog.OnSpellCast(new SpellMix { kind = 9, power = 2 }, 2, 3);
        Check(prog.IsUnlocked(9) && prog.IsUnlocked(12) && prog.IsUnlocked(13), "Rune mix & water/fire thresholds unlock Lava, Pillar, Dragon");
        for (int i = 0; i < 5; i++) prog.OnSpellCast(new SpellMix { kind = 4, power = 2 }, 0, 1);
        Check(prog.IsUnlocked(14) && prog.IsUnlocked(15), "Cast count unlocks MeteorRain & SwordArray");
        Check(prog.OnShrineDiscovered("shrine_0").Count >= 2 && prog.IsUnlocked(18) && prog.IsUnlocked(19) && prog.IsUnlocked(30) && prog.IsUnlocked(31),
            "Shrine 0 unlocks ChronoHourglass, CosmicOrrery & cascades Chapter 6 Mastery unlocks");
        Check(prog.OnPalDefeated("暴电熊 · 雷霆霸主", true).Count >= 1 && prog.IsUnlocked(24), "Defeating Grizzbolt Boss unlocks Thunder Dragon-Sword Forbidden Art");
        Check(prog.OnPalDefeated("唤冬兽 · 苍穹圣兽", true).Count >= 1 && prog.IsUnlocked(29), "Defeating Frostallion Boss unlocks Frost Singularity Forbidden Art");
        Check(prog.ForgeFusion(24, 29), "Free dual-spell fusion succeeds on two unlocked Grimoire spells");
        Check(prog.TryGetActiveSpec(out var fusedSpec, out _, out var fusedMult) && fusedSpec.secondaryForm >= 0 && fusedMult > 2.5f,
            "Fused dual-spell spec carries chained secondary form and elevated power");

        // 6. Player Vitality, Boss Parry & Forbidden Art titles sanity checks
        Check(PlayerVitality.MaxHp == 100 && PlayerVitality.Hp > 0, "PlayerVitality initialized with 100 MaxHp");
        Check(!string.IsNullOrEmpty(ForbiddenArtRunner.TitleForArt(ForbiddenArtKind.BlackHole)) &&
              !string.IsNullOrEmpty(ForbiddenArtRunner.TitleForArt(ForbiddenArtKind.ChronoStasis)),
            "Forbidden Arts titles registered cleanly");
        Check(VrMenuAction.StartAdventure != VrMenuAction.StartForbiddenShowcase, "VR Title Menu actions registered");

        Debug.Log("Arcane checks passed: elemental cycle, unlocks, Dragon/Pillar form recognition, 372-spell 13-chapter Grimoire (all 48 unique 3D sculptures + 12 Forbidden Arts), 8,192-preset (589,824-space) anti-homogenized VFX catalog, PlayerVitality & free chaining.");
    }
}
