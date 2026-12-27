using Avalonia.Controls;
using Avalonia.Input;

namespace AvaloniaCrt.Demo;

/// <summary>
/// A dropdown the mouse wheel doesn't change while it's shut, so scrolling the page past one can't
/// alter it. The wheel is left for whatever scrolls the page.
/// </summary>
public class WheelSafeComboBox : ComboBox
{
    protected override Type StyleKeyOverride => typeof(ComboBox);

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        if (IsDropDownOpen)
        {
            base.OnPointerWheelChanged(e);
        }
    }
}
