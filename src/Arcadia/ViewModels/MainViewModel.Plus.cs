using System.Windows.Media;
using CommunityToolkit.Mvvm.Input;

namespace Arcadia.ViewModels;

/// <summary>ARCADIA+: the immersive look of the default interface (see Controls.Fx and Controls.AuroraBackground).</summary>
public partial class MainViewModel
{
    /// <summary>
    /// Asks the window to switch ARCADIA+ on (true) or off: it plays the transition and changes
    /// <see cref="Models.AppSettings.ArcadiaPlus"/> in its middle.
    /// </summary>
    public event Action<bool>? ArcadiaPlusRequested;

    [RelayCommand]
    private void ToggleArcadiaPlus()
    {
        var on = !Settings.ArcadiaPlus;
        if (ArcadiaPlusRequested != null) ArcadiaPlusRequested(on);
        else Settings.ArcadiaPlus = on;
    }

    /// <summary>Graphics card able to run the effects smoothly (WPF rendering tier 2: full hardware acceleration).</summary>
    public static bool HasFullGraphicsAcceleration => RenderCapability.Tier >> 16 >= 2;

    public string ArcadiaPlusAdvice => HasFullGraphicsAcceleration
        ? "Votre carte graphique gère ces effets sans problème."
        : "Votre PC n'a pas d'accélération graphique complète : ARCADIA+ risque d'être saccadé, le mode léger est conseillé.";
}
