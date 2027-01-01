# Android port investigation

This document records source-verified findings from `aks796/projectdream_nx` and the current Android prototype. It is a porting plan, not a claim that the builder already runs on Android.

## Scope

The Android app is a host-side builder for the Switch port. Its output remains `sdt.apk`, a stored ZIP consumed by the Switch loader. It is not an Android-installable game APK. The Switch runtime in `source/` and `vkdk/` is not part of the Android builder app.

## Original builder execution path

1. `Program.Main/Run` obtains the macOS game input, the user's `Project_Dream.exe`, output location, and optional cached Unity AndroidPlayer directory.
2. `ProjectDream` reads the supplied PE file, loads it with `Assembly.Load(byte[])`, resolves embedded dependency DLLs from its resources, and locates `ProjectDream.Android.ApkBuilder` plus `Shaders.shader-android.bin`.
3. `MacGame` opens either a macOS app directory or ZIP archive. It enumerates app Contents paths and streams individual files.
4. `UnityPlayer.Get` reads Unity's download URL and SHA-256 from the supplied executable's `tool-downloads.json` resource. It streams the Unity 2022.3.54f1 macOS .pkg response, parses XAR -> gzip CPIO, extracts only three required Android ARM64 player files, and verifies the complete download hash.
5. `Steps` runs the conversion:
   - `Shaders`: uses Project Dream's ShaderRead and AssetDocument APIs to replace shader objects in the relevant Unity assets.
   - `Catalog`: calls Project Dream's Addressables.UpdateCatalog and rewrites the local Addressables settings.
   - `GameManagers`: calls Project Dream asset APIs to change graphics API/player settings and shader defines.
   - `GameAssembly`: calls Project Dream's ThinArm64 and PatchGameAssembly routines on the macOS Mach-O.
   - `LibUnity`: calls Project Dream's PatchLibUnity routine on Unity's Android ARM64 libunity.so.
   - `Apk`: embeds Project Dream's own loader and gamepatches resources, then writes the original game files and converted files into a custom uncompressed ZIP with 4 KiB-aligned payloads.
6. The output is `switch/projectdream_nx/sdt.apk`.

## Android compatibility blockers confirmed in source

These are concrete items to solve before exposing a real Build button:

- **Windows path emulation:** `ProjectDream.PathsFor` creates a symbolic link named `\\?\\` to `/` and changes the process current directory. Android app-private storage and SELinux behavior need a device test; the desktop path trick should not be assumed to work.
- **Native hard-link call:** `Steps.Catalog` calls `Unix.Link`. Its resolver explicitly tries `libc.so.6` when `OperatingSystem.IsLinux()`. Android uses bionic, not glibc's `libc.so.6`; this resolver is not Android-safe and must be replaced with an Android-compatible implementation or a no-hardlink alternative.
- **Path-based file access:** `MacGame`, `Steps`, `UnityPlayer`, and `ApkZip` use normal filesystem paths and create many intermediate files. SAF content URIs are not filesystem paths. The app must either stream/copy user-selected inputs into app-owned storage with sufficient free space, or refactor these abstractions to accept streams/document handles.
- **Input scale and free space:** `Program.Run` warns when less than 6 GiB is free. The final package is multi-gigabyte and the conversion creates additional working copies. The Fire tablet's available app-specific storage must be checked before starting; CacheDir is not an appropriate durable workspace.
- **Synchronous long-running work:** Unity download, conversion, and ZIP writing are synchronous console operations. Android UI work must run off the main thread, support cancellation, report progress, and survive activity recreation without losing the job.
- **Runtime compatibility:** `ProjectDream` targets a supplied executable described in `PLAN.md` as a .NET 6 WinForms tool. The desktop builder's successful `Assembly.Load` is not proof that all of its framework references, reflected APIs, embedded libraries, and invoked methods are compatible with .NET 10 for Android. Validate each reflected call on Android.
- **Desktop-only assumptions:** `Program` uses console interaction, `Environment.ProcessPath`, current-directory semantics, `DriveInfo`, and desktop output-folder conventions. These must be replaced by Android UI and app-owned storage APIs.
- **APK signing is not required for this output:** `sdt.apk` is the Switch loader's data container, not an app installed by Android Package Manager. Preserve the custom stored/aligned ZIP format; do not add Android APK signing as a prerequisite.

## ASTC / texture conversion

The checked-in builder intentionally omits texture transcoding because the Switch Tegra GPU can sample the macOS build's BC textures. This Android host app still creates the Switch-targeted `sdt.apk`; it does not turn the game into an Android-native game. Do not enable ASTC conversion merely because the *builder UI* runs on Android. Texture format decisions belong to the output target and the Switch loader's documented requirements.

## Recommended implementation sequence

1. Keep the current Android project as the UI shell; stop treating a successful assembly-load probe as a complete compatibility test.
2. Add a preflight screen that selects the user's macOS 1.10.1 ZIP and Project_Dream.exe through SAF, copies them into app-specific external files storage, verifies sizes/signatures, and checks free space.
3. Port the builder's core classes into a shared library with explicit filesystem/workspace abstractions. Keep the conversion calls into the user's Project_Dream.exe via reflection.
4. Replace the glibc hard-link resolver with a platform-neutral catalog update strategy. Remove desktop symlink/current-directory tricks where possible.
5. Convert the six steps into an async, cancellable job with progress events. Keep the existing ZIP layout and byte alignment unchanged.
6. Build on GitHub Actions, then test each stage on the Fire HD 10. A successful CI compile is not a runtime test.
7. Compare the produced ZIP's entry names, compression method, alignment, and checksums with a known-good desktop output before calling the port complete.

## Files inspected

- `PLAN.md`
- `tools/builder/Program.cs`
- `tools/builder/ProjectDream.cs`
- `tools/builder/Steps.cs`
- `tools/builder/UnityPlayer.cs`
- `tools/builder/MacGame.cs`
- `tools/builder/ApkZip.cs`
- `tools/builder/ProjectDreamBuilder.csproj`
- Current prototype: `tools/android/MainActivity.cs`, `ProjectDreamAndroid.csproj`, `MainApplication.cs`, and `README.md`

No proprietary game files or Project Dream executable were fetched or added. No Android device runtime test was performed as part of this inspection.
