using System.IO.Compression;
using System.Text;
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
    private const int PickMacZip = 4102;
    private const long RequiredFreeBytes = 6L * 1024 * 1024 * 1024;

    private TextView _pdLabel = null!;
    private TextView _macLabel = null!;
    private TextView _storageLabel = null!;
    private TextView _status = null!;
    private Button _preflightButton = null!;
    private string? _projectDreamPath;
    private string? _macZipPath;
    private bool _busy;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetPadding(28, 30, 28, 28);
        root.SetBackgroundColor(Android.Graphics.Color.Rgb(20, 24, 34));

        var title = new TextView(this) { Text = "PROJECT DREAM", TextSize = 27 };
        title.SetTextColor(Android.Graphics.Color.White);
        title.SetTypeface(Android.Graphics.Typeface.Create("sans-serif-black", Android.Graphics.TypefaceStyle.Bold), Android.Graphics.TypefaceStyle.Bold);
        root.AddView(title);

        var subtitle = new TextView(this) { Text = "Switch package builder · Android host", TextSize = 14 };
        subtitle.SetTextColor(Android.Graphics.Color.Rgb(150, 180, 220));
        root.AddView(subtitle);

        var explanation = new TextView(this)
        {
            Text = "Select your own macOS Sonic Dream Team 1.10.1 ZIP and Project_Dream.exe. This build prepares and checks the inputs only; conversion and sdt.apk creation are not implemented yet."
        };
        explanation.SetTextColor(Android.Graphics.Color.Rgb(225, 230, 240));
        explanation.SetPadding(0, 22, 0, 18);
        root.AddView(explanation);

        AddSection(root, "1 · Project Dream conversion executable");
        var pdButton = new Button(this) { Text = "Choose Project_Dream.exe" };
        pdButton.Click += (_, _) => PickDocument(PickProjectDream, "application/octet-stream");
        root.AddView(pdButton);
        _pdLabel = AddLabel(root, "Not selected");

        AddSection(root, "2 · macOS Sonic Dream Team 1.10.1");
        var macButton = new Button(this) { Text = "Choose game ZIP" };
        macButton.Click += (_, _) => PickDocument(PickMacZip, "application/zip");
        root.AddView(macButton);
        _macLabel = AddLabel(root, "Not selected");

        AddSection(root, "Workspace");
        _storageLabel = AddLabel(root, "Checking available app storage…");

        _preflightButton = new Button(this) { Text = "Check selected files", Enabled = false };
        _preflightButton.Click += (_, _) => RunPreflight();
        root.AddView(_preflightButton);

        _status = AddLabel(root, "Waiting for both input files.");
        _status.SetTextColor(Android.Graphics.Color.Rgb(255, 210, 110));
        _status.SetPadding(0, 18, 0, 0);

        var scroll = new ScrollView(this);
        scroll.AddView(root);
        SetContentView(scroll);
        RefreshStorage();
    }

    private static void AddSection(LinearLayout root, string text)
    {
        var label = new TextView(root.Context) { Text = text, TextSize = 16 };
        label.SetTextColor(Android.Graphics.Color.Rgb(120, 190, 255));
        label.SetPadding(0, 18, 0, 6);
        root.AddView(label);
    }

    private static TextView AddLabel(LinearLayout root, string text)
    {
        var label = new TextView(root.Context) { Text = text, TextSize = 13 };
        label.SetTextColor(Android.Graphics.Color.Rgb(190, 200, 215));
        label.SetPadding(0, 5, 0, 8);
        root.AddView(label);
        return label;
    }

    private void PickDocument(int requestCode, string mime)
    {
        if (_busy) return;
        var intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType(mime);
        intent.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantPersistableUriPermission);
        StartActivityForResult(intent, requestCode);
    }

    protected override async void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (resultCode != Result.Ok || data?.Data is null ||
            (requestCode != PickProjectDream && requestCode != PickMacZip))
            return;

        SetBusy(true);
        try
        {
            var uri = data.Data;
            try
            {
                ContentResolver?.TakePersistableUriPermission(uri, ActivityFlags.GrantReadUriPermission);
            }
            catch { /* Some document providers do not offer persistable grants. The copy below is immediate. */ }

            string workspace = Path.Combine(FilesDir!.AbsolutePath, "builder_workspace");
            Directory.CreateDirectory(workspace);
            string fileName = requestCode == PickProjectDream ? "Project_Dream.exe" : "Sonic_Dream_Team_macOS.zip";
            string destination = Path.Combine(workspace, fileName);
            _status.Text = "Copying " + fileName + " into app-private storage…";

            await using Stream? input = ContentResolver?.OpenInputStream(uri);
            if (input is null) throw new IOException("Android could not open the selected document.");

            await using (var output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, 1024 * 1024, true))
            {
                await input.CopyToAsync(output, 1024 * 1024);
                await output.FlushAsync();
            }

            var size = new FileInfo(destination).Length;
            if (size == 0) throw new InvalidDataException("The selected file is empty.");

            if (requestCode == PickProjectDream)
            {
                _projectDreamPath = destination;
                _pdLabel.Text = $"Copied Project_Dream.exe · {FormatBytes(size)}";
            }
            else
            {
                _macZipPath = destination;
                _macLabel.Text = $"Copied game ZIP · {FormatBytes(size)}";
            }

            _status.Text = "Input copied successfully.";
            RefreshStorage();
            _preflightButton.Enabled = _projectDreamPath is not null && _macZipPath is not null;
        }
        catch (Exception ex)
        {
            _status.Text = "Input copy failed: " + ex.GetType().Name + ": " + ex.Message;
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void RunPreflight()
    {
        if (_busy || _projectDreamPath is null || _macZipPath is null) return;
        SetBusy(true);
        try
        {
            var exe = new FileInfo(_projectDreamPath);
            using (var stream = File.OpenRead(_projectDreamPath))
            {
                if (stream.Length < 512)
                    throw new InvalidDataException("Project_Dream.exe is too small to be a Windows executable.");
                byte[] header = new byte[64];
                stream.ReadExactly(header);
                if (header[0] != (byte)'M' || header[1] != (byte)'Z')
                    throw new InvalidDataException("Project_Dream.exe does not have a valid MZ header.");
                int peOffset = BitConverter.ToInt32(header, 0x3c);
                if (peOffset < 64 || peOffset > stream.Length - 6)
                    throw new InvalidDataException("The executable has an invalid PE header offset.");
                stream.Position = peOffset;
                byte[] pe = new byte[6];
                stream.ReadExactly(pe);
                if (pe[0] != (byte)'P' || pe[1] != (byte)'E' || pe[2] != 0 || pe[3] != 0)
                    throw new InvalidDataException("The executable has no valid PE signature.");
                ushort machine = BitConverter.ToUInt16(pe, 4);
                if (machine != 0x8664 && machine != 0xAA64 && machine != 0x14c)
                    throw new InvalidDataException($"Unexpected PE machine type: 0x{machine:X4}.");
            }

            int zipEntries;
            using (var archive = ZipFile.OpenRead(_macZipPath))
            {
                var entry = archive.Entries.FirstOrDefault(e =>
                    e.FullName.Replace('\\', '/').Contains("/Contents/Resources/Data/globalgamemanagers", StringComparison.Ordinal));
                if (entry is null)
                    throw new InvalidDataException("The ZIP does not appear to contain a macOS Sonic Dream Team app (globalgamemanagers was not found).");
                zipEntries = archive.Entries.Count;
            }

            long free = new StatFs(FilesDir!.AbsolutePath).AvailableBytes;
            string storage = free >= RequiredFreeBytes
                ? $"Storage check passed · {FormatBytes(free)} free"
                : $"Low storage · {FormatBytes(free)} free; original builder recommends about 6 GiB";
            _storageLabel.Text = storage;
            _status.Text = $"PRE-FLIGHT PASSED: executable header valid ({FormatBytes(exe.Length)}); game ZIP opened ({zipEntries:N0} entries). This is not a conversion test. The builder stages still need to be ported.";
            _status.SetTextColor(Android.Graphics.Color.Rgb(120, 220, 150));
        }
        catch (Exception ex)
        {
            _status.Text = "PRE-FLIGHT FAILED: " + ex.GetType().Name + ": " + ex.Message;
            _status.SetTextColor(Android.Graphics.Color.Rgb(255, 130, 120));
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void RefreshStorage()
    {
        try
        {
            long free = new StatFs(FilesDir!.AbsolutePath).AvailableBytes;
            _storageLabel.Text = $"{FormatBytes(free)} available in app-private storage · target minimum 6 GiB";
        }
        catch (Exception ex)
        {
            _storageLabel.Text = "Storage information unavailable: " + ex.Message;
        }
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        _preflightButton.Enabled = !busy && _projectDreamPath is not null && _macZipPath is not null;
    }

    private static string FormatBytes(long bytes)
    {
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        double value = bytes;
        int unit = 0;
        while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; }
        return value.ToString("0.0") + " " + units[unit];
    }
}
