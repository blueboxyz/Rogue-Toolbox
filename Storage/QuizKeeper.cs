using System.IO;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RogueToolbox;

/// <summary>
/// Keeps answered quizzes on disk: the quiz picture, the one from before it and a line of what was guessed.
/// Wrong answers always; right ones if asked. They are the labelled pictures to learn from: the cut-out is made from
/// the pair, and the name that was right is the label (a right guess is the creature; a wrong one is not).
/// </summary>
public sealed class QuizKeeper(string folder, Func<bool> keepCorrect) : IQuizSink
{
    private readonly object _gate = new();

    public string Folder => folder;

    public void Answered(QuizAttempt attempt)
    {
        if (attempt.Correct && !keepCorrect()) return;
        var name = $"{attempt.At:yyyyMMdd-HHmmss}_{(attempt.Correct ? "right" : "wrong")}_{attempt.Guessed}";
        // Pictures are written away from the bot, which must not wait for the disk.
        Task.Run(() =>
        {
            try
            {
                Directory.CreateDirectory(folder);
                Save(attempt.Quiz, Path.Combine(folder, name + "_quiz.png"));
                Save(attempt.Before, Path.Combine(folder, name + "_before.png"));
                var line = JsonSerializer.Serialize(new
                {
                    at = attempt.At, correct = attempt.Correct, guessed = attempt.Guessed.ToString(), clearness = Math.Round(attempt.Clearness, 3),
                    offered = attempt.Offered.Select(k => k.ToString()), chosenRow = attempt.ChosenRow,
                    width = attempt.Quiz.Width, height = attempt.Quiz.Height, files = name,
                });
                lock (_gate) File.AppendAllText(Path.Combine(folder, "rounds.jsonl"), line + "\n");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                DiagnosticLog.Problem("keeping a quiz picture: " + ex.Message);
            }
        });
    }

    private static void Save(QuizFrame frame, string path)
    {
        var image = BitmapSource.Create(frame.Width, frame.Height, 96, 96, PixelFormats.Bgr32, null, frame.Bytes, frame.Stride);
        image.Freeze();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var output = File.Create(path);
        encoder.Save(output);
    }
}
