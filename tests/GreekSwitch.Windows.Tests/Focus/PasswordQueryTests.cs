using GreekSwitch.Windows.Focus;

namespace GreekSwitch.Windows.Tests.Focus;

public class PasswordQueryTests
{
    private static readonly TimeSpan[] TwoRetries = [TimeSpan.Zero, TimeSpan.Zero];
    private static readonly (bool, PasswordCheck?) Failed = (true, null);
    private static readonly (bool, PasswordCheck?) TimedOut = (false, null);
    private static readonly (bool, PasswordCheck?) Plain = (true, new PasswordCheck(false, 0));

    private int _asked;

    [Fact]
    public async Task A_brief_failure_is_asked_again()
    {
        var check = await Query(Failed, Failed, Plain).AskAsync(() => true);

        check.Should().Be(new PasswordCheck(false, 0));
        _asked.Should().Be(3);
    }

    [Fact]
    public async Task A_lasting_failure_is_unknown()
    {
        var check = await Query(Failed, Failed, Failed).AskAsync(() => true);

        check.Should().BeNull("the caller must stay passive");
        _asked.Should().Be(3);
    }

    [Fact]
    public async Task A_timeout_is_not_asked_again()
    {
        (await Query(TimedOut, Plain).AskAsync(() => true)).Should().BeNull();
        _asked.Should().Be(1);
    }

    [Fact]
    public async Task It_stops_asking_once_focus_has_moved_on()
    {
        (await Query(Failed, Plain).AskAsync(() => false)).Should().BeNull();
        _asked.Should().Be(1);
    }

    private PasswordQuery Query(params (bool, PasswordCheck?)[] answers) =>
        new(() => Task.FromResult(answers[_asked++]), TwoRetries);
}
