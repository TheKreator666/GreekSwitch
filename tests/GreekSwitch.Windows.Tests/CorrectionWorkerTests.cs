using GreekSwitch.Core;
using GreekSwitch.Core.Scoring;
using GreekSwitch.Core.Text;
using GreekSwitch.TestSupport;
using GreekSwitch.Windows.Focus;
using GreekSwitch.Windows.Hooks;
using GreekSwitch.Windows.Layouts;

namespace GreekSwitch.Windows.Tests;

/// <summary>The worker's password-field handling, with scripted UI Automation answers and no hooks installed.</summary>
public sealed class CorrectionWorkerTests : IAsyncDisposable
{
    private static readonly PasswordCheck Plain = new(false, 0);
    private static readonly PasswordCheck Password = new(true, 0);
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(250);

    private readonly InputMonitor _monitor = new();
    private readonly UiaThread _uia = new();
    private readonly ScriptedDetector _detector = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _worker;

    public CorrectionWorkerTests()
    {
        var typing = new TypingSimulator(new NoLanguageData());
        var worker = new CorrectionWorker(
            _monitor, typing.Session, typing.Engine, new FixedLayout(), _detector, new AlwaysOn(), _uia, typing.Logger);
        _worker = Task.Run(() => worker.RunAsync(_stop.Token));
    }

    [Fact]
    public async Task An_old_answer_does_not_start_capture_in_a_password_field_with_the_same_id()
    {
        _detector.Answer(Plain); // the window in front at startup
        await Until(() => _monitor.CaptureKeys);

        Focus(); // a text field, then a password field, before the first check has answered
        Focus();
        await Until(() => !_monitor.CaptureKeys);
        await Task.Delay(Settle);

        _detector.Answer(Plain); // about the text field
        await Task.Delay(Settle);
        _monitor.CaptureKeys.Should().BeFalse("the password field's own check hasn't answered");

        _detector.Answer(Password);
        await Task.Delay(Settle);
        _monitor.CaptureKeys.Should().BeFalse();
    }

    [Fact]
    public async Task Capture_starts_after_a_failed_check_only_once_a_retry_answers()
    {
        _detector.Answer(null);
        await Task.Delay(Settle);
        _monitor.CaptureKeys.Should().BeFalse("a failed check says nothing about the field");

        _detector.Answer(Plain);
        await Until(() => _monitor.CaptureKeys);
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _worker.ContinueWith(_ => { }, TaskScheduler.Default);
        _detector.Close();
        _uia.Dispose();
        _monitor.Dispose();
        _stop.Dispose();
    }

    private void Focus() => _monitor.Post(InputEvent.Focus(0x300, 17, droppedKeys: 0));

    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 500 && !condition(); i++)
        {
            await Task.Delay(10);
        }

        condition().Should().BeTrue("the worker should get there within 5 seconds");
    }

    /// <summary>Each check waits for the next scripted answer.</summary>
    private sealed class ScriptedDetector : IPasswordFieldDetector
    {
        private readonly System.Collections.Concurrent.BlockingCollection<PasswordCheck?> _answers = [];

        public void Answer(PasswordCheck? answer) => _answers.Add(answer);

        public void Close() => _answers.CompleteAdding();

        public PasswordCheck? CheckFocused() => _answers.TryTake(out var answer, Timeout.Infinite) ? answer : null;
    }

    private sealed class AlwaysOn : ICorrectionPolicy
    {
        public bool IsActive => true;

        public bool IsExcluded(string processName) => false;
    }

    private sealed class FixedLayout : ILayoutSwitcher
    {
        public Lang? CurrentLayout() => Lang.English;

        public void SwitchTo(Lang lang)
        {
        }

        public void SwitchWithHotkey()
        {
        }
    }

    /// <summary>No key is ever typed here, so the engine needs no real data.</summary>
    private sealed class NoLanguageData : ILanguageData, IDictionaryService, ITrigramModel
    {
        public IDictionaryService Dictionaries => this;

        public ITrigramModel Trigrams => this;

        public IWordFrequency Frequencies { get; } = new NoWordFrequency();

        public IGreekAccents Accents { get; } = new NoGreekAccents();

        public bool IsWord(string word, Lang lang) => false;

        public double LogProb(string word, Lang lang) => 0;
    }
}
