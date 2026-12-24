# GlassChat

[![Latest release](https://img.shields.io/github/v/release/Abelss0n/GlassChat?label=release)](https://github.com/Abelss0n/GlassChat/releases/latest)
[![Total downloads](https://img.shields.io/github/downloads/Abelss0n/GlassChat/total)](https://github.com/Abelss0n/GlassChat/releases)
[![Release workflow](https://github.com/Abelss0n/GlassChat/actions/workflows/release.yml/badge.svg)](https://github.com/Abelss0n/GlassChat/actions/workflows/release.yml)
[![Licence EUPL-1.2](https://img.shields.io/badge/licence-EUPL--1.2-5468a6)](LICENCE)

**A frosted glass chat window for Final Fantasy XIV.** GlassChat replaces the in-game chat through Dalamud. Give party chat its own tab, keep tells in a separate window, or minimise everything to a single input bar while you explore Eorzea.

[Install](#installation) · [Browse themes](#signature-themes) · [Features](#features) · [Switch from Chat 2](#switching-from-chat-2) · [FAQ](#faq) · [Report an issue](#reporting-issues)

![GlassChat with the Diamond theme in front of a lantern-lit house in Eorzea](GlassChat/images/hero.png)

## Installation

> [!IMPORTANT]
> Disable Chat 2 before enabling GlassChat. Both plugins replace the same in-game chat window.

1. Type `/xlsettings` in game and open **Experimental**.
2. Under **Custom Plugin Repositories**, add this URL.

   ```text
   https://raw.githubusercontent.com/Abelss0n/GlassChat/main/pluginmaster.json
   ```

3. Tick **Enabled** and save.
4. Type `/xlplugins`, search for **GlassChat** and install it.
5. Type `/glasschat` or click the cog beside the chat input to open settings.

## Signature themes

Open **Settings → GlassChat**, enable **Glass window background**, then choose a **Theme** and click **Save**. The seven starred themes appear just below **Default**, followed by the Glasswork themes. Switching themes keeps your chat channel colours.

*The screenshots and demo use fictional names and messages for privacy. Click a theme to see it at full size.*

| ★ Amethyst | ★ Sapphire |
| :---: | :---: |
| [![Amethyst chat window](GlassChat/images/theme-amethyst.png)](GlassChat/images/theme-amethyst.png)<br>Deep violet glass with lilac highlights. | [![Sapphire chat window](GlassChat/images/theme-sapphire.png)](GlassChat/images/theme-sapphire.png)<br>Navy glass with bright blue edges. |
| **★ Emerald** | **★ Onyx** |
| [![Emerald chat window](GlassChat/images/theme-emerald.png)](GlassChat/images/theme-emerald.png)<br>Emerald glass with mint highlights. | [![Onyx chat window](GlassChat/images/theme-onyx.png)](GlassChat/images/theme-onyx.png)<br>Smoked black glass with a fine silver rim. |
| **★ Diamond** | **★ Ruby** |
| [![Diamond chat window](GlassChat/images/theme-diamond.png)](GlassChat/images/theme-diamond.png)<br>Polished silver edges catch flashes of rainbow light. | [![Ruby chat window](GlassChat/images/theme-ruby.png)](GlassChat/images/theme-ruby.png)<br>Deep red glass with crimson tabs and controls. |

### ★ Stained

[![Stained chat window with a multicoloured frame and translucent panes](GlassChat/images/theme-stained.png)](GlassChat/images/theme-stained.png)

A multicoloured frame surrounds translucent panes. The brightest colours stay at the edges so the centre stays dark behind your messages.

<details>
<summary>Where to find the theme picker</summary>

![GlassChat settings with the Theme menu open and all seven starred themes visible](GlassChat/images/theme-picker.png)

</details>

**Fine-tune the glass.** Use **Custom frost** on the **GlassChat** tab to adjust the blur. To change how much of the game shows through, open **Chat log → Window opacity**.

## Features

- **Organise conversations.** Create unlimited tabs, filter messages by channel, set a sending channel for each tab and track unread counts. Move tabs to a sidebar or pop them out into separate windows.
- **Make chat easier to read.** Choose fonts, sizes and channel colours. Drag across messages to select text and press **Ctrl+C** to copy it.
- **Keep up with messages.** Browse saved chat history, use animated emotes and see a glow on tabs with unread messages when glass is enabled.
- **Share screenshots.** Enable **Screenshot mode** to obscure player names. Check the message text for private details before sharing.
- **Use a second screen.** The optional web interface lets you view chat in a browser.

<details>
<summary>Compare the standard chat window and SimpleTweaks Chat Name Colors</summary>

| Standard chat | With SimpleTweaks Chat Name Colors |
| :--- | :--- |
| ![Chat with standard name colours](GlassChat/images/chatWindow.png) | ![Chat with SimpleTweaks name colours](GlassChat/images/withSimpleTweaks.png) |

</details>

## Minimise chat without missing a message

Click the arrow beside the channel name to collapse chat to the input bar. Click the arrow again or start typing to expand it.

![The Ruby chat window collapsing to the input bar and expanding again with the arrow button](GlassChat/images/minimised-chat.gif)

Under **Settings → GlassChat**, choose how the bar behaves.

| Option | What it does |
| :--- | :--- |
| **Show new messages while minimised** | Briefly displays messages from the current tab above the bar, then fades them out. |
| **Minimise again after chatting** | Returns to the bar after you send a message or press **Escape**. Expanding with the arrow keeps the window open. |
| **Minimise when idle** | Collapses chat after a delay you choose, from 3 to 600 seconds. |

## Switching from Chat 2

GlassChat can import settings from a local Chat 2 configuration. Keep the configuration file when you disable Chat 2.

> [!WARNING]
> Importing replaces your current tabs, channels, colours, fonts and other chat preferences. GlassChat keeps its glass, theme and chat bar settings. Chat 2 message history is excluded.

1. Type `/glasschat` and select the **GlassChat** tab.
2. Find the **Chat 2** section.
3. Hold **Ctrl+Shift** and click **Import settings from Chat 2**.

## FAQ

<details>
<summary>Why is the theme picker missing, or the background still solid?</summary>

Enable **Glass window background** on the **GlassChat** tab to reveal the theme picker. GlassChat uses a standard background when docked or outside the main game window. Undock chat and move it back into the game window to see the glass.

</details>

<details>
<summary>How do I move or resize the window?</summary>

Drag the tab bar or a window edge to move chat. Use the top-right grip to resize it. Dragging across the message log selects text.

</details>

<details>
<summary>Can I reduce the graphics load or stop the moving highlights?</summary>

In **Settings → GlassChat**, enable **Reduced glass quality** to lower the rendering cost. **Reduce motion** keeps glows steady and stops the glass highlight from following your pointer.

</details>

<details>
<summary>Why does chat minimise on its own?</summary>

Check **Minimise when idle** and **Minimise again after chatting** on the **GlassChat** tab. Turn both off if you prefer to minimise chat manually.

</details>

## Reporting issues

[Open an issue](https://github.com/Abelss0n/GlassChat/issues/new) with your GlassChat version, steps to reproduce the problem, what you expected and what happened. For visual issues, include the theme, UI scale and whether chat was docked, minimised or in a pop-out. A short recording helps with flicker or animation issues. Remove private messages and identifying details first.

## For developers

<details>
<summary>Build, test, integrate and release GlassChat</summary>

Build from the repository root with .NET 10 and the Dalamud reference assemblies available. Set `DALAMUD_HOME` if you use a custom location.

ImageSharp requires a [Six Labors licence](https://docs.sixlabors.com/articles/imagesharp/) to build the `GlassChat` assembly. Set `SixLaborsLicenseFile` to the path of your local licence file outside the checkout. Players installing the plugin do not need a licence file.

```powershell
dotnet restore GlassChat.sln --locked-mode
dotnet build GlassChat.sln -c Release --no-restore
```

For dev testing, register `GlassChat/bin/Release/GlassChat.dll` in Dalamud and disable the installed copy. See [AGENTS.md](AGENTS.md) for setup and regression checks.

The [IPC guide](ipc.md) explains how to add context menu items and support both GlassChat and Chat 2.

To release, update the version in [GlassChat.csproj](GlassChat/GlassChat.csproj) and the changelog in [GlassChat.yaml](GlassChat/GlassChat.yaml). Commit and push the changes, then push a matching `v`-prefixed version tag. The [release workflow](.github/workflows/release.yml) uses the `SIXLABORS_LICENSE_KEY` Actions secret during the build, publishes `latest.zip` and updates [pluginmaster.json](pluginmaster.json) on `main`.

</details>

## Credits and licence

GlassChat is a fork of [Chat 2](https://github.com/Infiziert90/ChatTwo). Thank you to Anna~, Infi and everyone who contributed to the original plugin.

[Glasswork](https://www.nuget.org/packages/Glasswork/0.1.0-beta.5) by XeldarAlz and contributors provides the glass rendering and effects.

GlassChat is licensed under the [EUPL-1.2](LICENCE). See the [third-party notices](THIRD-PARTY-NOTICES.md) for dependency credits and licences.
