namespace RogueToolbox;

/// <summary>A page with a button that can be waiting for a key.</summary>
public interface IKeyPage
{
    bool Capturing { get; }

    /// <summary>A key pressed anywhere; only used while the page is in front and waiting for one.</summary>
    void Offer(MacroKey key);

    /// <summary>The page is being left: stops waiting.</summary>
    void Leave();
}
