using GreekSwitch.Core;
using GreekSwitch.Core.Input;
using GreekSwitch.Windows.Focus;
using GreekSwitch.Windows.Layouts;

namespace GreekSwitch.Windows.Hooks;

public enum InputEventKind
{
    Key,
    MouseClick,
    ForegroundChanged,
    FocusChanged,
    PolicyChanged,
    PasswordChecked,
    SessionReset,
    ConvertLastWord,
    AcceptSuggestion,
    HookError,
}

/// <summary>What the hook thread hands to the worker. Small, allocation-free, enqueued in microseconds.</summary>
/// <param name="Layout">For keys: the keyboard layout (HKL) of the focused window when the key was pressed.</param>
/// <param name="ChildId">For focus events: the focused element's child id (0 = the window itself).</param>
/// <param name="Check">For PasswordChecked: the answer, or null if there was none (timed out or kept failing).</param>
/// <param name="CheckId">For PasswordChecked: which check this answers (<see cref="PasswordGate.CheckId"/>).</param>
/// <param name="DroppedKeys">For focus events: the hook's dropped-key count when focus moved.</param>
public readonly record struct InputEvent(
    InputEventKind Kind,
    KeyInput Key = default,
    nint Window = 0,
    string? ErrorType = null,
    long TypedCount = 0,
    nint Layout = 0,
    int ChildId = 0,
    PasswordCheck? Check = null,
    long CheckId = 0,
    long DroppedKeys = 0)
{
    /// <param name="typedCount">TypeAheadGuard count when the key was captured.</param>
    /// <param name="focusWindow">The control that had keyboard focus when the key was pressed.</param>
    /// <param name="layout">The focused window's keyboard layout (HKL) at that moment.</param>
    public static InputEvent ForKey(KeyInput key, long typedCount, nint focusWindow, nint layout) =>
        new(InputEventKind.Key, key, focusWindow, TypedCount: typedCount, Layout: layout);

    /// <summary>
    /// The language of the layout the key was typed with; <paramref name="fallback"/> when the hook
    /// couldn't read it. Null means another language's layout was active.
    /// </summary>
    public Lang? KeyLanguage(Func<Lang?> fallback) => Layout != 0 ? KeyboardLayouts.ToLang(Layout) : fallback();

    public static InputEvent Click() => new(InputEventKind.MouseClick);

    public static InputEvent Foreground(nint hwnd, long droppedKeys) =>
        new(InputEventKind.ForegroundChanged, Window: hwnd, DroppedKeys: droppedKeys);

    public static InputEvent Focus(nint hwnd, int childId, long droppedKeys) =>
        new(InputEventKind.FocusChanged, Window: hwnd, ChildId: childId, DroppedKeys: droppedKeys);

    public static InputEvent PasswordChecked(long checkId, PasswordCheck? check) =>
        new(InputEventKind.PasswordChecked, CheckId: checkId, Check: check);

    /// <summary>Lock, unlock, sleep or resume: forget the word in progress.</summary>
    public static InputEvent SessionChange() => new(InputEventKind.SessionReset);

    /// <summary>The "convert last word" hotkey was pressed.</summary>
    public static InputEvent ConvertLastWord() => new(InputEventKind.ConvertLastWord);

    /// <summary>Tab was pressed (and swallowed) while a loanword suggestion was visible.</summary>
    public static InputEvent AcceptSuggestion() => new(InputEventKind.AcceptSuggestion);

    public static InputEvent Error(Exception ex) => new(InputEventKind.HookError, ErrorType: ex.GetType().Name);
}
