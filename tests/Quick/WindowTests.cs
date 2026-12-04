using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using RogueToolbox;
using RogueToolbox.Sharing;
using WpfButton = System.Windows.Controls.Button;
using static Support;

/// <summary>The app window lays out in both themes, and its pages write to the settings they show.</summary>
internal static class WindowTests
{
    private static readonly string[] PageNames = ["Hotbar", "Timers", "ClassRace", "Macros", "Helpers", "Clicker", "Sharing", "AppSettings", "Changes"];

    // Nothing here saves: the pages get a save that only counts, so the owner's files are left alone.
    public static void Run()
    {
        Layout();
        Timers();
        Helpers();
        Clicker();
        Macros();
        SharingSettings();
        Game();
        ClassRace();
    }

    private static void ClassRace()
    {
        var profile = new Profile();
        var changed = 0;
        var page = new ClassRacePage();
        page.Setup(() => profile, () => changed++);
        Check(profile.Switches.Count == 0 && Traits.All.All(t => page.Box(t.Id).IsChecked == t.OnByDefault),
            "showing the race and class switches changes nothing");
        foreach (var trait in Traits.All)
        {
            var box = page.Box(trait.Id);
            box.IsChecked = !trait.OnByDefault;
            Press(box);
        }
        Check(changed == Traits.All.Count && Traits.All.All(t => Traits.IsOn(profile, t.Id) != t.OnByDefault),
            "every race and class switch is written to the profile");
    }

    // Controls only draw with their templates once measured, so a broken one fails here.
    private static void Layout()
    {
        var window = new MainWindow();
        var sharing = (SharingPage)window.FindName("Sharing");
        sharing.ShowInstances([(new RobloxWindow(1, 2, DateTime.UtcNow), "unknown")]);
        var content = (FrameworkElement)window.Content;
        var nav = (ListBox)window.FindName("Nav");
        foreach (var dark in new[] { false, true })
        {
            Theme.Apply(window, dark);
            for (var i = 0; i < PageNames.Length; i++)
            {
                nav.SelectedIndex = i;
                Lay(content, window.MinWidth, window.MinHeight);
                var page = (FrameworkElement)window.FindName(PageNames[i]);
                var scroller = (ScrollViewer)page.Parent;
                Check(scroller.Visibility == Visibility.Visible
                      && page.ActualHeight > 0 && page.DesiredSize.Width <= scroller.ViewportWidth + 1,
                    $"{PageNames[i]} fits the smallest window, {(dark ? "dark" : "plain")}");
            }
        }
        window.Content = null;
    }

    private static void Lay(FrameworkElement content, double width, double height)
    {
        content.Measure(new Size(width, height));
        content.Arrange(new Rect(0, 0, width, height));
        content.UpdateLayout();
    }

    private static void Timers()
    {
        var config = new Config();
        var (applied, saved) = (0, 0);
        var page = new TimersPage();
        page.Setup(config, () => applied++, () => saved++);
        Check(saved == 0 && config.CooldownTimers && config.SnapTimers && config.ManaMarks, "showing the timer settings changes nothing");
        foreach (var name in new[] { "DodgeTimersBox", "M2TimersBox", "PerfectBlockBox", "SecondsBox", "OneSnapBox", "AssumeSnapBox",
                     "CooldownTimersBox", "SnapTimersBox", "ManaMarksBox" })
            Tick(page, name);
        Type(page, "AssumedSnapSecondsBox", "7,5");
        Check(config is { DodgeTimers: true, M2Timers: true, PerfectBlockTimer: true, ShowSeconds: true, OneSnapTimer: true,
            AssumeSnapCooldown: true, CooldownTimers: false, SnapTimers: false, ManaMarks: false, AssumedSnapSeconds: 7.5 }, "every timer setting is written");
        Check(saved == 9 && applied > 9, "timer ticks are saved and given to the tracker");
    }

