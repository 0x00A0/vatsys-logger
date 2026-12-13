# Contributing to vatSys Logger

vatSys Logger is developed and maintained for the long term. This document is the engineering standard for the whole repository. It applies to every contributor and every pull request, including the repository owner's own changes and changes written with AI assistance.

Where the code and this document disagree, this document wins and the code gets fixed. If you think a rule here is wrong, open a separate pull request that changes this document. Do not work around it inside a feature pull request.

## Contents

1. [Product principles](#1-product-principles)
2. [Reporting bugs and requesting features](#2-reporting-bugs-and-requesting-features)
3. [Development environment](#3-development-environment)
4. [The life of a change](#4-the-life-of-a-change)
5. [Branches and commits](#5-branches-and-commits)
6. [Pull requests and review](#6-pull-requests-and-review)
7. [Code structure](#7-code-structure)
8. [Rules for reaching vatSys internals](#8-rules-for-reaching-vatsys-internals)
9. [Coding standards](#9-coding-standards)
10. [Testing](#10-testing)
11. [Documentation](#11-documentation)
12. [Dependencies, data and code provenance](#12-dependencies-data-and-code-provenance)
13. [Privacy and security](#13-privacy-and-security)
14. [AI assistance](#14-ai-assistance)
15. [Versioning and releases](#15-versioning-and-releases)
16. [License](#16-license)

## 1. Product principles

vatSys Logger keeps the packets a controller's vatSys exchanged with the network as a recording, and plays a recording back inside vatSys as the recorded controller saw it. The terms used here are defined in [GLOSSARY.md](GLOSSARY.md).

- **On the live network the plugin only records.** It reads the packets vatSys sends and receives, and the voice frames on the controller's radio frequencies. It never sends a packet or a voice frame, never changes one and never delays one.
- **Playback happens only on the playback server.** The playback server runs inside the plugin on the controller's own machine. A repeated operation is performed only while vatSys is connected to it. If vatSys is connected to anything else, playback does nothing. Playback never selects a radio frequency in vatSys and never connects to the voice network.
- **Credentials never reach disk or the playback server.** The password or token in a login packet is replaced before the packet is stored. The playback login uses a fixed placeholder password, and the controller's saved login is put back afterwards.
- **A recording is played back as recorded.** Values are passed to vatSys exactly as they appear in the recording. Nothing is converted, corrected or invented. Details that vatSys decides for itself may differ from the original session, and the README says so.
- **Only vatSys Logger's own recordings are supported.** Files written by other clients are not an input format.
- **A failure of the plugin never disturbs controlling.** When something the plugin needs is missing, the affected feature turns off, the controller is told once and vatSys keeps working.
- **No placeholders.** A button, field or menu item that has an appearance but no function is not merged. A control either works or does not exist.
- **No feature without a use.** The plugin records and plays back. Analysis, statistics, sharing and editing of recordings are outside its scope unless the repository owner agrees in an issue first.

## 2. Reporting bugs and requesting features

Use [GitHub Issues](../../issues).

A bug report includes:

- The vatSys version and the vatSys Logger version.
- Steps to reproduce, expected behaviour, actual behaviour.
- A screenshot when a plugin window or the connect window is involved.
- The relevant part of the vatSys error list when vatSys reported an error or crashed.

Do not attach a recording or its audio to a public issue. A recording holds the callsigns, names and network IDs of everyone who was in range, and audio holds their voices. If a few packets are needed to show the problem, rewrite them with invented callsigns and names first.

A feature request includes:

- What the controller sees and how they operate it.
- Whether it touches the live network. See [section 1](#1-product-principles).

Do not open public issues for security or privacy problems. See [section 13](#13-privacy-and-security).

## 3. Development environment

- Windows. The plugin is x86, .NET Framework 4.7.2, and is loaded into the 32-bit vatSys process.
- [.NET SDK](https://dotnet.microsoft.com/download) 8 or later.
- vatSys, by default at `C:\Program Files (x86)\vatSys\`. If it is installed elsewhere, add `-p:VatSysDir=<install dir>` to the build command. Do not commit a local path into the project file.

Build:

```
dotnet build VatsysLogger.sln -c Release
```

Run all tests:

```
dotnet test tests/VatsysLogger.Tests -c Release
```

The tests compile the pure-logic and transport sources only. They need no vatSys and run on any system.

To try the plugin, copy `src/VatsysLogger/bin/Release/VatsysLogger.dll` into `Documents\vatSys Files\Profiles\<Profile>\Plugins\VatsysLogger\` while vatSys is closed. Use a profile kept for development. Keep it separate from the profile you control with.

Playback needs no network connection. Select a recording in the playback window and press play. vatSys connects to the playback server on your own machine. Never type a real password into the connect window while Playback is chosen.

## 4. The life of a change

1. **Start with an issue.** Trivial changes such as typos are exempt. The issue says what problem is being solved.
2. **Write a specification for larger features.** If the change adds a window, a new way of reaching vatSys internals or a change to the recording format, or crosses layers, write the behaviour, edge cases and acceptance criteria in the issue. Start coding after the repository owner agrees.
3. **Split it.** Break a feature into pull requests that can each be merged and verified alone. `main` still works after each one.
4. **Test first.** Write a failing test, write the code that makes it pass, then tidy up. When fixing a bug, the first step is a test that reproduces it.
5. **Open a pull request, pass review, merge.**
6. **After merging,** close the issue and update the README and `GLOSSARY.md` where needed.

A decision that is hard to reverse is written as an ADR in `docs/adr/`. Examples: the recording format, how playback logs in, the boundary of a layer. An ADR states the context, the decision and the consequences in one page or less.

## 5. Branches and commits

- `main` is the only long-lived branch. At any time it compiles, passes all tests and can be released.
- Create short-lived branches from `main`, named `type/short-description`, for example `feat/playback-speed` or `fix/recording-midnight`. Aim to merge a branch within a few days.
- Do not push directly to `main`. Every change goes through a pull request.
- Merge by squash, so `main` keeps a linear history. When a branch falls behind, rebase it onto `main`. Do not merge `main` into it.
- Do not rewrite public history that has already been pushed.

Commit messages follow [Conventional Commits](https://www.conventionalcommits.org/) and fit on one line:

```
<type>: <what was done>
```

| Type | Used for |
|---|---|
| `feat` | A new feature the user can notice |
| `fix` | A bug fix |
| `refactor` | Restructuring that does not change behaviour |
| `test` | Adding or changing tests only |
| `docs` | Documentation only |
| `chore` | Build, CI, dependencies, housekeeping |
| `task` | One-off work that fits none of the above |

Mark an incompatible change with `!` after the type, for example `feat!: change the recording time format`, and explain the migration in the pull request.

Each commit does one thing, compiles on its own and passes the tests on its own.

## 6. Pull requests and review

The pull request title becomes the commit message after merging, so write it in the format above. Fill in the [template](.github/pull_request_template.md). The body says what changed and why, and how it was tested. Add screenshots for a window change, and notes for the reviewer where they help.

Before opening a pull request, check for yourself:

- [ ] It does one thing. Unrelated tidying goes in another pull request.
- [ ] The build has no errors and no new warnings.
- [ ] All tests pass. New behaviour has tests. A fixed bug has a regression test.
- [ ] Changes to runtime behaviour in vatSys were verified in vatSys, and the pull request describes what was checked.
- [ ] Nothing new is sent on the live network. See [section 1](#1-product-principles).
- [ ] New or changed access to vatSys internals follows [section 8](#8-rules-for-reaching-vatsys-internals).
- [ ] No real recording, audio, callsign, name, network ID, password or token is in the code, the tests or the pull request text.
- [ ] The documentation is updated.

Size: a reviewer should be able to read a pull request within half an hour. That is usually no more than four hundred changed lines. Split anything larger.

Review:

- Merging needs approval from one code owner. See [CODEOWNERS](.github/CODEOWNERS). A pull request with failing CI is not merged.
- The reviewer checks that the behaviour is right, that the tests prove the behaviour, what happens when a vatSys internal is missing, that nothing is duplicated, and whether someone can understand the code six months from now.
- Review comments separate what must change from suggestions. A required change comes with a reason.
- The author answers every comment. Disagreement is discussed. If it is not resolved, the repository owner decides.
- Do not merge code you do not understand. Do not approve code you do not understand.

## 7. Code structure

The code has four layers, one folder each under `src/VatsysLogger/`. Dependencies point inward only.

| Layer | Contains | May reference |
|---|---|---|
| `Core` (pure logic) | The recording format, the playback clock and session, recognising repeated operations, the step-by-step driver for them | The .NET base library only |
| `Transport` | The TCP listener of the playback server | `Core`, .NET sockets |
| `Adapter` | The plugin entry class, windows and controls, file reading and writing, calls to the public vatSys plugin API | `Core`, `Transport`, public vatSys types, public types of the audio libraries vatSys ships (the AFV library and NAudio), WinForms |
| `Internals` | Access to non-public members of vatSys and of the libraries it ships | Everything above, those non-public members |

- `Core` does not reference vatSys or WinForms, does not read files, does not open sockets and does not read the system clock. The outer layers pass all of that in. This lets it run in ordinary unit tests on any system.
- `Transport` does not reference vatSys either, so the listener can be tested with a plain socket client.
- Every decision that can live in `Core` lives there. The outer layers fetch data, call `Core` and hand the result to vatSys.
- A module exposes only what it needs to expose. Everything else is `internal` or `private`.
- Modules do not reach into each other's internal state. Shared things go behind an explicit interface.
- The entry class only wires things together. Decisions are not written in the entry class.
- One piece of knowledge is written once. If two places need the same lookup, rule or parsing step, they share one implementation.
- No source or test file is longer than 500 lines. A file that gets close is split along a real responsibility: a type of its own, with its own reason to change. One class cut across several files only to shorten them is not a split.

## 8. Rules for reaching vatSys internals

An unhandled exception inside vatSys ends the process. A crash while a controller is on position is the most expensive failure this project can cause, so the rules for touching vatSys internals are stricter than the rest. In this section vatSys means `vatSys.exe` and the libraries shipped with it.

**Order of preference.** If an earlier option can do the job, do not use a later one:

1. The public vatSys plugin API.
2. Reflection on non-public vatSys members.
3. A patch on a vatSys method, made with Harmony.

A patch is the last resort. It is used only where vatSys gives a plugin no point to act before vatSys uses a value or raises something. A new patch starts with an issue and the repository owner's agreement.

A patch is a target like any other and follows the rules below. In addition, a patch:

- reads or changes the arguments or the result of a vatSys method, adds to what it did, or skips the call. It never rewrites the body;
- does nothing unless vatSys is on a playback connection. The one exception is a patch that only reads: it changes no argument and no result and skips nothing. Such a patch may run on a live connection;
- catches every exception in the code it adds.

**All reflection lives in one folder**, `Internals/`. No file outside it names a non-public vatSys member. Each thing the plugin needs from inside vatSys is one target, declared in `Internals/VatsysInternals.cs`. The other files in the folder hold the lookups and the operations behind a target.

**Every target must:**

- **Be looked up once.** A member is resolved in one place and the result is reused. Two targets do not look up the same member.
- **Check the shape.** The lookup checks the type of every field, property and method it will use. If anything is missing or has another type, the whole target is unavailable.
- **Fail closed.** When a target is unavailable, the feature that needs it turns off and the other features keep working.
- **Tell the controller once.** A missing target is reported one time through the vatSys error list, naming the feature that is off. It is not reported again.
- **Contain its own exceptions.** Every method vatSys calls, including event handlers and timer ticks, catches exceptions at its outermost level. No exception travels back into vatSys.
- **Leave no half-changed state.** Whatever the plugin changes inside vatSys for playback is put back when playback ends, when a step fails and when the plugin is unloaded. This includes the connect window and the saved login.
- **Respect threads.** Networking and the UI each have their own thread. Code that touches UI objects runs on the UI thread. Shared data is protected.
- **Not hold vatSys objects for long.** vatSys replaces objects such as flight data records. Look them up again by callsign each time they are used.

**The comment on every target states:**

- Which members of which type it uses.
- Why the public API is not enough.
- What the controller sees when the target is missing.

## 9. Coding standards

- Follow the [.NET coding conventions](https://learn.microsoft.com/dotnet/csharp/fundamentals/coding-style/coding-conventions) and naming rules. Identifiers are in English.
- Comments explain why the code does something. They do not repeat what the code does.
- The build stays at zero warnings. Do not silence warnings with `#pragma` or project settings. When it is truly necessary, write the reason next to it.
- No empty `catch`. If you catch, report it or write why it can be ignored. Catch only exception types you can handle. The outermost guard described in [section 8](#8-rules-for-reaching-vatsys-internals) is the exception.
- No magic numbers. Ports, time limits and window sizes get names.
- Put the unit in the name, for example `lookaheadSeconds`. Levels from a recording keep the unit and value they were recorded with.
- Time is always UTC and is passed in from the outer layer, which makes it testable.
- Keep methods short. One method does one thing. Split when nesting goes deeper than three levels.
- No commented-out code and no code that nothing calls. History is in git.
- No duplicated code. When the same logic appears a second time, extract it before the pull request is opened.
- Plugin windows are fixed-size dialogs built from the shared layout and controls, so they look like vatSys's own windows.
- Code, documents and text shown to controllers use the terms in [GLOSSARY.md](GLOSSARY.md) and avoid the words it lists as avoided.
- Write the simplest implementation that meets the requirement. Do not add an abstraction before it has a second user. Do not add switches for imagined future needs.

## 10. Testing

- **Changed behaviour has tests.** A new feature has tests that prove it works as specified. A bug fix has a test that proves the bug is gone.
- **Tests go in at these seams**, all in `Core`:
  - **The recording format.** Records in, file text out, and back.
  - **The playback session.** A recording, a time the test advances and the packets vatSys sent go in. The ordered packets for vatSys and the repeated operations come out.
  - **The audio file format.** Voice frames in, file text out, and back.
  - **The audio schedule.** Voice frames, a playback position the test advances, the speed and the Play audio option go in. The voice frames to hand over come out.
- The TCP listener has one loopback test that proves the wiring. The driver for repeated operations is tested against a fake source of flight data.
- **Tests check behaviour, not implementation.** Give input through the public entry point and look at the output. Do not assert how things are called internally. A refactor should not turn tests red.
- **Tests are deterministic.** No network beyond the loopback address on a port the system picks, no files from the local machine, no dependence on the current time or on execution order.
- **Fixtures are synthetic.** Every packet in a test is written by hand with invented callsigns, names and network IDs. No part of a real recording is used, however small. A voice frame in a test carries made-up bytes, never real voice.
- **Cover the edges.** Truncated records, files that are not recordings, times that cross midnight, timestamps out of order and packets that match no rule are all common.
- **A test name states the scenario and the expectation.** Reading the name tells you which rule broke.
- **The adapter and the internals module** are verified by hand in a real vatSys. Write what was verified in the pull request.
- **Verify that a target can be missing.** At the least, confirm that the plugin still loads and that the feature turns off.
- CI runs all tests and builds the plugin on every pull request. A failing pull request is not merged.

Do not chase a coverage number. Do not commit tests without assertions.

## 11. Documentation

- [README.md](README.md): what vatSys Logger is, how to install it, how to record, how to play back and what the limits are. It describes only behaviour that exists.
- [GLOSSARY.md](GLOSSARY.md): the terms this project uses. Code, documentation and issues use the same word for the same thing. Add a new term here first.
- `docs/adr/`: decisions that are hard to reverse, one page each, numbered in order.
- All repository documents are in English.
- Release notes are generated from pull request titles, so a title should make sense to a user.

`docs/` holds finished documents written for the people who use or maintain vatSys Logger. Working notes, research dumps, plans, progress logs and other intermediate output of AI tools do not go in `docs/`.

Personal IDE settings and the configuration and memory files of AI tools are not committed.

## 12. Dependencies, data and code provenance

Dependencies:

- A new third-party dependency needs a pull request that explains why it is needed, what its license is and whether it is maintained. Do not add a dependency for something a few dozen lines of code can do.
- The license of a dependency that is distributed with the plugin is added to `THIRD-PARTY-NOTICES.txt`.
- Dependency versions are pinned. No floating versions. Upgrading a dependency is its own pull request.
- vatSys assemblies are referenced at compile time only, through the `VatSysDir` build property. This includes the audio libraries vatSys ships. They are not distributed with the plugin and not committed to the repository.

Data:

- A recording file is untrusted input, and so is an audio file. A file that is truncated, malformed or not what it claims to be produces a notice and never a crash.
- A change to the recording format keeps older recordings readable, or is marked as incompatible and explained in the pull request.
- Real recordings, real audio and network logs never enter the repository. This covers source files, tests, documents, issues and pull requests.

Code provenance:

- Commit only code you wrote yourself, or code under a license compatible with the GNU GPL version 3 with its origin stated.
- Do not copy code from other plugins or projects whose license does not allow it. A plugin with no license and a proprietary plugin are both in that group. You may learn how they behave.
- Decompiled vatSys code is used only to understand behaviour. Do not paste it into the repository.

## 13. Privacy and security

- vatSys Logger does not collect or upload any information about its users or about anyone in a recording.
- The plugin makes no outbound network request of its own. The playback server listens on a loopback address of the controller's machine and accepts the recorded callsign only.
- No telemetry, no automatic updates, no remote switches.
- Passwords, logon codes and tokens are never written into code, tests, recordings or error reports. A login packet is stored with its credential replaced.
- A recording holds personal data of other people: callsigns, real names and network IDs. It stays on the controller's machine. The plugin never sends it anywhere, and the README tells the controller what a recording contains before they share one.
- Audio holds the voices of other people: everyone who spoke on the recorded controller's radio frequencies. It is personal data like a recording and is treated the same way. Audio is kept only after the controller turned it on and agreed to the privacy policy.
- The plugin does not execute code read from the network or from a recording.
- Report a security or privacy problem through GitHub's private vulnerability reporting, or contact the repository owner privately. Do not open a public issue.

## 14. AI assistance

You may use AI to help write code and documentation. The person who submits a change is responsible for every line of it, exactly as if they had typed it.

- You can explain why every change in your pull request is written the way it is. If you cannot explain it, do not submit it.
- Code written by AI needs tests and needs verification in vatSys, like any other code.
- AI tools tend to invent internal vatSys member names and packet formats. Check both against the real assembly and against packets vatSys really sends before submitting.
- AI tools tend to write the same logic twice. Read the change for duplication before submitting.
- Do not give a real recording or real audio to an AI tool that sends data to a service outside your machine.
- Do not let AI generate bulk changes that you have not read one by one.
- AI tool configuration, prompts and memory files stay on your machine and are not committed.

## 15. Versioning and releases

Version numbers follow [Semantic Versioning](https://semver.org/) and are derived by MinVer from `v*` tags:

- **Major**: incompatible changes, such as a recording format that older versions of the plugin cannot read.
- **Minor**: new features that are backward compatible.
- **Patch**: fixes that are backward compatible.

CI is defined in [.github/workflows/build.yml](.github/workflows/build.yml). It runs the tests and builds the plugin against the official vatSys installer on pushes to `main` and on pull requests.

Releases are made by the repository owner:

1. Confirm that CI passes on `main` and that every change since the last release was verified in vatSys.
2. Tag `main` and push the tag, for example `git tag v0.2.0` then `git push origin v0.2.0`.
3. Check the generated release notes and add migration steps for incompatible changes.

A release is a zip of the plugin folder that unpacks into a profile's `Plugins` folder. It holds `VatsysLogger.dll`, `THIRD-PARTY-NOTICES.txt` and `PRIVACY.txt`.

If a released version has a problem, release a new patch version. Do not delete or move an existing tag.

## 16. License

By contributing you agree that your contribution is released under the [GNU General Public License, version 3 or later](LICENSE), with the additional permission in [LICENSE-EXCEPTION](LICENSE-EXCEPTION), and you confirm that you have the right to submit it.

Every new source file starts with this header, with the year the file was created:

```csharp
// Copyright (C) 2026 Xinrui WAN
// This file is part of vatSys Logger, licensed under the GNU GPL v3 or later,
// with the additional permission in LICENSE-EXCEPTION.
```

Use the comment syntax of the language of the file. Files that cannot hold a comment, such as JSON, need no header. Do not remove or change the header of an existing file.
