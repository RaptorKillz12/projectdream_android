# Project Dream Android prototype

This is the first Android-side compatibility milestone for the projectdream_nx builder.

## What it does

- Runs as a native .NET Android application (ARM64).
- Uses Android's Storage Access Framework to select the user's own Project_Dream.exe.
- Copies the selected document into app-private cache storage.
- Attempts to load the IL assembly in the Android .NET runtime and checks for the Android APK builder type and shader resource used by the desktop builder.

## What it does not do yet

This prototype does **not** create sdt.apk. A successful assembly-load check is only an initial compatibility result, not proof that the complete conversion pipeline works on Android.

The existing desktop builder still depends on path-based access, Unix symbolic/hard links in parts of the pipeline, large temporary files, Unity player extraction, and reflected code from the user's executable. Those pieces need Android-specific handling and device testing before the real build button can safely be enabled.

## Build

The GitHub Actions workflow builds an ARM64 debug APK and uploads it as the projectdream-android-prototype artifact.

For local builds with .NET 10 and the Android workload:

```sh
dotnet build tools/android/ProjectDreamAndroid.csproj --configuration Debug --framework net10.0-android -p:RuntimeIdentifier=android-arm64
```

No game data, Project Dream executable, Unity player, or generated APK is included in this repository.
