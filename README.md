![Ember 4.1 for Windows — custom cursors and reactive RGB lighting](docs/images/ember.png)

<p align="center">
  <strong><a href="https://github.com/Amar-cmd/ember-windows/releases/download/v4.1.0/Ember-4.1.0-Windows.zip">Download for Windows ↓</a></strong> &nbsp; · &nbsp;
  <a href="https://github.com/Amar-cmd/ember-windows/releases/latest">Release notes &amp; SHA-256</a> &nbsp; · &nbsp;
  <a href="docs/guide.md">Setup guide</a> &nbsp; · &nbsp;
  <a href="https://github.com/Amar-cmd/ember-windows/issues/new/choose">Report a bug</a>
</p>

**Ember** gives your Windows pointer a soft glow and lets a compatible keyboard react to typing, mouse movement and audio. The cursor works on its own, even on a laptop with no RGB lighting.

## Get started

**Windows 10 or 11** · .NET Framework 4.8 or later · Portable · [MIT license](LICENSE)

1. Download `Ember-4.1.0-Windows.zip`. The EXE is **unsigned**. [Verify the ZIP](docs/guide.md#check-the-download) before opening it.
2. Extract the folder and run **Ember.exe**. Exit any older version from the tray first.
3. In **Cursors**, choose a glow and move over the preview. Select **Use on desktop** to apply the set. **Restore** brings back your Windows cursors.

![Four glow examples with animated Busy and Working cursors](docs/images/cursors.gif)

The examples show four colors. Your applied set shares one glow color, intensity, radius and size. Export individual cursors as CUR or animated ANI files, or save a PNG preview.

<details>
<summary>See the cursor editor</summary>

![Ember’s cursor editor showing an amber glow and controls for color, intensity, radius and size](docs/images/cursor.png)

</details>

## Light up your keyboard

Open **Lighting** to preview all ten effects. To light the keys, choose a detected keyboard and select **Start lighting**. Pick any swatch and open **Fine tune** for RGB, HSV and intensity controls.

| Key pulse | Audio sync |
| --- | --- |
| [![Key pulse with four tap colors and an idle color](docs/images/typing.png)](docs/images/typing.png) | [![Audio sync with its segmented level meter, gain, beat boost and release](docs/images/audio.png)](docs/images/audio.png) |
| Cycle through four colors while typing, then fade to idle. Set how many presses advance the color. | Play a browser video or a local track. The meter follows your default playback device. Sudden peaks bring out the beat color. |

Try **Compass** for swipe direction, **Motion** for speed or **Focus** for a timed color change. [Explore all ten effects](docs/guide.md#choose-an-effect).

<details>
<summary>See Mouse motion and check keyboard compatibility</summary>

![Mouse motion with five speed colors and controls for hold and fade](docs/images/motion.png)

Ember looks for Windows RGB (LampArray), ASUS Aura and a local OpenRGB SDK server. Support depends on your keyboard and its software. Each effect sends one color across the keyboard. Windows RGB may pause when Ember loses focus.

The previews use simulated device data. [Check connections and troubleshooting](docs/guide.md#keyboard-connections).

</details>

## Startup and privacy

**Startup** lets you restore cursors, lighting or both at sign-in. Closing the window keeps Ember in the system tray. Choose **Exit Ember** from the tray to restore Windows cursors and release the keyboard.

Key pulse counts presses without saving what you type. Audio sync reads a playback level without recording audio or using the microphone. [Local data](docs/guide.md#local-data) · [Startup and removal](docs/guide.md#sign-in-and-removal)

<details>
<summary>See startup settings</summary>

![Optional sign-in preferences and the system tray controls](docs/images/startup.png)

</details>

## Build from source

On 64-bit Windows, install the .NET Framework 4.8 Developer Pack and the Windows 10 or 11 SDK. Run the following in PowerShell from the repository root.

```powershell
.\Build.ps1
```

The script compiles the C# and WPF sources, verifies cursor files, tests effects against simulated hardware and checks a temporary startup shortcut. The portable app is written to `build\Ember.exe`.
