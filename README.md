<div align="center">

# vatSys Logger

**A playback plugin for vatSys.**

**English** | [简体中文](README.zh-CN.md)

[![Build](https://github.com/0x00A0/vatsys-logger/actions/workflows/build.yml/badge.svg)](https://github.com/0x00A0/vatsys-logger/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/0x00A0/vatsys-logger?include_prereleases)](../../releases)
[![License: GPL v3 or later](https://img.shields.io/badge/license-GPL--3.0--or--later-blue.svg)](LICENSE)
[![vatSys plugin](https://img.shields.io/badge/vatSys-plugin-2b5f8a.svg)](https://virtualairtrafficsystem.com/)
[![.NET Framework 4.7.2](https://img.shields.io/badge/.NET%20Framework-4.7.2-512bd4.svg)](https://dotnet.microsoft.com/download/dotnet-framework/net472)
[![Platform: Windows](https://img.shields.io/badge/platform-Windows-0078d4.svg)](#install)
[![Conventional Commits](https://img.shields.io/badge/commits-conventional-fe5196.svg)](https://www.conventionalcommits.org/)

<img src="docs/images/playback-window.png" alt="The playback window in vatSys" width="520">

</div>

---

vatSys Logger is a plugin for [vatSys](https://virtualairtrafficsystem.com/). While you control, it stores every FSD packet your vatSys exchanges with the network in a **recording**. With that file vatSys can play the session back later with exactly the same operations.

How the plugin works and how it is used were inspired by the built-in playback of EuroScope.

## Contents

- [Features](#features)
- [Install](#install)
- [Record](#record)
- [Play back](#play-back)
- [What a recording contains](#what-a-recording-contains)
- [Roadmap](#roadmap)
- [Build from source](#build-from-source)
- [Contributing](#contributing)
- [License](#license)

## Features

| | |
|---|---|
| **Non-intrusive recording** | On the live VATSIM network the plugin only **reads**. It never sends or alters any data. |
| **Faithful playback** | A recording is processed and shown by vatSys itself, so tracks, labels, strips and windows follow what was done in the original session. The controller's activation, acceptance, hand-off, drop, level changes and route amendments are all performed again. |
| **One-click playback** | Pick a recording and play it. vatSys connects to the plugin's local playback server by itself. |
| **Player controls** | The same playback controls as EuroScope. |
| **Full text message history** | Messages the controller sent and received, and the text instructions sent and received on the frequencies, are recorded for playback as well. |
| **Audio recording and playback** | The voice on your frequencies can be kept with a recording and heard again in step with the traffic. |
| **Password safety** | Your password or token is replaced before a login packet is stored. Your saved login is put back when playback ends, which keeps the controller's VATSIM account safe. |
| **Works with every vatSys sector and plugin** | The plugin only records the FSD packets as they are. A recording does not depend on a particular vatSys version or plugin. |

## Install

Requirements: Windows and vatSys.

1. Download `VatsysLogger-<version>.zip` from the [releases page](../../releases).
2. Close vatSys.
3. Unzip it into your profile's plugin folder, so that you have:

   ```
   Documents\vatSys Files\Profiles\<Profile>\Plugins\VatsysLogger\VatsysLogger.dll
   ```

   The zip also holds `THIRD-PARTY-NOTICES.txt`, the license of a library the plugin includes, and `PRIVACY.txt`, the privacy policy for recording audio.

4. If Windows blocked the file, open its Properties and tick **Unblock**.
5. Start vatSys with that profile. A **Logger** menu appears in the menu bar.

To remove the plugin, close vatSys and delete the `VatsysLogger` folder.

## Record

1. Open the **Logger** menu and tick **Record connections**. The setting is remembered and applies from the next connect.
2. To keep the voice as well, tick **Record audio**. The first time, a window shows the privacy policy and asks you to agree.
3. Connect and control as usual.
4. After you disconnect, a small window asks **Keep this recording?** Choose **Keep** or **Discard**. Closing the window keeps the file.

A recording is a plain text log in the same format as EuroScope's. Because the two radar clients differ, the contents may not be compatible with each other. Recordings are saved in:

```
Documents\vatSys Files\Recordings\
```

Each file is named after the UTC time of its first packet and your callsign, for example `20261206_2125_ZSSS_APP.txt`.

The audio is saved beside the recording under the same name, ending in `.audio`. **Discard** removes both files.

## Play back

1. Disconnect from the network.
2. Open **Logger › Playback**.
3. Press **Browse...** and pick a recording. The window shows the file and the recorded controller.
4. Press play. vatSys opens a connection to the **Playback** server as the recorded controller, and the session starts.

While a recording is selected, the connect window shows a **Playback** server with the callsign and password fields locked.

| Control | Does |
|---|---|
| Play / pause | Starts, pauses and resumes playback. While paused the picture stays as it is and **PAUSED** flashes at the top of the main window. |
| Forward | Jumps one minute ahead. |
| Speed | Plays at 1x, 2x, 4x, 8x or 16x. |
| Position bar | Shows the start time, the end time and the current time. Click it to jump ahead. |
| Suppress alerts | Suppresses all alerts during playback. |
| Play audio | Plays the recorded voice when the recording has an audio file. Audio is heard at 1x only. |

All recorded frequencies are heard together on the output device chosen in vatSys's audio settings. Pilots sound as they did on the radio, and your own voice is played without radio effects. Coordination lines are not recorded. Speaker routing and additional output devices are not followed.

Close the playback window to end playback. The connect window and your saved login go back to what they are for a normal connection.

## What a recording contains

A recording holds every packet the controller's vatSys sent and received during one connection, each with its time. That includes the callsigns, real names and network IDs of the pilots and controllers who were in range, and their text messages on your frequencies and to you.

An audio file holds the voices of the pilots and controllers on your frequencies, and your own.

Before you share a recording, be sure to consider the privacy of the other people in it.

## Roadmap

- [x] **AFV audio recording and playback.** Keep the voice on your frequencies with a recording and hear it again in step with the traffic.
- [ ] **Playback from any position.** Jump to any point of a recording, forward or back.
- [ ] **Full EuroScope log playback.** Play back log files written by EuroScope, not only vatSys Logger's own recordings.

Have an idea or a suggestion? Open an [issue](../../issues) or [contribute](#contributing).

## Build from source

You need Windows, the [.NET SDK](https://dotnet.microsoft.com/download) 8 or later and an installed vatSys.

```
git clone https://github.com/0x00A0/vatsys-logger.git
cd vatsys-logger
dotnet build VatsysLogger.sln -c Release
```

The plugin is written to `src\VatsysLogger\bin\Release\VatsysLogger.dll`. If vatSys is not in `C:\Program Files (x86)\vatSys\`, add `-p:VatSysDir=<install dir>` to the build command.

Run the tests:

```
dotnet test tests/VatsysLogger.Tests -c Release
```

## Contributing

Bug reports and pull requests are welcome. Be sure to read [CONTRIBUTING.md](CONTRIBUTING.md) first. It is the engineering standard for this repository and sets out the code structure, the rules for reaching vatSys internals, testing and the privacy policy.

Unless it is necessary, please do not attach a real recording to a public issue.

## License

vatSys Logger is free software under the [GNU General Public License, version 3 or later](LICENSE), with the additional permission in [LICENSE-EXCEPTION](LICENSE-EXCEPTION) for linking with vatSys.

The plugin DLL includes [Harmony](https://github.com/pardeike/Harmony), which is under the MIT License. Its notice is in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

vatSys Logger is not affiliated with vatSys or VATSIM.
