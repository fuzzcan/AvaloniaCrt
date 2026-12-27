using Avalonia.Controls;
using Avalonia.Input;

namespace AvaloniaCrt.Demo;

/// <summary>
/// A ComboBox that ignores the mouse wheel while closed, so scrolling the page past it cannot
/// change its value. The wheel event is left for the page's scroll viewer.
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
