namespace RogueToolbox.Sharing;

/// <summary>What the app tells the server: who and where it is, and its health in percent (null: not seen).</summary>
public record ShareUpdate(string Room, string Member, string Name, int? Hp);

/// <summary>Someone else in the same room.</summary>
public record SharedPlayer(string Member, string Name, int? Hp);

public record ShareReply(List<SharedPlayer> Others);
