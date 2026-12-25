namespace GreekSwitch.Windows.Focus;

/// <summary>
/// Asks whether the focused element is a password box, and asks again a few times when UI
/// Automation fails: failures are mostly brief (focus is still moving, the app is busy). No
/// answer in the end means "unknown", and the caller stays passive. A timeout isn't retried: the
/// call is still running, and another one would only queue behind it.
/// </summary>
public sealed class PasswordQuery
{
    private static readonly TimeSpan[] DefaultDelays =
        [TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(600), TimeSpan.FromMilliseconds(1500)];

    private readonly Func<Task<(bool Answered, PasswordCheck? Check)>> _ask;
    private readonly IReadOnlyList<TimeSpan> _delays;

    /// <param name="ask">One attempt: not answered = timed out; a null check = UI Automation failed.</param>
    /// <param name="delays">The waits before each retry.</param>
    public PasswordQuery(Func<Task<(bool Answered, PasswordCheck? Check)>> ask, IReadOnlyList<TimeSpan>? delays = null)
    {
        _ask = ask;
        _delays = delays ?? DefaultDelays;
    }

    /// <param name="stillWanted">False once focus has moved on: then there is no point in asking again.</param>
    public async Task<PasswordCheck?> AskAsync(Func<bool> stillWanted)
    {
        for (var retry = 0; ; retry++)
        {
            var (answered, check) = await _ask().ConfigureAwait(false);
            if (!answered || check is not null || retry == _delays.Count)
            {
                return check;
            }

            await Task.Delay(_delays[retry]).ConfigureAwait(false);
            if (!stillWanted())
            {
                return null;
            }
        }
    }
}