    private static void Helpers()
    {
        var store = new MacroStore();
        var saved = 0;
        var page = new HelpersPage();
        page.Setup(store, () => saved++);
        Check(saved == 0 && Text(page, "ShieldDelayBox") == store.Shield.DelayMs.ToString(), "showing the helpers changes nothing");
        foreach (var name in new[] { "RunDirectionsBox", "BlockRunBox", "CastRunBox", "MoveStackBox", "WhenWalkingBox",
                     "PauseClimbingBox", "ChargeSpamBox", "ShieldBox", "ShieldGBox" })
            Tick(page, name);
        Type(page, "DoubleTapBox", "300");
        Type(page, "ChargeEveryBox", "150");
        Type(page, "ShieldDelayBox", "60");
        Type(page, "ShieldHoldBox", "220");
        var run = store.Running;
        Check(run is { Directions: true, BlockRun: true, CastRun: true, MoveStack: true, WhenWalking: true, PauseClimbing: false,
            ChargeSpam: true, DoubleTapMs: 300, ChargeEveryMs: 150 }, "every running setting is written");
        Check(store.Shield is { Enabled: false, TapG: false, DelayMs: 60, HoldMs: 220 }, "every mana shield setting is written");
        Tick(page, "MenuBox");
        Tick(page, "MenuBlockBox");
        Check(store.Menu is { Enabled: true, BlockKey: true } && !store.Menu.Key.IsSet, "every Auto menu setting is written");
        Press((WpfButton)page.FindName("MenuKeyButton"));
        Check(page.Capturing, "the Auto menu key button waits for a key");
        page.Leave();
        MenuKeys();
        Type(page, "DoubleTapBox", "3");
        Check(run.DoubleTapMs == 300, "a number out of range is left alone");
    }

    private static void MenuKeys()
    {
        var key = new MacroKey(0x2D, false);
        var click = new Macro { Name = "Menu", Key = key, BlockKey = true, Steps = [new MacroStep { Action = MacroAction.ClickMenu }] };
        var mine = new Macro { Name = "Mine", Key = new MacroKey(0x2E, false), Steps = [new MacroStep { Action = MacroAction.LeftClick }] };
        var store = new MacroStore { Enabled = true, Macros = [click, mine] };
        store.Upgrade();
        Check(store.Menu is { Enabled: true, BlockKey: true } && store.Menu.Opens(key) && store.Macros is [{ Name: "Mine" }],
            "an old menu macro becomes Auto menu, with its key");
        Check(store.UsedBy(key, store.Clicker) is not null && store.UsedBy(key, store.Menu) is null
              && store.UsedBy(mine.Key, store.Menu) is not null, "no two things on one key");
    }

    private static void Clicker()
    {
        var store = new MacroStore();
        var page = new ClickerPage();
        page.Setup(store, () => { });
        Tick(page, "ClickerBox");
        Type(page, "ClickerRateBox", "12");
        Type(page, "ClickerHoldBox", "350");
        Check(store.Clicker is { Enabled: true, ClicksPerSecond: 12, HoldMs: 350 }, "every auto clicker setting is written");

        var key = new MacroKey(0x2D, false);
        Check(!store.Clicker.ToggleKey.IsSet && !store.Clicker.Toggles(default), "no on/off key unless you set one");
        store.Clicker.ToggleKey = key;
        Check(store.Clicker.Toggles(key) && !store.Clicker.Toggles(new MacroKey(0x2E, false)), "only the on/off key switches it");
        var again = System.Text.Json.JsonSerializer.Deserialize<ClickerSettings>(System.Text.Json.JsonSerializer.Serialize(store.Clicker));
        Check(again!.ToggleKey == key, "the on/off key is saved");
        page.Setup(store, () => { });
        Press((WpfButton)page.FindName("ToggleKeyButton"));
        Check(page.Capturing, "the on/off key button waits for a key");
        page.Leave();
        Press((WpfButton)page.FindName("RemoveKeyButton"));
        Check(!page.Capturing && !store.Clicker.ToggleKey.IsSet, "the on/off key can be removed");
        store.Clicker.Enabled = false;
        page.ShowEnabled();
        Check(((CheckBox)page.FindName("ClickerBox")).IsChecked == false, "the box follows the on/off key");

        var old = new MacroStore { StepDelayMs = 40 };
        old.Upgrade();
        var chosen = new MacroStore { StepDelayMs = 40, Defaults = 1 };
        chosen.Upgrade();
        Check(new MacroStore().StepDelayMs == 20 && old.StepDelayMs == 20 && chosen.StepDelayMs == 40,
            "20 ms between steps: new and old defaults, not a 40 set since");
    }

