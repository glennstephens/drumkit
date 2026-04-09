using UIKit;

namespace DrumKit;

internal class Program
{
    // The main entry point of the Mac Catalyst application.
    private static void Main(string[] args)
        => UIApplication.Main(args, null, typeof(AppDelegate));
}
