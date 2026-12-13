using System.Windows.Controls;
using System.Windows.Input;

namespace MRS;

internal static class SliderWheel
{
    internal static void Enable(Slider slider,double step,bool extraFine=true,Action? changed=null,bool requireFocus=true)
    {
        int remainder=0;
        slider.SmallChange=step;
        // The wheel scrolls the panel until the slider is clicked; then it fine-tunes (field: panels barely scrolled over sliders).
        string wheel=(requireFocus?"Click, then mouse wheel to fine-tune":"Mouse wheel to fine-tune")+(extraFine?" (Shift: 10× finer)":"");
        slider.ToolTip=slider.ToolTip is string tip&&tip.Length>0?tip+"\n"+wheel:wheel;
        slider.AutoToolTipPlacement=System.Windows.Controls.Primitives.AutoToolTipPlacement.TopLeft;slider.AutoToolTipPrecision=2;
        slider.MouseLeave+=(_,_)=>remainder=0;
        slider.PreviewMouseWheel+=(_,e)=>
        {
            if(!slider.IsEnabled||requireFocus&&!slider.IsKeyboardFocusWithin)return;
            e.Handled=true;
            remainder+=e.Delta;
            int ticks=remainder/120;remainder%=120;
            if(ticks==0)return;
            double increment=step*(extraFine&&Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?.1:1);
            double value=Math.Clamp(Math.Round(slider.Value+ticks*increment,8),slider.Minimum,slider.Maximum);
            if(value==slider.Value)return;
            slider.SetCurrentValue(Slider.ValueProperty,value);
            changed?.Invoke();
        };
    }
}
