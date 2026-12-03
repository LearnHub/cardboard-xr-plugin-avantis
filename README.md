Avantis Custom Google Cardboard XR Plugin for Unity
===================================================
This branch, `develop`, holds the code for Avantis' modified Cardboard XR Plugin.

For the upstream/original cardboard code, see the "master" branch.

## Native Cardboard SDK

This project relies on this native Cardboard SDK [as an AAR file](Runtime/Android/GfxPluginCardboard.aar).
This AAR is created from the [`develop` branch of this fork](https://github.com/LearnHub/cardboard-sdk-avantis).

### Updating the AAR

When the native SDK is changed, the AAR must be rebuilt and copied here. With both repositories
checked out side by side:

```bash
cd cardboard-sdk-avantis
./gradlew :sdk:clean :sdk:copyAarToUnityPlugin
```

This builds the release AAR and copies it to `Runtime/Android/GfxPluginCardboard.aar`. If this
repository is checked out elsewhere, add `-PunityPluginDir=<path to this repository>`.

Then commit the updated AAR to this repo and bump the version in `package.json`.

## Resolution and sharpening

Unity renders each eye smaller than the screen shows it, and the plug-in enlarges the picture as
it corrects for the lenses. Both are set in the Cardboard XR Plugin settings and baked into the
build.

- **Resolution.** How large each eye is rendered, given in one of two ways (*Resolution Mode*).
  The size is rounded to the nearest multiple of 16 pixels either way, and the native SDK logs
  it when rendering starts ("each eye rendered at ...", tag `CardboardXRUnity`).
  - **Target Eye Width**, the default from 1.36.8, is a width in pixels, the same on every
    headset. The height follows the shape of the headset's screen, and a screen narrower than
    the width is rendered at its own size. At 1056 a CVR355128 (1832 x 1920 for each eye) renders 1056 x 1104 and a CVR255
    (1280 x 1440) renders 1056 x 1184, so both show much the same picture for much the same GPU
    cost.
  - **Share Of Screen** is a percentage of the headset's own screen on each axis: 58% in the
    Balanced preset. A CVR355128 then renders 1056 x 1120 but a CVR255 only 736 x 832, about
    half the pixels, although it has the GPU time for more. It was the only way before 1.36.8.

  A project that upgrades to 1.36.8 moves to Target Eye Width at 1056, whatever share of the
  screen it had chosen: a CVR355128 at the Balanced preset is all but unchanged, and a CVR255
  renders about twice the pixels. Choose Share Of Screen to keep the old sizes.
- **Sharpening.** How strongly the picture is sharpened as it is enlarged: 0 turns it off and
  0.25 is the default. Each pixel is sharpened against its four neighbours, less where the
  contrast is already high, so that text gains no bright or dark fringe. The picture is the same
  with reprojection on or off.
- **Cost of sharpening.** About 2 ms of GPU time for each refresh of a CVR355128 at any strength
  above 0, and nothing at 0. With reprojection on, that is paid 72 times a second.

To try a strength on a device without a new build, set `debug.avn.cardboard.sharpen` before
starting the app. It replaces the build's setting until the device restarts or it is cleared:

```bash
adb shell setprop debug.avn.cardboard.sharpen 0.12
adb shell "setprop debug.avn.cardboard.sharpen ''"
```

Anti-aliasing (MSAA) is not a plug-in setting: it comes from the project's render pipeline asset.

## Reprojection

Without reprojection the display shows a new picture only when Unity finishes a frame, so an app
that renders more slowly than the display refreshes judders whenever the head turns. With it, the
plug-in redraws the last finished frame on every refresh, turned to where the head is by then, so
head movement stays smooth at the display's rate (72 Hz on a ClassVR headset) whatever rate the
app manages.

It is on by default from 1.36.7 and is chosen once, when the app starts. A project whose Cardboard
settings were saved with an earlier version keeps the choice stored in them. It can be changed in
two places:

- **In the Unity project:** tick *Reprojection* in the Cardboard XR Plugin settings (Project
  Settings, XR Plug-in Management, Cardboard XR Plugin). The setting is baked into the build.
- **On a device:** the system setting `CLASSVR_CARDBOARD_REPROJECTION` overrides the build: `1`
  turns it on and `0` turns it off. Remove the setting to go back to what the build asks for.
  The app must be restarted for a change to take effect.

  ```bash
  adb shell settings put system CLASSVR_CARDBOARD_REPROJECTION 1
  adb shell settings delete system CLASSVR_CARDBOARD_REPROJECTION
  ```

What to expect:

- **OpenGL ES 3 on Android only.** Under Vulkan the setting does nothing. Single-pass and
  multi-pass rendering both work.
- **Only head rotation is corrected.** Things that move in the scene, and the camera rig when the
  app turns or moves it, still update at the app's own frame rate. Anything drawn in the scene
  to stay fixed to the head, such as a reticle or a heads-up display, will shake when the app
  drops frames. For a reticle, use the head-locked layer described below. The plug-in's own
  tilt-to-spin turn (see below) is corrected, as a turn of the head is.
- **Soft edges.** When the head turns quickly and the app is slow, the part of the view that has
  not been rendered yet is filled by carrying the edge of the picture outwards and fading it to
  black, until the next frame arrives.
- **Cost.** About 105 MB more graphics memory (a second full-screen surface, and three sets of
  eye textures instead of one), and a GPU-bound app renders roughly 10 to 15% fewer frames,
  because the display is now redrawn 72 times a second however slow the app is. Measured on a
  CVR355128 at the Balanced (58%) resolution.

The picture is drawn on a second surface laid over Unity's own while VR is running, by a thread in
the native SDK; see `sdk/unity/android/reprojection.h` in the native SDK for how it works. If that
surface cannot be set up, the plug-in presents through Unity as it does with reprojection off.

While it runs, the native SDK logs a line every five seconds under the tag `CardboardSDK`: the
refreshes drawn and how many were late, the new frames Unity delivered, and the GPU time of the
reprojection's own draw.

### Head-locked layer (reticle)

`Google.XR.Cardboard.HeadLockedLayer` draws one flat picture fixed to the head: a rectangle
straight ahead of the point midway between the eyes. The plug-in draws it after the picture has
been turned for the head, on every refresh, so it stays in the middle of the view however slowly
the app renders. Each eye sees it from where that eye is, so it appears at the distance given.

```csharp
if (HeadLockedLayer.IsAvailable)
{
    // Every frame the reticle should show: texture, metres ahead, size in metres, tint
    HeadLockedLayer.Show(reticleTexture, hitDistance, new Vector2(0.06f, 0.06f), Color.white);
}
else
{
    // Reprojection is not drawing the display: draw the reticle in the scene as before
}
```

- **Check `IsAvailable` every frame.** It is true only while reprojection is drawing the display,
  and can change while the app runs. When it is false the layer is not shown at all.
- **Call `Show` every frame.** The layer goes by itself a few frames after the last call, and
  `Hide` takes it away at once. A change of distance, size or tint needs no new texture.
- **A picture that changes** should be drawn into a different texture each time (two or three
  taken in turn), not over the one being shown. Pass `premultipliedAlpha: true` for a
  RenderTexture that a camera has drawn over transparent black.
- **It is drawn over everything.** Nothing in the scene can hide it, and it is not part of the
  ClassView picture.
- **The distance** is in metres of the head's own space: divide a distance in the scene by the
  scale of the camera rig.

To check the geometry on a headset lying still, set `debug.avn.reprojection.test` before starting
the app: `1` replaces the head tracker with a head that sways and reprojects it away, so the
picture should stand still; `2` shows the same sway without the correction. Set it back to `0`
afterwards.

## Tilt-to-spin

Tilting the head towards a shoulder turns the viewer about the vertical, for someone who cannot
turn round where they sit. The plug-in does the turning itself and adds it to the head pose it
reports, so the camera turns with no rig or script in the app. The turn is faster the further the
head is tilted and slower when looking up or down.

It is done in the plug-in because of reprojection. A turn that the app applies to a camera rig
moves on only with each of the app's frames, so the world steps round whenever the app renders
more slowly than the display refreshes. The plug-in's turn moves on at every refresh and is
reprojected as a turn of the head is, so it stays smooth. Without reprojection it moves at the
app's rate, as a rig would. Android only.

It is on by default:

- **In the Unity project:** untick *Tilt To Spin* in the Cardboard XR Plugin settings to build an
  app without it.
- **While the app runs:** `Google.XR.Cardboard.TiltToSpin` switches it and sets how it feels.

```csharp
TiltToSpin.Disable();            // stop turning; the viewer stays turned as they are
TiltToSpin.Enable();             // 14.3 degree dead zone, 229 degrees a second top speed
TiltToSpin.Enable(11.5f, 229f);  // or with a dead zone and top speed of the app's choosing
TiltToSpin.Reset();              // face the way the head tracker says again
float turned = TiltToSpin.YawDegrees;
```

- **An app that already turns the viewer from the head's tilt** must switch one of the two off,
  or the viewer turns twice. `TiltToSpin.IsAvailable` says whether the plug-in can do it.
- **The turn is part of the head pose.** The camera's local rotation includes it, and so does its
  position, which swings round the neck as it does for a real turn. The camera rig is not moved.
- **`Api.Recenter()` undoes the turn** as well as recentring the head tracker.
- **The top speed is not reached in practice:** the speed is the top speed times how far the
  sine of the tilt is past the dead zone, times a factor that falls to nothing looking straight
  up or down.

Original Readme:
================

> [!IMPORTANT]
> Do not file issues here. Please file issues at the [Cardboard SDK repository](https://github.com/googlevr/cardboard/issues) to report any bugs, ask questions or request specific features.

Google Cardboard XR Plugin for Unity
====================================
Copyright 2020 Google LLC

This SDK provides everything you need to create your own Virtual Reality (VR)
experiences for Google Cardboard in Unity 6000.0.58f2 or later. It supports
essential VR features, such as:

 * Motion tracking
 * Stereoscopic rendering
 * User interaction via the viewer button

With these capabilities you can build entirely new VR experiences, or enhance
existing apps with VR capabilities.


## Get started

To get started with the Google Cardboard XR Plugin for Unity, see:

* [Quickstart for Unity](//developers.google.com/cardboard/develop/unity/quickstart)


## API reference

* [Google Cardboard XR Plugin for Unity API Reference](//developers.google.com/cardboard/reference/unity)


## Release notes

The SDK release notes are available on the
[releases](//github.com/googlevr/cardboard-xr-plugin/releases) page.


## Roadmap

The project roadmap is available on the
[Projects](https://github.com/googlevr/cardboard/projects/1) page.


## Contributing

Please read and follow the steps in [CONTRIBUTING.md](/CONTRIBUTING.md) file.


## License

Please see the [LICENSE.md](/LICENSE.md) file.


## Brand guidelines

The "Google Cardboard" name is a trademark owned by Google and is not included
within the assets licensed under the Apache License 2.0. Cardboard is a free
and open-source SDK that developers can use to create apps that are compatible
with the Google Cardboard VR platform. At the same time, it's important to make
sure that people don't use the "Google Cardboard" mark in ways that could
create confusion.

The guidelines below are designed to clarify the permitted uses of the "Google
Cardboard" mark.

**Things you can do**:

* Use the "Google Cardboard" mark to describe or refer to apps developed with
  the Cardboard SDK in ways that would be considered "fair use."
* Use the "Google Cardboard" mark to make truthful factual statements regarding
  the compatibility or interoperability of your app. For example, "This app is
  compatible with Google Cardboard" or "This app works with Google Cardboard."

**Things you can't do**:

* Don't use the "Google Cardboard" mark in a manner that implies that Google has
  endorsed or authorized your app or that makes your app appear to be an
  official Google product. For example, you shouldn't reference your product as
  "an official Google Cardboard app."
* Don't incorporate the "Google Cardboard" mark into your own product names,
  service names, trademarks, logos, or company names.
* Don't display the "Google Cardboard" mark in a manner that is misleading,
  unfair, defamatory, infringing, libelous, disparaging, obscene or otherwise
  objectionable to Google.
* Don't alter or distort the "Google Cardboard" mark. This includes modifying
  the mark through hyphenation, combination or abbreviation. For example, don't
  say "G Cardboard" or "Google-Cardboard."

In addition to these guidelines, please ensure that you follow the trademark
usage guidelines available here:
https://www.google.com/permissions/logos-trademarks/.
