using System.Windows.Threading;

namespace RogueToolbox;

/// <summary>
/// Asks the UI thread something from another thread without waiting long: the input hooks must answer Windows
/// quickly, or every key and mouse move on the PC lags, and Windows may drop the hooks.
/// </summary>
public static class UiQuestion
{
    /// <summary>How long a key or click may wait for an answer before it is let through unchanged.</summary>
    public static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(150);

    /// <returns>
    /// The answer, or false when the UI thread was too busy to start on it in time; then it never runs, so what
    /// it would have changed stays as it was.
    /// </returns>
    public static bool Ask(Dispatcher ui, Func<bool> question, TimeSpan patience)
    {
        if (ui.CheckAccess()) return question();
        var answer = false;
        // Highest priority, the same as everything else the hooks post, so it all stays in order.
        var operation = ui.BeginInvoke(DispatcherPriority.Send, () => answer = question());
        if (operation.Wait(patience) == DispatcherOperationStatus.Completed) return answer;
        if (operation.Abort()) return false;
        operation.Wait();   // it had already started: let it finish, so its answer matches what it did
        return answer;
    }
}
