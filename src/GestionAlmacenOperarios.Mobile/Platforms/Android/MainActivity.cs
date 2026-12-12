using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using GestionAlmacenOperarios.Shared;

namespace GestionAlmacenOperarios.Mobile;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        ReadScan(Intent);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        ReadScan(intent);
    }

    private static void ReadScan(Intent? intent)
    {
        var data = intent?.GetStringExtra("com.symbol.datawedge.data_string")
            ?? intent?.GetStringExtra("data");
        if (!string.IsNullOrWhiteSpace(data))
        {
            FloorDevices.PublishScan(data);
        }
    }
}
