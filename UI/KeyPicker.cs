using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace RogueToolbox;

/// <summary>
/// An optional key on a settings page: the button that waits for a key, the one that removes it, and the line
/// under them saying what the key does or why one was refused.
/// </summary>
internal sealed class KeyPicker
{
    private readonly Button _set, _remove;
    private readonly TextBlock _note;
    private readonly string _usual;
    private readonly Func<MacroKey> _get;
    private readonly Func<MacroKey, string?> _whyNot;
    private readonly Action<MacroKey> _take;

    public bool Capturing { get; private set; }

    /// <param name="whyNot">Why a key can't be used, or null.</param>
    /// <param name="take">Stores the key; <c>default</c> means none.</param>
    public KeyPicker(Button set, Button remove, TextBlock note, Func<MacroKey> get, Func<MacroKey, string?> whyNot, Action<MacroKey> take)
    {
        (_set, _remove, _note, _usual, _get, _whyNot, _take) = (set, remove, note, note.Text, get, whyNot, take);
        set.Click += (_, _) =>
        {
            Capturing = true;
            Keyboard.ClearFocus();   // or Space would press the button again
            _note.Text = "Press a key (Escape cancels).";
        };
        remove.Click += (_, _) =>
        {
            Leave();
            Take(default);
        };
        Show();
    }

    /// <summary>A key pressed anywhere; only used while its page is in front and waiting for one.</summary>
    public void Offer(MacroKey key)
    {
        if (!Capturing || !_set.IsVisible || Window.GetWindow(_set) is not { IsActive: true }) return;
        Leave();
        if (key == new MacroKey(MacroKeys.Escape, false)) return;
        if (_whyNot(key) is { } refused) _note.Text = refused;
        else Take(key);
    }

    /// <summary>The page is being left: stops waiting for a key.</summary>
    public void Leave()
    {
        Capturing = false;
        _note.Text = _usual;
    }

    private void Take(MacroKey key)
    {
        _take(key);
        Show();
    }

    private void Show()
    {
        var key = _get();
        _set.Content = KeyNames.Of(key);
        _remove.IsEnabled = key.IsSet;
    }
}
