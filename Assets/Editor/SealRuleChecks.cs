using QuestSealDojo;
using UnityEditor.Build;
using UnityEngine;

internal static class SealRuleChecks
{
    private static FingerShape Finger(bool straight, Vector3 at, Vector3 direction)
    {
        return new FingerShape { BendCosine = straight ? 1 : -0.5f, Base = at,
            Tip = at + direction * (straight ? 0.07f : 0.02f), Direction = direction };
    }

    private static SealHand Hand(float x, bool index, bool middle, bool outer, Vector3 dir)
    {
        var at = new Vector3(x, 0, 0);
        return new SealHand { Palm = at, Axis = Vector3.up, Width = 0.06f, Normal = x < 0 ? Vector3.right : Vector3.left,
            Index = Finger(index, at, dir), Middle = Finger(middle, at, dir),
            Ring = Finger(outer, at, dir), Little = Finger(outer, at, dir) };
    }

    private static void Check(bool value, string name)
    {
        if (!value) throw new BuildFailedException("Seal check failed: " + name);
    }

    public static void Verify()
    {
        var fistL = Hand(-0.03f, false, false, false, Vector3.up);
        var fistR = Hand(0.03f, false, false, false, Vector3.up);
        Check(SealRules.Classify(fistL, fistR) == Seal.Snake, "Snake");
        var downL = fistL; var downR = fistR;
        downL.Axis = downR.Axis = Vector3.down;
        Check(SealRules.Classify(downL, downR) == Seal.Boar, "Boar");
        var fingersL = Hand(-0.02f, true, true, false, Vector3.up);
        var fingersR = Hand(0.02f, true, true, false, Vector3.up);
        Check(SealRules.Classify(fingersL, fistR) == Seal.Rat, "Rat");
        Check(SealRules.Classify(fingersL, fingersR) == Seal.Tiger, "Tiger");
        var horseL = Hand(-0.05f, true, false, false, new Vector3(0.60f, 0.80f, 0f));
        var horseR = Hand(0.05f, true, false, false, new Vector3(-0.60f, 0.80f, 0f));
        Check(SealRules.Classify(horseL, horseR) == Seal.Horse, "Horse");
        var palm = Hand(-0.02f, true, true, true, Vector3.forward);
        palm.Normal = Vector3.down;
        palm.Palm += Vector3.up * 0.04f;
        Check(SealRules.Classify(palm, fistR) == Seal.Dog, "Dog");
        Check(SealRules.Classify(fistR, palm) == Seal.None, "Dog handedness");
        palm.Palm += Vector3.forward;
        Check(SealRules.Classify(palm, fistR) == Seal.None, "Hands apart");
        var state = new SealPracticeState();
        state.Update(true, Seal.Boar, 0);
        state.Update(true, Seal.Boar, .1f);
        Check(state.Step == 0, "Brief pose");
        state.Update(true, Seal.Boar, .28f);
        state.Update(true, Seal.Horse, .4f);
        state.Update(true, Seal.Horse, .69f);
        state.Update(true, Seal.Tiger, .8f);
        state.Update(true, Seal.Tiger, 1.1f);
        Check(state.Cast, "Practice combo");
        state.Update(true, Seal.Tiger, 1.5f);
        Check(!state.Cast, "Held pose does not retrigger");
        state.Update(true, Seal.Boar, 2f);
        state.Update(true, Seal.Boar, 2.3f);
        state.Update(false, Seal.None, 2.35f);
        Check(state.Step == 0 && state.Confirmed == Seal.None, "Tracking loss");
        state.Update(true, Seal.Boar, 3);
        state.Update(true, Seal.Boar, 3.3f);
        state.Update(true, Seal.Horse, 8);
        state.Update(true, Seal.Horse, 8.3f);
        Check(state.Step == 0 && !state.Cast, "Sequence timeout");
        Debug.Log("Seal checks passed: six synthetic poses, two negative poses and five timing checks.");
    }
}
