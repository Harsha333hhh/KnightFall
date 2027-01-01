# KnightFall

Offline, single-player medieval combat game for Android. Unity 6.3 LTS, URP, C#.

**Status: early prototype source. It has not been opened in Unity, built into an APK or run on a phone.**
See [Docs/STATUS.md](Docs/STATUS.md).

## Download the APK

**[KnightFall Android build (Releases)](https://github.com/Harsha333hhh/KnightFall/releases)**

No APK has been built yet. It appears there after the first successful GitHub build, which needs the
three Unity secrets described below. Until they are added, the workflow fails on purpose.

## Get an APK

### On your own computer
1. Install Unity Hub, then editor 6000.3.26f1 with **Android Build Support** (including SDK, NDK, OpenJDK).
2. Open this folder as a project.
3. Menu **KnightFall > Build Android APK**. Output: `build/Android/KnightFall.apk`.

To try it in the editor, choose **KnightFall > Set Up Project**, open `Assets/Generated/Main.unity`, press Play.

### With GitHub Actions
Add three repository secrets (Settings > Secrets and variables > Actions): `UNITY_LICENSE`
(contents of your `.ulf` file), `UNITY_EMAIL`, `UNITY_PASSWORD`.
[How to get them](https://game.ci/docs/github/activation/). Then run the workflow from the Actions tab.
The APK is published to Releases and attached to the run as `KnightFall-apk`. Never commit the licence file.

## Controls
- Left side: movement (push fully to run). Right side: look.
- Light / Heavy: tap for a side cut, swipe sideways to pick the side, up for overhead, down to thrust.
- Block (hold; raise just before impact to parry), Dodge, Feint, Camera.
- Editor keys: WASD, right mouse to look, J/L/I/K attacks, H heavy, Shift block, Space dodge, F feint, V camera.

## Layout
- `Assets/KnightFall/Core`: combat rules, no Unity dependency, tested with `dotnet run --project Tests/CoreTests`.
- `Assets/KnightFall/Runtime`: Unity behaviour (movement, weapon tracing, AI, camera, UI, effects).
- `Assets/Editor`: project setup and APK build.
