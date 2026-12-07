<div align="center">

# vatSys Logger

**Record a vatSys connection. Play it back inside vatSys.**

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

vatSys Logger is a plugin for [vatSys](https://virtualairtrafficsystem.com/). While you control, it keeps every packet your vatSys exchanges with the network in a **recording**. Later you open that recording and vatSys shows the session again at its original pace, on your own screen, with your own maps and labels.

Use it to review a session after an event, to look again at a situation you want to understand, or to show a trainee what a busy sector looked like.

## Contents

- [Features](#features)
- [Install](#install)
- [Record](#record)
- [Play back](#play-back)
- [What a recording contains](#what-a-recording-contains)
- [Limits](#limits)
- [Roadmap](#roadmap)
- [Build from source](#build-from-source)
- [Contributing](#contributing)
- [License](#license)

## Features

| | |
|---|---|
| **Records without interfering** | On the live network the plugin only reads. It never sends, changes or delays a packet. |
| **Playback inside vatSys** | A recording is shown by vatSys itself, so tracks, labels, strips and windows look the way you set them up. |
| **One press to start** | Pick a recording and press play. vatSys connects to the playback server on your own machine by itself. |
| **Player controls** | Play, pause, jump one minute forward, and speeds of 1x, 2x, 4x, 8x and 16x. A bar shows where you are in the recording, and a click on it jumps ahead to that point. |
| **Your part is shown too** | What the recorded controller did is done again during playback: activation, acceptance, hand-off, drop, cleared level, and a changed route or requested level. |
| **Text messages too** | Messages the recorded controller sent, and text received on the frequencies, show in vatSys's message windows. |
| **Recorded time** | During playback the clock in the menu bar and the time on every text message show the time of the recording. |
| **Credentials stay out** | Your password or token is replaced before a login packet is stored. Your saved login is put back when playback ends. |
| **Fails quietly** | If a vatSys version lacks something the plugin needs, that feature turns off, you are told once and vatSys keeps working. |

## Install

Requirements: Windows and vatSys.

1. Download `VatsysLogger-<version>.zip` from the [releases page](../../releases).
2. Close vatSys.
3. Unzip it into your profile's plugin folder, so that you have:

   ```
   Documents\vatSys Files\Profiles\<Profile>\Plugins\VatsysLogger\VatsysLogger.dll
   ```

   The zip also holds `THIRD-PARTY-NOTICES.txt`, the license of a library the plugin includes.

4. If Windows blocked the file, open its Properties and tick **Unblock**.
5. Start vatSys with that profile. A **Logger** menu appears in the menu bar.

To remove the plugin, close vatSys and delete the `VatsysLogger` folder.

## Record

1. Open the **Logger** menu and tick **Record connections**. The setting is remembered and applies from the next connect.
2. Connect and control as usual.
3. After you disconnect, a small window asks **Keep this recording?** Choose **Keep** or **Discard**. Closing the window keeps the file.

Recordings are plain text files in:

```
Documents\vatSys Files\Recordings\
```

Each file is named after the UTC time of its first packet and your callsign, for example `20261206_2125_ZSSS_F_APP.txt`.

## Play back

1. Disconnect from the network.
2. Open **Logger › Playback**.
3. Press **Browse...** and pick a recording. The window shows the file and the recorded controller.
4. Press play. vatSys opens a connection to the **Playback** server as the recorded controller, and the session starts.

While a recording is selected, the connect window shows a **Playback** server with the callsign and password fields locked. They are filled in for you. Never type your real password there.

| Control | Does |
|---|---|
| Play / pause | Starts, pauses and resumes playback. While paused the picture stays as it is and **PAUSED** flashes at the top of the main window. |
| Forward | Jumps one minute ahead. |
| Speed | 1x, 2x, 4x, 8x or 16x. Ground speeds and history dots stay as they were recorded. |
| Position bar | Shows the start time, the end time and the current time in UTC. Click a later point to jump there. |
| Suppress alerts | While it is selected, vatSys raises no alert during playback. It starts unselected each time the window opens. |
| Play audio | Not available yet. It is the place for frequency audio, see the [roadmap](#roadmap). |

Close the playback window to end playback. The connect window and your saved login go back to what they were.

## What a recording contains

A recording holds every packet your vatSys sent and received during one connection, each with the time it was seen. That includes the callsigns, real names and network IDs of the pilots and controllers who were in range, and their text messages on your frequencies and to you.

Your own password or token is not in it.

Think about the other people in a recording before you share one.

## Limits

- **vatSys Logger recordings only.** Files written by other clients cannot be played back.
- **Forward only.** You can pause and jump ahead. You cannot go back. To see an earlier part, select the recording again.
- **Not every action is repeated yet.** Activation, acceptance, hand-off, drop, cleared level, and a changed route or requested level are performed again. Other things the recorded controller did may not show.
- **Some details may differ.** Anything vatSys decides for itself during playback, such as alerts or automatic coordination, can differ from the original session.
- **Estimated times follow your clock.** The times vatSys works out from estimates, on labels and strips, follow your computer's clock and not the recording's.
- **One connection at a time.** Playback does not start while vatSys is connected to the network.

## Roadmap

- [ ] **AFV audio recording and playback.** Keep the voice on your frequencies with a recording and hear it again in step with the traffic.
- [ ] **Playback from any position.** Jump to any point of a recording, forward or back.
- [ ] **Full EuroScope log playback.** Play back log files written by EuroScope, not only vatSys Logger's own recordings.

Have a suggestion? Open an [issue](../../issues).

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

Bug reports and pull requests are welcome. Read [CONTRIBUTING.md](CONTRIBUTING.md) first. It is the engineering standard for this repository and covers the code structure, the rules for reaching vatSys internals, testing and privacy.

Please do not attach a real recording to a public issue.

## License

vatSys Logger is free software under the [GNU General Public License, version 3 or later](LICENSE), with the additional permission in [LICENSE-EXCEPTION](LICENSE-EXCEPTION) for linking with vatSys.

The plugin DLL includes [Harmony](https://github.com/pardeike/Harmony), which is under the MIT License. Its notice is in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

vatSys Logger is not affiliated with vatSys or VATSIM.
