using System.Windows;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>The potion maker or the auto blacksmith: what and how many, start and stop, and your recipes.</summary>
public partial class PotionsPage : UserControl
{
    private PotionSettings? _settings;   // null while the page is being filled in
    private CraftKind _kind = CraftKind.Potions;
    private Action _save = null!;
    private List<PotionRecipe> _recipes = [];
    private bool _listing;   // the list is being refilled: not a choice of yours

    public PotionsPage() => InitializeComponent();

    /// <summary>Which Roblox to make them on.</summary>
    public ClientPicker Client => ClientBox;

    /// <summary>Start or Stop was pressed.</summary>
    public event Action? Toggled;

    /// <summary>The recipe picked in the list, or null when there is none.</summary>
    public PotionRecipe? Chosen => _recipes.FirstOrDefault(r => r.Name == PotionBox.SelectedItem as string);

    public CraftKind Kind => _kind;

    public void Setup(CraftKind kind, PotionSettings settings, Action save)
    {
        (_kind, _save) = (kind, save);
        TitleText.Text = kind.Name;
        AboutIcon.Text = kind.About;
        ThingText.Text = kind.Thing;
        RecipesBox.Text = settings.Recipes;
        AmountBox.Text = settings.Amount.ToString();
        PauseBox.Text = settings.ClickPauseMs.ToString();
        ListRecipes(settings.Chosen);
        _settings = settings;
    }

    public void ShowRunning(bool running)
    {
        StartButton.Content = running ? "Stop" : "Start";
        ClientBox.IsEnabled = PotionBox.IsEnabled = AmountBox.IsEnabled = RecipesBox.IsEnabled = PauseBox.IsEnabled = !running;
    }

    public void ShowState(string text) => StateText.Text = text;

    private void ListRecipes(string? wanted)
    {
        var (own, problem) = PotionBook.Parse(RecipesBox.Text);
        _recipes = PotionBook.With(own, _kind);
        RecipeNote.Text = problem ?? "";
        _listing = true;
        PotionBox.ItemsSource = _recipes.Select(r => r.Name).ToList();
        PotionBox.SelectedItem = _recipes.FirstOrDefault(r => r.Name == wanted)?.Name ?? _recipes.FirstOrDefault()?.Name;
        _listing = false;
        ShowNeed();
    }

    // What to have with you for the number asked for.
    private void ShowNeed()
    {
        var amount = int.TryParse(AmountBox.Text, out var n) && n is >= 1 and <= PotionSettings.MostPotions ? n : 0;
        OrderText.Text = Chosen is { } picked ? "Added in this order: " + string.Join(", ", picked.Ingredients) : "";
        NeedText.Text = Chosen is not { } recipe || amount == 0 ? ""
            : "You need: " + string.Join(", ", recipe.Ingredients.GroupBy(i => i, StringComparer.OrdinalIgnoreCase)
                .Select(g => $"{g.Count() * amount} {g.Key}"));
        StartButton.IsEnabled = Chosen is not null;
    }

    private void StartClicked(object sender, RoutedEventArgs e) => Toggled?.Invoke();

    private void PotionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_settings is null || _listing) return;
        _settings.Chosen = PotionBox.SelectedItem as string ?? "";
        ShowNeed();
        _save();
    }

    // A half typed number is left alone until it is in range.
    private void AmountChanged(object sender, TextChangedEventArgs e)
    {
        if (_settings is null) return;
        ShowNeed();
        if (!int.TryParse(AmountBox.Text, out var amount) || amount is < 1 or > PotionSettings.MostPotions) return;
        _settings.Amount = amount;
        _save();
    }

    private void PauseChanged(object sender, TextChangedEventArgs e)
    {
        if (_settings is null || !int.TryParse(PauseBox.Text, out var pause)
            || pause is < PotionSettings.ShortestPause or > PotionSettings.LongestPause) return;
        _settings.ClickPauseMs = pause;
        _save();
    }

    private void RecipesChanged(object sender, TextChangedEventArgs e)
    {
        if (_settings is null) return;
        _settings.Recipes = RecipesBox.Text;
        ListRecipes(_settings.Chosen);
        _save();
    }
}