    private static void Macros()
    {
        var store = new MacroStore();
        var page = new MacrosPage();
        page.Setup(store, () => ["Sigil Helmet"], () => { });
        page.Opened();
        Click(page, "New macro");
        Check(store.Macros.Count == 1, "a macro can be added");
        Tick(page, "EnabledBox");
        Tick(page, "MacroOnBox");
        Tick(page, "BlockKeyBox");
        Tick(page, "ExactBox");
        Type(page, "DelayBox", "55");
        Type(page, "NameBox", "Home");
        page.Leave();   // without the box having lost focus
        Check(store is { Enabled: true, StepDelayMs: 55 } && store.Macros[0] is { Name: "Home", Enabled: false, BlockKey: true, ExactTiming: true },
            "every macro setting is written, a typed name too when the page is left");
        Click(page, "Add step");
        Check(store.Macros[0].Steps.Count == 4 && ((StackPanel)page.FindName("StepPanel")).Children.Count == 4, "a step can be added");
        Press((WpfButton)page.FindName("InventoryKeyButton"));
        Check(page.Capturing, "a key button waits for a key");
        page.Leave();
        Check(!page.Capturing, "leaving the page stops waiting for a key");
    }

    private static void SharingSettings()
    {
        var settings = new ShareSettings();
        var applied = 0;
        var page = new SharingPage();
        page.Setup(settings, () => applied++);
        Type(page, "ServerBox", "https://example.test");
        Type(page, "CodeBox", "abcdefgh");
        Type(page, "NameBox", "Tester");
        Tick(page, "EnabledBox");
        Check(settings.Code != "abcdefgh", "sharing settings wait for Apply");
        Click(page, "Apply");
        Check(applied == 1 && settings is { Server: "https://example.test", Code: "abcdefgh", Name: "Tester", Enabled: true },
            "Apply writes the sharing settings");
    }

    private static void Game()
    {
        var config = new Config();
        var page = new AppPage();
        page.Setup(config, () => { }, () => { }, () => { });
        Tick(page, "RobloxOnly");
        Tick(page, "GaiaBox");
        Tick(page, "KheiBox");
        Check(!config.OnlyInRoblox && config.ChosenPlace == RogueLineage.Khei
              && ((CheckBox)page.FindName("GaiaBox")).IsChecked == false, "the game settings are written, one place at a time");
        Tick(page, "AlignBox");
        Check(page.AlignOutlines, "the line-up outlines can be asked for");
    }

    // As a click does: the box flips, then says it was clicked.
    private static void Tick(UserControl page, string name)
    {
        var box = (CheckBox)page.FindName(name);
        box.IsChecked = box.IsChecked != true;
        Press(box);
    }

    private static void Press(ButtonBase button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static void Click(UserControl page, string label) => Press(Buttons(page).Single(b => label.Equals(b.Content)));

    private static IEnumerable<WpfButton> Buttons(DependencyObject from)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(from).OfType<DependencyObject>())
        {
            if (child is WpfButton button) yield return button;
            foreach (var inner in Buttons(child)) yield return inner;
        }
    }

    private static void Type(UserControl page, string name, string text) => ((TextBox)page.FindName(name)).Text = text;

    private static string Text(UserControl page, string name) => ((TextBox)page.FindName(name)).Text;
}
