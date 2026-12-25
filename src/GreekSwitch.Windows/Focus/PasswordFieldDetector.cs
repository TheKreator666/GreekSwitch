using System.Runtime.InteropServices;

namespace GreekSwitch.Windows.Focus;

public interface IPasswordFieldDetector
{
    /// <summary>
    /// The focused element: is it a password box, and which window does it belong to. Null when
    /// that can't be told (no focused element, or UI Automation failed): never assume "no".
    /// </summary>
    PasswordCheck? CheckFocused();
}

/// <summary>
/// UI Automation check: is the focused element a password box? Runs on the
/// <see cref="UiaThread"/> after every focus change; until it answers, and while it says yes,
/// GreekSwitch captures nothing.
/// </summary>
public sealed class PasswordFieldDetector : IPasswordFieldDetector
{
    // PublicationOnly: a failure to create it isn't remembered, so the next check tries again.
    private readonly Lazy<IUIAutomation> _automation =
        new(() => (IUIAutomation)new CUIAutomation(), LazyThreadSafetyMode.PublicationOnly);

    public PasswordCheck? CheckFocused() => Check(() => _automation.Value.GetFocusedElement());

    /// <summary>Same check for a specific window, e.g. a control's handle (used by tests).</summary>
    public PasswordCheck? CheckWindow(nint hwnd) => Check(() => _automation.Value.ElementFromHandle(hwnd));

    private static PasswordCheck? Check(Func<IUIAutomationElement?> find)
    {
        IUIAutomationElement? element = null;
        try
        {
            element = find();
            if (element is null)
            {
                return null;
            }

            var isPassword = element.GetCurrentPropertyValue(Uia.IsPasswordPropertyId) is true;
            var window = element.GetCurrentPropertyValue(Uia.NativeWindowHandlePropertyId) is int handle ? (nint)handle : 0;
            return new PasswordCheck(isPassword, window);
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or InvalidOperationException
            or TimeoutException or UnauthorizedAccessException)
        {
            // Focus moved again, or the app is busy, closing or out of reach: we don't know.
            return null;
        }
        finally
        {
            Uia.Release(element);
        }
    }
}
