using System.Windows;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>The potion maker: which potion and how many, start and stop, and your recipes.</summary>
public partial class PotionsPage : UserControl
{
    private MacroStore? _store;   // null while the page is being filled in
    private Action _save = null!;
    private List<PotionRecipe> _recipes = [];
    private bool _listing;   // the list is being refilled: not a choice of yours

    public PotionsPage() => InitializeComponent();

    /// <summary>Start or Stop was pressed.</summary>
    public event Action? Toggled;

    /// <summary>The recipe picked in the list, or null when there is none.</summary>
    public PotionRecipe? Chosen => _recipes.FirstOrDefault(r => r.Name == PotionBox.SelectedItem as string);

    public void Setup(MacroStore store, Action save)
    {
        _save = save;
        RecipesBox.Text = store.Potions.Recipes;
        AmountBox.Text = store.Potions.Amount.ToString();
        PauseBox.Text = store.Potions.ClickPauseMs.ToString();
        ListRecipes(store.Potions.Chosen);
        _store = store;
    }

    public void ShowRunning(bool running)
    {
        StartButton.Content = running ? "Stop" : "Start";
        PotionBox.IsEnabled = AmountBox.IsEnabled = RecipesBox.IsEnabled = PauseBox.IsEnabled = !running;
    }

    public void ShowState(string text) => StateText.Text = text;

    private void ListRecipes(string? wanted)
    {
        var (own, problem) = PotionBook.Parse(RecipesBox.Text);
        _recipes = PotionBook.With(own);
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
        if (_store is null || _listing) return;
        _store.Potions.Chosen = PotionBox.SelectedItem as string ?? "";
        ShowNeed();
        _save();
    }

    // A half typed number is left alone until it is in range.
    private void AmountChanged(object sender, TextChangedEventArgs e)
    {
        if (_store is null) return;
        ShowNeed();
        if (!int.TryParse(AmountBox.Text, out var amount) || amount is < 1 or > PotionSettings.MostPotions) return;
        _store.Potions.Amount = amount;
        _save();
    }

    private void PauseChanged(object sender, TextChangedEventArgs e)
    {
        if (_store is null || !int.TryParse(PauseBox.Text, out var pause)
            || pause is < PotionSettings.ShortestPause or > PotionSettings.LongestPause) return;
        _store.Potions.ClickPauseMs = pause;
        _save();
    }

    private void RecipesChanged(object sender, TextChangedEventArgs e)
    {
        if (_store is null) return;
        _store.Potions.Recipes = RecipesBox.Text;
        ListRecipes(_store.Potions.Chosen);
        _save();
    }
}
