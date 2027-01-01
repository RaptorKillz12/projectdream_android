using System.Reflection;
using System.Runtime.InteropServices;
using Android.App;
using Android.Content;
using Android.OS;
using Android.Widget;

namespace ProjectDreamAndroid;

[Activity(
    Label = "Project Dream Android",
    MainLauncher = true,
    Exported = true,
    Theme = "@android:style/Theme.Material.Light.NoActionBar",
    ConfigurationChanges = Android.Content.PM.ConfigChanges.Orientation |
                           Android.Content.PM.ConfigChanges.ScreenSize)]
public sealed class MainActivity : Activity
{
    private const int PickProjectDream = 4101;
    private TextView _selected = null!;
    private TextView _status = null!;
    private Button _checkButton = null!;
    private string? _projectDreamPath;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetPadding(28, 36, 28, 28);
        root.SetBackgroundColor(Android.Graphics.Color.Rgb(20, 24, 34));

        var title = new TextView(this) { Text = "PROJECT DREAM", TextSize = 26 };
        title.SetTextColor(Android.Graphics.Color.White);
        title.SetTypeface(Android.Graphics.Typeface.Create("sans-serif-black", Android.Graphics.TypefaceStyle.Bold), Android.Graphics.TypefaceStyle.Bold);
        root.AddView(title);

        var subtitle = new TextView(this) { Text = "Android compatibility prototype", TextSize = 14 };
        subtitle.SetTextColor(Android.Graphics.Color.Rgb(150, 180, 220));
        root.AddView(subtitle);

        var explanation = new TextView(this)
        {
            Text = "This first Android build checks whether your own Project_Dream.exe can load in the Android .NET runtime. It does not build sdt.apk yet. No game files or Project Dream files are included."
        };
        explanation.SetTextColor(Android.Graphics.Color.Rgb(225, 230, 240));
        explanation.SetPadding(0, 28, 0, 22);
        root.AddView(explanation);

        var pickButton = new Button(this) { Text = "Choose Project_Dream.exe" };
        pickButton.Click += (_, _) => PickProjectDreamFile();
        root.AddView(pickButton);

        _selected = new TextView(this) { Text = "No file selected", TextSize = 13 };
        _selected.SetTextColor(Android.Graphics.Color.Rgb(190, 200, 215));
        _selected.SetPadding(0, 12, 0, 20);
        root.AddView(_selected);

        _checkButton = new Button(this) { Text = "Check Android compatibility", Enabled = false };
        _checkButton.Click += (_, _) => CheckAssembly();
        root.AddView(_checkButton);

        _status = new TextView(this) { Text = "Waiting for Project_Dream.exe", TextSize = 14 };
        _status.SetTextColor(Android.Graphics.Color.Rgb(255, 210, 110));
        _status.SetPadding(0, 24, 0, 0);
        root.AddView(_status);
        SetContentView(root);
    }

    private void PickProjectDreamFile()
    {
        var intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("*/*");
        StartActivityForResult(intent, PickProjectDream);
    }

    protected override async void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (requestCode != PickProjectDream || resultCode != Result.Ok || data?.Data is null)
            return;

        try
        {
            _status.Text = "Copying selected file into app storage…";
            _checkButton.Enabled = false;
            var destination = Path.Combine(CacheDir!.AbsolutePath, "Project_Dream.exe");
            await using var input = ContentResolver!.OpenInputStream(data.Data);
            if (input is null)
                throw new IOException("Android could not open the selected document.");
            await using (var output = File.Create(destination))
                await input.CopyToAsync(output);

            _projectDreamPath = destination;
            var info = new FileInfo(destination);
            _selected.Text = $"Selected file: Project_Dream.exe ({info.Length:N0} bytes)";
            _status.Text = "File ready. Run the compatibility check.";
            _checkButton.Enabled = true;
        }
        catch (Exception ex)
        {
            _status.Text = "Could not read file: " + ex.Message;
        }
    }

    private void CheckAssembly()
    {
        if (string.IsNullOrEmpty(_projectDreamPath))
            return;

        _checkButton.Enabled = false;
        _status.Text = "Checking .NET assembly and Android builder entry point…";
        try
        {
            byte[] bytes = File.ReadAllBytes(_projectDreamPath);
            if (bytes.Length < 0x200 || bytes[0] != (byte)'M' || bytes[1] != (byte)'Z')
                throw new InvalidDataException("The selected file is not a Windows PE executable.");

            if (RuntimeInformation.ProcessArchitecture == Architecture.Arm64)
            {
                int peOffset = BitConverter.ToInt32(bytes, 0x3c);
                if (peOffset > 0 && peOffset + 6 < bytes.Length &&
                    BitConverter.ToUInt16(bytes, peOffset + 4) == 0x8664)
                {
                    bytes[peOffset + 4] = 0x64;
                    bytes[peOffset + 5] = 0xAA;
                }
            }

            Assembly assembly = Assembly.Load(bytes);
            Type? builder = assembly.GetType("ProjectDream.Android.ApkBuilder", throwOnError: false);
            string[] resources = assembly.GetManifestResourceNames();
            bool shaderPack = resources.Any(x => x.EndsWith("Shaders.shader-android.bin", StringComparison.Ordinal));

            if (builder is null || !shaderPack)
            {
                _status.Text = "Loaded, but this file is missing the Android builder or shader resources expected by this project.";
                return;
            }

            _status.Text = "PASS: Project_Dream.exe loaded and its Android builder resources were found. This does not yet prove that all conversion dependencies and file operations work on Android.";
        }
        catch (Exception ex)
        {
            _status.Text = "COMPATIBILITY CHECK FAILED: " + ex.GetType().Name + ": " + ex.Message;
        }
        finally
        {
            _checkButton.Enabled = true;
        }
    }
}
