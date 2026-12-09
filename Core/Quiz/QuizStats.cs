namespace RogueToolbox;

/// <summary>How the quiz bot has done so far. Numbers only; nothing here saves anything.</summary>
public sealed class QuizStats
{
    private readonly int[] _guessed = new int[Enum.GetValues<CreatureKind>().Length], _guessedRight = new int[Enum.GetValues<CreatureKind>().Length];
    private double _clearnessTotal;
    private long _findMsTotal;

    /// <summary>Times the left choice was taken (each costs silver), and listed scrolls seen arrive after them.</summary>
    public int Paid { get; private set; }
    public int Scrolls { get; private set; }
    public void Pay() => Paid++;
    public void Scroll() => Scrolls++;

    public int Correct { get; private set; }
    public int Wrong { get; private set; }

    /// <summary>Names found on screen that turned out not to be a quiz.</summary>
    public int FalseFinds { get; private set; }

    /// <summary>Times the NPC was found, and how many clicks it took in all.</summary>
    public int Found { get; private set; }
    public int SearchClicks { get; private set; }

    public int Answered => Correct + Wrong;
    public double SuccessRate => Answered == 0 ? 0 : (double)Correct / Answered;
    public double AverageClearness => Answered == 0 ? 0 : _clearnessTotal / Answered;
    public double AverageFindSeconds => Found == 0 ? 0 : _findMsTotal / 1000.0 / Found;

    public void Click() => SearchClicks++;
    public void FalseFind() => FalseFinds++;

    public void Find(long ms)
    {
        Found++;
        _findMsTotal += ms;
    }

    public void Answer(CreatureKind guessed, double clearness, bool correct)
    {
        if (correct) Correct++;
        else Wrong++;
        _guessed[(int)guessed]++;
        if (correct) _guessedRight[(int)guessed]++;
        _clearnessTotal += clearness;
    }

    public string Summary()
    {
        if (Answered == 0 && Found == 0) return "Nothing answered yet.";
        var text = $"{Correct} right, {Wrong} wrong" + (Answered > 0 ? $" ({SuccessRate:P0}), average confidence {AverageClearness:P0}" : "")
            + $". NPC found {Found} times" + (Found > 0 ? $", in {AverageFindSeconds:0.0} s on average, {SearchClicks / Found} clicks each" : "")
            + (FalseFinds > 0 ? $". Quiz seen wrongly {FalseFinds} times" : "")
            + (Paid > 0 ? $". Paid {Paid} times, {Scrolls} listed scrolls" : "") + ".";
        var each = CreatureKinds.All.Where(k => _guessed[(int)k] > 0).Select(k => $"{k.Title()} {_guessedRight[(int)k]}/{_guessed[(int)k]}");
        return Answered > 0 ? text + " Per creature: " + string.Join(", ", each) + "." : text;
    }
}
