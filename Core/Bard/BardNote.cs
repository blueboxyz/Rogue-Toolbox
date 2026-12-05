namespace RogueToolbox;

/// <summary>
/// One of the bard song's notes: a light disk with a number, inside a thick dark rim, and a thin white ring
/// around it that shrinks onto the rim. Sizes are in pixels of the picture it was found in.
/// </summary>
/// <param name="Approach">The shrinking ring's radius, or null while it can't be told apart from the rim.</param>
public readonly record struct BardNote(double X, double Y, double Inner, double Outer, double? Approach);
