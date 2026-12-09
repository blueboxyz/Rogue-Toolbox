namespace RogueToolbox;

/// <summary>How far a cut-out is from each creature, by its nearest labelled model. Smaller is closer.</summary>
public sealed class CreatureGuess(double[] distances)
{
    public double Distance(CreatureKind kind) => distances[(int)kind];

    public CreatureKind Best => (CreatureKind)Array.IndexOf(distances, distances.Min());

    /// <summary>Of two creatures, the closer one and how clearly: 0 is a coin toss, towards 1 is certain.</summary>
    public (CreatureKind Pick, double Clearness) Between(CreatureKind a, CreatureKind b)
    {
        double da = Distance(a), db = Distance(b);
        return da <= db ? (a, (db - da) / (da + db)) : (b, (da - db) / (da + db));
    }
}

/// <summary>Tells which creature a cut-out is: the nearest of the labelled models, mirrored or not.</summary>
public sealed class CreatureRecogniser(QuizData data)
{
    public CreatureGuess Guess(CreatureCut cut)
    {
        var (feature, _) = CreatureShape.Describe(cut);
        return Guess(feature);
    }

    public CreatureGuess Guess(float[] feature)
    {
        var best = Enumerable.Repeat(double.MaxValue, Enum.GetValues<CreatureKind>().Length).ToArray();
        foreach (var (kind, model, mirrored) in data.Models)
        {
            var i = (int)kind;
            best[i] = Math.Min(best[i], Math.Min(CreatureShape.Distance(feature, model), CreatureShape.Distance(feature, mirrored)));
        }
        return new CreatureGuess(best);
    }
}
