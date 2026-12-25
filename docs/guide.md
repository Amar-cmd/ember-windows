# Using Ember 4.1

[Download](https://github.com/Amar-cmd/ember-windows/releases/latest) · [Back to the project](../README.md)

## Check the download

Download **Ember-4.1.0-Windows.zip** and **SHA256SUMS.txt** from the same release. In the download folder, open PowerShell and run

```powershell
Get-FileHash .\Ember-4.1.0-Windows.zip -Algorithm SHA256
Get-Content .\SHA256SUMS.txt
```

Compare all 64 characters, ignoring letter case. A match checks the file against the published digest. It cannot verify the publisher’s identity. The EXE is unsigned. If the values differ or you are unsure about a Windows warning, stop and leave your security settings enabled.

Extract the ZIP, exit earlier versions from the tray and run **Ember.exe**. Ember needs Windows 10 or 11 with .NET Framework 4.8 or later. It installs no driver or background service.

## Cursors

Choose **Cursors** and pick a state to preview. Adjust the glow, intensity, radius and size. **Preview background** changes only the sample area. **Use on desktop** applies all four states. After editing, choose **Update desktop** to refresh the active set.

**Export** saves the selected shape. CUR is for Arrow and Link hand. ANI keeps the animation for Busy and Working. PNG saves a still image. Apps that draw their own pointers may ignore your Windows scheme.

**Restore** reloads your saved Windows pointers. If Ember closes unexpectedly and the cursors remain, reapply your scheme in Windows Mouse Properties under **Pointers**.

## Keyboard connections

Open **Lighting**. Pick one connection in the upper-right menu and select **Start lighting**. Choose **Release** before switching devices or rescanning. A controller may also change a logo or accent lights.

| Connection | What to check |
| --- | --- |
| Windows RGB | The keyboard must support LampArray with adjustable RGB channels. Bring Ember to the foreground if the effect pauses. Check Dynamic Lighting priorities on supported Windows 11 devices. |
| ASUS Aura | Requires compatible hardware and the installed Aura SDK. Other Aura effects may pause until you select Release. |
| OpenRGB | Start OpenRGB and enable its local SDK server on 127.0.0.1 port 6742. Ember expects protocol 3 or later and a recognized direct or custom keyboard mode. Choose Rescan. |

If the preview changes but the keys stay dark, check brightness and the selected device. Release control in other lighting tools, then rescan. Reconnect after unplugging the device or restarting its service. OpenRGB restoration is best effort. Single-color keyboards and unsupported controllers can still use the preview. Each effect uses one color across the keyboard.

## Key pulse and Audio sync

**Key pulse** advances through four tap colors and fades back to Idle. Set Keys per color to 1 for a change on each press or raise it for longer runs of the same color. Hold and Fade control the tail. A held key can repeat.

**Audio sync** follows the [Windows playback meter](https://learn.microsoft.com/en-us/windows/win32/api/endpointvolume/nn-endpointvolume-iaudiometerinformation) for the default multimedia output. Play a browser video or local file. The segmented meter follows the signal and the dBFS label shows its peak. Quick rises trigger the Beat color. These are estimated accents, so dialogue can also trigger them.

- Raise **Gain** for quiet audio. Turn it down if the meter stays full.
- Turn **Beat boost** down to zero for pure level tracking, or raise it for stronger accents.
- Shorten **Release** for faster changes. Lengthen it to smooth the tail.
- If the meter stays empty, check that your player uses the default speakers or headphones in shared mode. Exclusive playback may bypass the meter. Allow a moment after switching outputs. The meter can respond even with master volume muted.

## Choose an effect

| Effect | Try this |
| --- | --- |
| Key pulse | Type a few words and pause to see the idle color. |
| Audio sync | Play a video and compare the level meter to the keys. |
| Mouse motion | Set a dark Rest color and a bright Fast color. Lower Full speed for a lighter touch. Hold keeps the peak visible and Fade back controls the return. |
| Compass | Assign different colors to opposing directions and swipe left, then right. Tune the angle and afterglow. |
| Click echo | Give left, right, middle and double clicks different colors. |
| Screen map | Move between the four corners and the center of the active display. |
| Scroll tide | Scroll up and down to build color. Some touchpad gestures omit wheel events. |
| Cursor cues | Hover over a link to see the hand color. Apps with custom pointers may behave differently. |
| Window hop | Switch between apps to advance through your palette. Adjust the step size and crossfade. |
| Focus timer | Pick a duration and five colors. Restart starts another session. |

Select a swatch and enter a HEX value or open **Fine tune** for RGB or HSV. **Intensity** affects the selected color. **Brightness** scales the whole effect. Use arrow keys on sliders for smaller changes. The pointer icon beside **Palette** matches the selected swatch to your glow.

If Mouse motion looks flat, lower Full speed and raise Hold. The meter uses relative mouse travel or desktop pixels per second, whichever registered more travel. Try visibly different colors for each speed.

## Sign-in and removal

1. Keep Ember.exe in a permanent folder. Apply your preferred cursors and start your chosen lighting effect.
2. Under **Startup**, enable **Start Ember with Windows**. Choose which settings to restore at sign-in. Ember creates an **Ember 4** shortcut in your Windows account’s Startup folder. If you move the EXE, disable startup first and enable it again from the new location.
3. Closing or minimizing keeps Ember in the tray. Double-click its icon to reopen. **Exit Ember** releases lighting and restores your saved Windows cursors. Your startup choice stays saved.
4. To uninstall, turn off startup, exit Ember and remove the extracted folder. Keep your preferences if you plan to use Ember again.

## Local data

Key pulse only counts key-down events while its preview is visible or its lighting is active. It does not translate keystrokes into text or save key identities. Audio sync reads a numeric playback level under the same conditions. It never opens media files, records sound or accesses the microphone. Use **Release** and leave the Lighting tab to stop monitoring.

Ember checks the computer model and available lighting devices locally. Input effects use mouse movement, clicks, wheel events, pointer state or changes in the active window. Ember does not record typed text, window titles or a history of movements. OpenRGB uses a connection on this computer. Ember has no telemetry.

Preferences are under `%LOCALAPPDATA%\EmberPointer`. They may include a device identifier. Earlier versions can share color settings. Avoid attaching this folder to public reports. For [issues](https://github.com/Amar-cmd/ember-windows/issues/new/choose), include your Windows version, effect, connection and whether the preview and physical keys respond.
