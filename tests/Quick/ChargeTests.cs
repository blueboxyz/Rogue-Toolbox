using RogueToolbox;
using static Support;

/// <summary>Tapping G between attacks. Nothing is really pressed.</summary>
static class ChargeTests
{
    public static async Task Run()
    {
        var settings = new RunSettings { ChargeEveryMs = 40 };
        var may = true;
        int down = 0, up = 0;
        var tapper = new ChargeTapper(settings, () => may, pressed =>
        {
            if (pressed) down++;
            else up++;
        });

        await tapper.Left(true);
        Check("switched off: no taps", down == 0);
        _ = tapper.Left(false);

        settings.ChargeSpam = true;
        var tapping = tapper.Left(true);
        Check("nothing at the moment of the attack", down == 0);
        await Task.Delay(300);
        Check("taps again and again while attacking", down >= 2, $"{down} taps");
        _ = tapper.Left(false);
        await tapping;
        Check("ends by itself after the last attack, with G let go", tapping.IsCompleted && down == up);

        (down, up, may) = (0, 0, false);
        tapping = tapper.Left(true);
        await Task.Delay(150);
        Check("held off when it may not tap", down == 0);
        may = true;
        await Task.Delay(200);
        Check("and carries on afterwards", down >= 1);
        tapper.Stop();
        await tapping;
        Check("stopping ends it", down == up);
    }
}
