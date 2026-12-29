# Volume Memory Mixer (VMM) 1.1.1

[日本語](README.md) · **English**

Volume Memory Mixer runs in the Windows system tray and remembers each app’s volume separately for each audio output.

You can play the same game at **20% on speakers and 7% on headphones**. Even if the game starts at 100%, VMM restores the last volume you used on the current device as soon as it detects the audio session.

**[Download the latest release (ZIP)](https://github.com/noilog/VolumeMemoryMixer/releases/latest/download/VolumeMemoryMixer-win-x64.zip)** · [Release notes and SHA-256 checksums](https://github.com/noilog/VolumeMemoryMixer/releases)

Windows x64 · No installation required · Free for personal and commercial use

<p align="center">
  <img src="screenshots/popup.png" width="320" alt="Tray mixer with separate app sliders for Realtek and Dell audio outputs">
  &nbsp;
  <img src="screenshots/app-menu-en.png" width="314" alt="Firefox at 32% with Remember volume enabled and a 60% volume limit">
</p>

Right-click an app’s row to choose whether VMM remembers its volume and to set a limit. In the sample above, Firefox is at **32%** and its limit is **60%**.

## Getting started

1. Download `VolumeMemoryMixer-win-x64.zip` using the link above. On the Releases page, look for the same file under **Assets**.
2. Extract the ZIP to a folder of your choice and run `VolumeMemoryMixer.exe`. You don’t need administrator privileges.
3. Choose your language, theme, and startup preferences. Select **Next**, then **Get started** to open the mixer.
4. Lower your speaker or headphone volume before playing audio for the first time. When your game or another app plays sound, it appears under the output device it uses.
5. Drag the app’s slider or click the number on the right and enter a volume. **Remember volume is on by default.** VMM saves your changes automatically.

> Keep VMM running to restore volumes automatically. Closing the mixer leaves VMM in the system tray. Click its icon near the clock to reopen the mixer. If you can’t see it, check the hidden icons under **∧** or run `VolumeMemoryMixer.exe` again.

## Changing the language

Go to **Settings → General → Language** and choose **Auto (Windows)**, **日本語** (Japanese), or **English**. Auto uses Japanese when your Windows display language is Japanese and English otherwise. No restart is required.

If the interface is in Japanese, choose **設定 → 一般 → 言語 → English**. The ZIP includes a bilingual user guide (`使い方.txt`) and terms of use (`利用規約.txt`). Each file starts with directions to its English section.

## Remembering volume and setting a limit

Find the output device you want to configure and **right-click the app’s row** beneath it. Hover over an icon to see the app’s name.

| Setting | What it does |
| --- | --- |
| Remember volume | Restores the last saved level when the app starts again. VMM also remembers adjustments you make in the Windows volume mixer. |
| Volume limit | Lowers the app’s volume if it exceeds the limit. The gold diamond marks the limit on the slider. Right-click the row to change it. |

For example, with a **saved volume of 7% and a limit of 20%**, VMM restores 7% when it detects the app. You can adjust the volume up to 20%. If you change it to 12%, VMM restores 12% next time.

> [!IMPORTANT]
> VMM adjusts per-app volume in Windows. A brief sound may play before VMM detects and adjusts a session. VMM cannot prevent sudden changes in the loudness of the audio itself or control audio that bypasses the Windows mixer.

## Quick controls

| Action | Result |
| --- | --- |
| Left-click the tray icon | Open the volume list. |
| Right-click the tray icon | Switch outputs, open the standalone mixer or Settings, pause protection, or quit VMM. |
| Scroll over the tray icon | Adjust the default output volume. |
| Click an app icon in the list | Mute or unmute the app. |
| Right-click an app’s row | Configure volume memory, set a limit, reduce background volume, change outputs, or view adjustment history. |

Go to **Settings → App settings** to edit or remove settings even when an app is closed. Use **Settings → Data** to export or import settings.

## Adjusting multiple outputs side by side

Right-click the tray icon and choose **Open mixer** to see your outputs side by side. Click the pin in the upper-right corner to keep the mixer above other windows.

![Standalone mixer with Dell S2721DGF and Realtek Digital Output side by side](screenshots/mixer-en.png)

## Updates

By default, VMM checks GitHub for stable releases at startup and every 24 hours. When an update is available, choose one of three options.

- **Yes** downloads the update and restarts VMM. Volume protection pauses briefly during the restart.
- **No** dismisses the current prompt.
- **Skip this version** stops automatic reminders for that release.

To check for updates, including a release you skipped, go to **Settings → About → Check for updates**.

## Uninstalling

Turn off **Start at sign-in** under **Settings → General**. Right-click the tray icon and select **Quit VMM**, then delete the folder you extracted. To remove saved volumes and preferences as well, delete `%LOCALAPPDATA%\VolumeMemoryMixer`.

## Bug reports and feature requests

Use the [Noilog contact form](https://midnight-online.com/toiawae/). Under **お問い合わせ種別** (inquiry type), select **VMMの不具合報告** for a bug report or **VMMの機能要望** for a feature request.

For a bug report, please include your VMM and Windows versions, the affected app, what happened, and how to reproduce it, if known.

## Support development

If VMM helps you, you’re welcome to support its development. Contributions are optional. All features are free for everyone.

[Support via OFUSE (no account required)](https://ofuse.me/noilog) · [Leave a tip on note](https://note.com/noilog_official/n/n68207db3be15)

## Distribution and terms of use

**Official releases** are free for individuals and organizations, including business use, monetized videos and streams, installation on multiple PCs and distribution within the same organization. Selling VMM itself is prohibited. External redistribution and bundling require prior permission. See the [official release terms](docs/利用規約.txt) for details.

**[Source code](src/)** is available so you can check how VMM works and what it sends over the network. You may inspect and verify it, modify and build it for your own use only, and fork it under GitHub’s Terms of Service.

- Do not sell any part of the code or custom builds, charge for downloads or offer them as paid membership benefits.
- Reposting code, distributing custom builds (even internally) and bundling with other products or ad-supported installers require prior permission, even when free. Custom builds are unsupported, including builds of unchanged code.
- Keep author attribution and copyright notices. Screenshots in reviews and tutorials and links to the [official page](https://github.com/noilog/VolumeMemoryMixer) are welcome.

[Source Available License v1.0, including image terms](LICENSE) · [Request permission](https://midnight-online.com/toiawae/)

[Build instructions](BUILD.md) · [Privacy and network access](PRIVACY.md)

© 2026 Noilog (ノイログ)
