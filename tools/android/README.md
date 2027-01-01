# Project Dream Android port

This is the Android host application for the `projectdream_nx` Switch-package builder. It is not an Android port of Sonic Dream Team.

## Current milestone: input preflight

- Native .NET 10 Android app targeting ARM64.
- Uses Android's Storage Access Framework to select the user's own `Project_Dream.exe` and macOS game ZIP.
- Copies both selected inputs into persistent app-private `FilesDir/builder_workspace` storage (not temporary cache).
- Checks the executable's DOS/PE header and recognized machine field without loading the entire executable into memory.
- Opens the ZIP central directory and checks for the macOS app's `globalgamemanagers`.
- Reports available app-private storage and warns when below the original builder's approximately 6 GiB working-space recommendation.

This preflight is deliberately not a compatibility verdict. It does not execute Project Dream's reflected methods, download Unity's player, patch game files, or create `sdt.apk`.

## Porting status

The original desktop builder's six stages and Android blockers are documented in [PORTING_NOTES.md](PORTING_NOTES.md). In particular, the desktop builder's hard-link resolver targets glibc's `libc.so.6`, while Android uses Bionic. Desktop symlink/current-directory assumptions and the synchronous console pipeline also need replacing.

The intended output remains the original Switch loader's custom stored/aligned ZIP named `sdt.apk`. It is not installed by Android Package Manager, so Android APK signing is not part of this output format.

## Build

GitHub Actions builds an ARM64 debug APK and uploads it as the `projectdream-android-prototype` artifact.

For local builds with .NET 10 and the Android workload:

```sh
dotnet build tools/android/ProjectDreamAndroid.csproj --configuration Debug --framework net10.0-android -p:RuntimeIdentifier=android-arm64
```

No game data, Project Dream executable, Unity player, or generated `sdt.apk` is included in this repository.
