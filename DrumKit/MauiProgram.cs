using DrumKit.Services;

namespace DrumKit;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();

        builder.UseMaui();

        builder.Services.AddSingleton<IDrumSoundService, DrumSoundService>();
        builder.Services.AddSingleton<MainPage>();
        builder.Services.AddSingleton<App>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
