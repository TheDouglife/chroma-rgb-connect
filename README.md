<p align="center">
	<img src="social.png" alt="Chroma RGB Connect, one app for your PC's lights, with or without Razer Synapse. Beside it, the app shows PC parts lit in green and blue, and a panel with Music, Synapse and the built-in effects." width="960">
</p>

<p align="center">
	<a href="https://github.com/TheDouglife/chroma-rgb-connect/releases"><img src="https://img.shields.io/github/v/release/TheDouglife/chroma-rgb-connect?style=flat-square&label=latest%20release" alt="Latest release"></a>
	<a href="https://github.com/TheDouglife/chroma-rgb-connect/actions/workflows/ci.yml"><img src="https://img.shields.io/github/actions/workflow/status/TheDouglife/chroma-rgb-connect/ci.yml?style=flat-square&label=CI" alt="CI status"></a>
	<a href="https://github.com/TheDouglife/chroma-rgb-connect/blob/main/LICENSE"><img src="https://img.shields.io/github/license/TheDouglife/chroma-rgb-connect?style=flat-square" alt="MIT license"></a>
	<a href="https://github.com/TheDouglife/chroma-rgb-connect/issues"><img src="https://img.shields.io/github/issues/TheDouglife/chroma-rgb-connect?style=flat-square" alt="Open issues"></a>
</p>

# Chroma RGB Connect

Chroma RGB Connect controls the RGB lights in your Windows PC from one app, even when the parts come from different brands. Let them follow Razer Synapse, or use the effects built into the app.

**[Download the installer](https://github.com/TheDouglife/chroma-rgb-connect/releases/latest)** · [Website](https://thedouglife.github.io/chroma-rgb-connect/) · [Release notes](release-notes.md)

## What it does

- **Shows your hardware with its live lights.** The Home screen draws each device and the colors it has right now. You can use your own picture of a device instead, and it stays on your PC.
- **Follows Razer Synapse.** Your other lights match the effect you choose in Synapse. This is the default.
- **Has its own effects.** Sixteen effects, such as Aurora, Fire, Rain, Comet and Wave, work without Synapse, with settings such as color, speed and brightness.
- **Follows your music.** Lights can move with whatever your PC plays. The app never uses the microphone, and saves or sends no sound.
- **Stays out of the way.** Minimize the app to the system tray, and right-click its icon to turn the lights on or off, choose an effect or change the brightness.
- **Finds your brands.** The app recognizes many of the brands in your PC and turns them on for you. Memory and brands with a known hardware risk stay off until you turn them on.
- **Works with AI assistants.** Apps that support MCP, such as Claude Desktop, can list your devices and change the effect. This is off until you turn it on in **Settings**.

<p align="center">
	<img src=".github/images/home.webp" alt="The Home screen with the Starlight effect in blue. Cards show a motherboard with two light rings, two memory sticks and a graphics card. A panel on the right holds Music, Synapse, the effects, color, speed and brightness." width="960">
</p>

<p align="center"><sub>The Home screen, with sample lighting.</sub></p>

## Will it work with my hardware?

The app reaches your lights through [OpenRGB](https://openrgb.org/) 1.1, which lists devices from more than 130 brands. A listed device can still behave differently on your PC. If yours doesn't respond, check the [issues](https://github.com/TheDouglife/chroma-rgb-connect/issues) or open a new one.

Fans and strips on motherboard headers light up without entering a number of LEDs first. You can still set the exact count.

Memory (RAM) lighting needs an extra driver called PawnIO. Tick **Control memory lighting** in the installer to add it.

## Install

You need 64-bit Windows 10 or later. Razer Synapse is optional.

1. Download the installer from the [latest release](https://github.com/TheDouglife/chroma-rgb-connect/releases/latest).
2. Run it, and allow it to make changes when Windows asks. If the Microsoft Visual C++ runtime or WebView2 is missing, it helps you install them.
3. Open **Chroma RGB Connect** and follow the setup steps.

Close other RGB apps first, because two apps controlling the same lights can conflict.

## Development

### Prerequisites

- Windows 10 or later, x64
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Visual Studio 2026 or another editor with .NET development support
- The SDK and Native projects included under `src/SDK` and `src/Native`

Restore dependencies, build the solution, and run the test suite from the repository root:

```powershell
dotnet restore ChromaConnect.sln
dotnet build ChromaConnect.sln -c Release
dotnet test ChromaConnect.sln -c Release --no-build
```

To build the Windows app for its release runtime:

```powershell
dotnet build src/App/ChromaConnect.App.csproj -c Release -r win-x64
```

The repository is organized into the desktop app, local service, shared code, installer, and test projects under `src/` and `tests/`.

## Contributing

Bug reports, compatibility notes, documentation improvements, and code contributions are welcome. Before opening an issue, check existing issues and include your Windows version, app version, affected hardware, related RGB software, and clear reproduction steps.

Pull requests should include focused tests or an explanation of why tests are not applicable.

## Support and security

- Use [GitHub Issues](https://github.com/TheDouglife/chroma-rgb-connect/issues) for bugs, questions, and feature requests.
- Review [release notes](release-notes.md) and [all releases](https://github.com/TheDouglife/chroma-rgb-connect/releases) when troubleshooting a version-specific issue.
- Do not disclose security-sensitive information in a public issue. Contact the maintainer privately through the repository owner’s GitHub profile.

## License

Chroma RGB Connect is licensed under the [MIT License](LICENSE). It is based on [Chroma Control](https://github.com/ChromaControl/ChromaControl) by the Chroma Control Contributors, also under the MIT License.

The installer includes [OpenRGB](https://gitlab.com/CalcProgrammer1/OpenRGB) 1.1, a separate program under the GNU General Public License, version 2. See [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt) for it and the other components.
