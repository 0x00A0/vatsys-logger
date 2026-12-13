<div align="center">

# vatSys Logger

**一个vatSys回放工具类插件。**

[English](README.md) | **简体中文**

[![Build](https://github.com/0x00A0/vatsys-logger/actions/workflows/build.yml/badge.svg)](https://github.com/0x00A0/vatsys-logger/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/0x00A0/vatsys-logger?include_prereleases)](../../releases)
[![License: GPL v3 or later](https://img.shields.io/badge/license-GPL--3.0--or--later-blue.svg)](LICENSE)
[![vatSys plugin](https://img.shields.io/badge/vatSys-plugin-2b5f8a.svg)](https://virtualairtrafficsystem.com/)
[![.NET Framework 4.7.2](https://img.shields.io/badge/.NET%20Framework-4.7.2-512bd4.svg)](https://dotnet.microsoft.com/download/dotnet-framework/net472)
[![Platform: Windows](https://img.shields.io/badge/platform-Windows-0078d4.svg)](#安装)
[![Conventional Commits](https://img.shields.io/badge/commits-conventional-fe5196.svg)](https://www.conventionalcommits.org/)

<img src="docs/images/playback-window.png" alt="vatSys 里的回放窗口" width="520">

</div>

---

vatSys Logger 是 [vatSys](https://virtualairtrafficsystem.com/) 的一个插件。管制期间，插件将 vatSys 和网络之间收发的每个FSD数据包存进一份**录制文件**。之后通过这份文件，vatSys 可做到完全相同操作地回放之前的上管记录。 

本插件操作与原理受到了Euroscope的原生回放功能的启发。


## 目录

- [功能](#功能)
- [安装](#安装)
- [录制](#录制)
- [回放](#回放)
- [录制文件里有什么](#录制文件里有什么)
- [路线图](#路线图)
- [从源码构建](#从源码构建)
- [参与贡献](#参与贡献)
- [许可证](#许可证)

## 功能

| | |
|---|---|
| **非侵入式录制** | 在真实VATSIM网络上连接插件只**读取**、不发送或篡改任何数据。 |
| **完整还原回放** | 录制内容由 vatSys 自己处理显示，航迹、标牌、进程单和各个窗口都按原本上线时的操作。能完整还原管制员的激活、接收、移交、放弃、更改高度，以及修改航路等指令。 |
| **一键回放** | 选一份录制文件播放，vatSys 能自动连上本插件的本地回放服务器。 |
| **播放控制** | 与Euroscope相同的回放控制操作。 |
| **包含完整的文字消息记录** | 录制时管制员收发的消息和频率上收发的文字指令也被记录用于回放。 |
| **语音录制和回放** | 频率上的语音可以和录制文件一起保存，回放时和交通同步播放。 |
| **密码安全** | 登录包写入文件前，你的密码或令牌会被替换掉。回放结束后，你保存的登录信息会恢复原样，以保证管制员的VATSIM账号安全。 |
| **兼容所有VATSYS扇区/插件** | 插件仅忠实记录FSD数据包，回放文件不依赖于特定版本或插件的vatSys |

## 安装

需要 Windows 和 vatSys。

1. 从[release页](../../releases)下载 `VatsysLogger-<version>.zip`。
2. 关闭 vatSys。
3. 解压到你的 Profile 的插件文件夹，得到：

   ```
   Documents\vatSys Files\Profiles\<Profile>\Plugins\VatsysLogger\VatsysLogger.dll
   ```

   压缩包里还有 `THIRD-PARTY-NOTICES.txt`，是插件所含的一个库的许可证；以及 `PRIVACY.txt`，是录制音频的隐私政策。

4. 如果 Windows 拦截了文件，打开它的属性并勾选**解除锁定**。
5. 用这个 Profile 启动 vatSys，菜单栏会出现 **Logger** 菜单。

要卸载插件，关闭 vatSys 后删除 `VatsysLogger` 文件夹。

## 录制

1. 打开 **Logger** 菜单并勾选 **Record connections**。这个设置会被记住，从下一次连接起生效。
2. 想把语音也录下来，就勾选 **Record audio**。第一次勾选时会弹出隐私政策，需要你同意。
3. 照常连线管制。
4. 断开连接后会弹出一个小窗询问 **Keep this recording?** 选 **Keep** 或 **Discard**。直接关掉窗口会保留文件。

录制文件是与Euroscope同格式（由于雷达差异，其中内容可能并不相互兼容）的纯文本log，保存在：

```
Documents\vatSys Files\Recordings\
```

文件名由第一个数据包的 UTC 时间和你的呼号组成，例如 `20261206_2125_ZSSS_APP.txt`。

语音保存在录制文件旁边，文件名相同，扩展名是 `.audio`。选 **Discard** 会把两个文件一起删掉。

## 回放

1. 先从网络断开。
2. 打开 **Logger › Playback**。
3. 按 **Browse...** 选一份录制文件。窗口会显示文件名和录制时的管制员。
4. 按播放。vatSys 会以录制时的管制员身份连接 **Playback** 服务器，回放随即开始。

选中录制文件期间，连接窗口里会多出一个 **Playback** 服务器，呼号和密码两栏被锁定。

| 控件 | 作用 |
|---|---|
| 播放 / 暂停 | 开始、暂停和继续回放。暂停时画面保持不动，主窗口顶部闪烁显示 **PAUSED**。 |
| 快进 | 向前跳一分钟。 |
| 速度 | 1x、2x、4x、8x 或 16x 倍速播放。 |
| 进度条 | 显示开始时间、结束时间和当前时间。可以通过点击来快进。 |
| Suppress alerts | 抑制回放时的各类告警。 |
| Play audio | 录制文件带有语音文件时播放录下的语音。只有 1x 速度下有声音。 |

所有录到的频率会一起从 vatSys 音频设置里选的输出设备播放。飞行员的声音和当时无线电里听到的一样，你自己的声音不加无线电效果。协调线路的通话没有录制。扬声器分配和附加输出设备的设置不会跟随。

关闭回放窗口就结束回放。连接窗口和你保存的登录信息会恢复正常上线的原样。

## 录制文件里有什么

一份录制文件包含一次连接中管制员的 vatSys 收发的每个数据包，以及各自的时间。里面有范围内飞行员和管制员的呼号、真实姓名和网络 ID，也有他们在你的频率上和发给你的文字消息。

语音文件里有频率上飞行员和管制员的声音，也有你自己的声音。

分享录制文件之前，请务必考虑文件里的其他人隐私。

## 路线图

- [x] **AFV 语音的录制和回放。** 把频率上的语音和录制文件一起保存，回放时和交通同步播放。
- [ ] **从任意位置回放。** 跳到录制文件的任意位置，向前向后都可以。
- [ ] **完整回放 EuroScope 日志。** 除了 vatSys Logger 自己的录制文件，也能回放 EuroScope 写的日志文件。

有想法或建议？欢迎开一个 [issue](../../issues)或参与到[贡献](#参与贡献)。

## 从源码构建

需要 Windows、[.NET SDK](https://dotnet.microsoft.com/download) 8 或更高版本，以及已安装的 vatSys。

```
git clone https://github.com/0x00A0/vatsys-logger.git
cd vatsys-logger
dotnet build VatsysLogger.sln -c Release
```

插件会生成在 `src\VatsysLogger\bin\Release\VatsysLogger.dll`。如果 vatSys 不在 `C:\Program Files (x86)\vatSys\`，在构建命令后加上 `-p:VatSysDir=<安装目录>`。

运行测试：

```
dotnet test tests/VatsysLogger.Tests -c Release
```

## 参与贡献

欢迎提交问题报告和 pull request。请务必先阅读 [CONTRIBUTING.md](CONTRIBUTING.md)（英文）。它是这个仓库的工程规范，规定了代码结构、访问 vatSys 内部的规则、测试和隐私政策。

若非必要，请不要把真实的录制文件附在公开的 issue 里。

## 许可证

vatSys Logger 是自由软件，按 [GNU 通用公共许可证第 3 版或更高版本](LICENSE)发布，并带有 [LICENSE-EXCEPTION](LICENSE-EXCEPTION) 中允许与 vatSys 链接的附加许可。

插件 DLL 内含 [Harmony](https://github.com/pardeike/Harmony)，它使用 MIT 许可证，声明见 [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)。

vatSys Logger 与 vatSys 和 VATSIM 没有隶属关系。
