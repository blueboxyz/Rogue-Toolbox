using System.Windows;
using System.Windows.Controls;

namespace RogueToolbox;

/// <summary>The 12 "which move is on this key" rows.</summary>
internal class SlotList
{
    public static readonly string[] KeyNames = ["1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "="];

    private readonly ComboBox[] _boxes = new ComboBox[Profile.SlotCount];
    private readonly TextBlock[] _notes = new TextBlock[Profile.SlotCount];
    private bool _loading;

    /// <summary>The user picked a move for a slot: slot number and move id (null = none).</summary>
    public event Action<int, string?>? Picked;

    /// <param name="left">Gets the first six keys.</param>
    /// <param name="right">Gets the other six.</param>
    public SlotList(Panel left, Panel right)
    {
        for (var i = 0; i < Profile.SlotCount; i++)
        {
            var slot = i;
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var key = new TextBlock { Text = KeyNames[i], Width = 18, VerticalAlignment = VerticalAlignment.Center };
            var box = new ComboBox { DisplayMemberPath = nameof(Move.Name) };
            var note = new TextBlock
            {
                Margin = new Thickness(6, 0, 0, 0), MaxWidth = 90, TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
            };
            note.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
            box.SelectionChanged += (_, _) =>
            {
                if (_loading || box.SelectedItem is not Move move) return;
                Picked?.Invoke(slot, move.Name.Length == 0 ? null : move.Id);
            };
            row.Children.Add(key);
            DockPanel.SetDock(note, Dock.Right);
            row.Children.Add(note);
            row.Children.Add(box);   // last: takes the room that is left
            (i < Profile.SlotCount / 2 ? left : right).Children.Add(row);
            _boxes[i] = box;
            _notes[i] = note;
        }
    }

    public void Show(Profile profile)
    {
        _loading = true;
        var none = new Move { Id = "", Name = "" };
        var choices = new List<Move> { none };
        choices.AddRange(profile.Moves.Where(m => m.Name.Length > 0));
        for (var i = 0; i < Profile.SlotCount; i++)
        {
            _boxes[i].ItemsSource = null;
            _boxes[i].ItemsSource = choices;
            _boxes[i].SelectedItem = profile.MoveInSlot(i) ?? none;
        }
        _loading = false;
    }

    public void ClearNotes()
    {
        foreach (var note in _notes) note.Text = "";
    }

    public void ShowReadings(string[] texts)
    {
        for (var i = 0; i < texts.Length; i++)
        {
            _notes[i].Text = texts[i].Length == 0 ? "no text" : $"read \"{texts[i]}\"";
            _notes[i].ToolTip = _notes[i].Text;
        }
    }
}
