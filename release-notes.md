# Release Notes

## 1.3.0
**This version is not signed yet.** Windows may warn you when you open the installer, and Smart App Control blocks the app on PCs where it is on. A signed version is planned.

- The window has two new sizes. **View > Small widget** shows every effect, the on/off switch and the brightness. **View > Mini widget** is a slim bar with the current effect and arrows to change it. The system tray menu has them too, and the app opens in the size you used last.
- Widgets stay in front of other windows. You can turn that off in **Settings > Appearance**.
- Zoom is no longer in the View menu. The app follows the text size and display scale of Windows, and Ctrl with +, - or 0 still zooms the full window.

## 1.2.0
**This version is not signed yet.** Windows may warn you when you open the installer, and Smart App Control blocks the app on PCs where it is on. A signed version is planned.

- Minimizing the app now hides it in the system tray, next to the clock. Click its icon to open the app again, or right-click it to turn the lights on or off, choose an effect, change the brightness or exit.
- **Settings > Appearance** has two new switches: one to minimize to the taskbar as before, and one to keep the app in the system tray when you close its window.
- Starting the app while it is already running shows its window.
- The installed app is a third smaller, and the download is about a quarter smaller. An update removes the files that are no longer needed.

## 1.1.1
**This version is not signed yet.** Windows may warn you when you open the installer, and Smart App Control blocks the app on PCs where it is on. A signed version is planned.

- Lights can follow your music. Choose **Music** and they move with whatever your PC plays, in two colors you pick. The app listens only while this effect is on, never uses the microphone, and saves or sends no sound.
- Ten new effects: Aurora, Ocean, Rain, Comet, Lightning, Candle, Heartbeat, Lava, Cycle and Gradient. AI assistants can choose them too.
- The effects are in groups, and their color, speed and brightness stay in view while you browse.
- A new installation no longer turns on the Elgato brand by itself, because it replaced the button pictures of a Stream Deck with plain colors. If 1.1.0 did this to yours, turn off Elgato in **Settings**, press **Apply and scan**, then restart the Stream Deck app.
- Fans and strips on motherboard headers light up without entering a number first. Every header starts with 60 LEDs, and you can still set the exact count. A header that you set to 0 stays off.

## 1.1.0
**This version is not signed yet.** Windows may warn you when you open the installer, and Smart App Control blocks the app on PCs where it is on. A signed version is planned.

- New app icon, also on the taskbar after an update, and a redesigned About window that also says when an update check fails.
- New home screen that draws your hardware with its live lights, and built-in effects for all your devices: Wave, Fire, Starlight, Spectrum, Breathing, Static and Off, with color, speed and brightness. They work without Razer Synapse, which stays the default.
- You can use your own picture of each device. It stays on your PC, and the live colors glow behind it.
- New setup helper: choose "Lights not working?" to see why a light doesn't respond, and fix most causes with one click.
- AI assistants that support MCP can list your devices, change the effect and explain why a light doesn't respond. This is off until you turn it on in Settings, under AI assistants.
- The app recognizes the brands in your PC. A new installation turns them on for you, except memory and brands with a hardware risk, which are listed first in Settings.
- The app no longer says "No devices found" while it is still looking for them.
- Fixed the blank white or grey window at startup. The installer now includes the lighting engine, and the app always opens and says what it is waiting for.
- New interface with status for the engine and Synapse, and a searchable brand list.
- Rounded corners, sharp text on mixed-scale monitors and no white flash at startup on Windows 11.
- The lighting service keeps running and retries when the engine or Razer Synapse is missing or stops.
- Less work for static effects, and one failing device no longer stops the others from updating.
- Moved from OpenRGB 0.9 to 1.1. The WinRing0 driver that Windows Defender flags is gone. Memory lighting is a new option in the installer, off by default, that adds the PawnIO driver for you.
- Nearly 1,000 more device names and 31 more brands are listed. Existing installs get them without losing their settings.
- The File, View and Help menu items work with the mouse. Clicks on them were taken as dragging the window.
- **Help > Contact support** opens an email to the maintainer.
- Full screen keeps the menus and shows an "Exit full screen" button.
- Esc closes dialogs, and closing the hardware risk warning always leaves the brand off.
- Update checks and Report issue now use this repository.
- Credits the Chroma Control Contributors, whose MIT-licensed code this app is based on, and includes the licenses of OpenRGB and the other bundled components.
- Moved from .NET 8, which is out of support, to .NET 10.
- Each release now has a SHA-256 checksum, a virus scan result and a certificate that shows which code it was built from.

## 1.0.4
- Improved the device lighting screen with clearer device context and LED layout controls.
- Added visible feedback when LED zone sizes are applied.
- Improved lighting update handling to reduce rapid-frame flicker.
- Updated the GitHub Pages site with refreshed branding, RGB visuals, copy, and favicon assets.
- Improved installer and prerequisite handling for supported Windows systems.
- Installer remains Windows x64 and requires supported OpenRGB/Razer Synapse hardware.

## 1.0.0
- Rebrand to Chroma RGB Connect.
- New icon and favicon assets from the local icons folder.
- Updated GitHub links, issue templates, and cleanup across the repo.
- App and service stability hardening retained from the previous maintenance pass.
