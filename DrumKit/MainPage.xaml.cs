using DrumKit.Services;

namespace DrumKit;

public partial class MainPage : ContentPage
{
    private readonly IDrumSoundService _drumSoundService;

    public MainPage(IDrumSoundService drumSoundService)
    {
        InitializeComponent();
        _drumSoundService = drumSoundService;
    }

    private async void OnDrumPadClicked(object sender, EventArgs e)
    {
        if (sender is not Button button) return;

        var drumName = button.CommandParameter as string;
        if (string.IsNullOrEmpty(drumName)) return;

        _drumSoundService.Play(drumName);
        await AnimatePadAsync(button);
    }

    /// <summary>Brief scale-bounce animation to give tactile feedback.</summary>
    private static async Task AnimatePadAsync(Button button)
    {
        await button.ScaleTo(0.91, 55, Easing.CubicIn);
        await button.ScaleTo(1.00, 80, Easing.CubicOut);
    }
}
