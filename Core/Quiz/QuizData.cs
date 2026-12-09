using System.IO;

namespace RogueToolbox;

/// <summary>
/// What the quiz reader knows: the numbers of labelled creature models to match against, and a picture of each name's
/// word. Made from recorded quiz rounds (the recording tool and "Tests quizdata"), not from anything typed in.
/// </summary>
public sealed class QuizData
{
    private const string Magic = "RQZ1";

    public List<(CreatureKind Kind, float[] Feature, float[] Mirrored)> Models { get; } = [];
    public Dictionary<CreatureKind, float[]> Names { get; } = [];

    public static QuizData Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        if (new string(reader.ReadChars(4)) != Magic) throw new InvalidDataException("not quiz data");
        var data = new QuizData();
        int count = reader.ReadInt32(), length = reader.ReadInt32();
        for (var i = 0; i < count; i++)
        {
            var kind = (CreatureKind)reader.ReadByte();
            data.Models.Add((kind, Floats(reader, length), Floats(reader, length)));
        }
        var names = reader.ReadInt32();
        var size = reader.ReadInt32();
        for (var i = 0; i < names; i++)
            data.Names[(CreatureKind)reader.ReadByte()] = Floats(reader, size);
        return data;
    }

    public void Write(Stream stream)
    {
        using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        writer.Write(Magic.ToCharArray());
        writer.Write(Models.Count);
        writer.Write(CreatureShape.Length);
        foreach (var (kind, feature, mirrored) in Models)
        {
            writer.Write((byte)kind);
            Put(writer, feature);
            Put(writer, mirrored);
        }
        writer.Write(Names.Count);
        writer.Write(QuizNames.Width * QuizNames.Height);
        foreach (var (kind, text) in Names)
        {
            writer.Write((byte)kind);
            Put(writer, text);
        }
    }

    // Half precision: the numbers are small and the file is a third smaller.
    private static void Put(BinaryWriter writer, float[] values)
    {
        foreach (var v in values) writer.Write((Half)v);
    }

    private static float[] Floats(BinaryReader reader, int length)
    {
        var values = new float[length];
        for (var i = 0; i < length; i++) values[i] = (float)reader.ReadHalf();
        return values;
    }

    /// <summary>The data shipped inside the program.</summary>
    public static QuizData Embedded()
    {
        using var stream = typeof(QuizData).Assembly.GetManifestResourceStream("creatures.bin")
            ?? throw new InvalidOperationException("creatures.bin is not in the program");
        return Read(stream);
    }
}
