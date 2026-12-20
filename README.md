# 窝爱听 · 双端协同版

**在手机上听番茄小说，让电脑放背景音乐，客厅和卧室一起听。** 也可以只开手机或只开电脑，向支持小米妙播（MiPlay）的家庭屏、智能音箱投送声音。

这是 [matrix-matrix/cozyting](https://github.com/matrix-matrix/cozyting) 维护的非官方衍生版，基于 [JasirVoriya/cozyting](https://github.com/JasirVoriya/cozyting) 的 [v0.9.14](https://github.com/JasirVoriya/cozyting/releases/tag/v0.9.14)，并包含上游随后合入的 [投屏停止修复 #102](https://github.com/JasirVoriya/cozyting/pull/102)。准确基线为 [`a0e3357`](https://github.com/JasirVoriya/cozyting/tree/a0e3357e9baa71d9eb1594a17f46366be7857fbb)。感谢原作者和项目贡献者。与小米官方无隶属关系。

[**下载安装包**](https://github.com/matrix-matrix/cozyting/releases/tag/link-v0.6.3) · [**手动与自动授权 · WRITE_SECURE_SETTINGS**](#手动和自动授权) · [混音与接管](#一起播放) · [常见问题](#常见问题) · [源码构建](docs/link/build.md) · [English](README_EN.md) · [日本語](README_JA.md)

![手机声音和电脑全局声音在 Windows 混合，向客厅家庭屏和卧室智能音箱分发同一份立体声](docs/link/signal.svg)

## 下载

| 平台 | 安装文件 | 运行条件 |
| --- | --- | --- |
| Windows | [下载 0.6.1 x64 安装程序](https://github.com/matrix-matrix/cozyting/releases/download/link-v0.6.3/CozyTing-Windows-0.6.1-x64-Setup.exe) | Windows 10 2004 及以上或 Windows 11，安装 [.NET 8 桌面运行时 x64](https://dotnet.microsoft.com/download/dotnet/8.0) |
| Android | [下载 0.9.14+smart.14.3 APK](https://github.com/matrix-matrix/cozyting/releases/download/link-v0.6.3/CozyTing-Link-Android-0.9.14-smart14.3-arm64-v8a.apk) | Android 10 及以上，64 位 ARM 手机。单 App 隔离推荐 Android 13 及以上 |
| 开发者 | [Windows 源码](https://github.com/matrix-matrix/cozyting/releases/download/link-v0.6.3/CozyTing-Windows-0.6.1-source.zip) · [Android 源码](https://github.com/matrix-matrix/cozyting/releases/download/link-v0.6.3/CozyTing-Android-smart14.3-source.zip) | [完整源码](https://github.com/matrix-matrix/cozyting/tree/link-v0.6.3) · [SHA-256 校验值](https://github.com/matrix-matrix/cozyting/releases/download/link-v0.6.3/SHA256SUMS.txt) |

> [!IMPORTANT]
> **可与原版并存。** 新版桌面名称为「窝爱听 Link」，应用 ID 为 `io.github.matrixmatrix.cozyting.link`。原版与旧协同版使用 `com.cozyting.app`。两个包可以同时安装，无需卸载原版。新包的设置、权限、调试配对和电脑配对相互独立，首次使用请按引导配置。
>
> **投送和电脑协同共用一张常驻通知。** 点正文调设备和音量，混音时可直接接管、暂停或停止。如果同时运行两个 App，各自仍会显示自己的通知。旧包正在投送时，请先停止旧包投送并断开协同，避免抢占音箱。
>
> Windows 安装程序未做商业代码签名。请核对仓库和文件哈希。虚拟声卡驱动由 [VB-Audio](https://vb-audio.com/Cable/) 独立提供，已有 VB-CABLE 时无需重复安装。

**安卓新版外观**　Link 保留原来的小屋和小猫，浅色图标用浅青蓝底，深色图标用深海蓝底。首页与通知快捷面板的「电脑协同」按钮右侧都有齿轮。点按钮或齿轮都能打开协同设置。

<p align="center"><img src="docs/link/link-icons.png" width="264" alt="窝爱听 Link 浅青蓝与深海蓝两款桌面图标"></p>

[手动开关、ADB 授权和撤销](#手动和自动授权) · [查看两处按钮的浅色和深色预览](docs/link/android.md#图标和电脑协同入口) · [新旧版本并存、迁移与通知控制 →](docs/link/android.md#新旧版本并存)

## 相比上游增加了什么

上游已提供 Android 和 macOS 客户端、MiPlay 多音箱投送、安卓无感采集及单 App 隔离等能力。以下是本分支的改动。此次发布的双端协同适用于 **Windows 与 Android**。

| 场景 | 本版改动 |
| --- | --- |
| 从音乐切回听书 | 把 Google Play 版番茄免费小说 `com.dragon.read.oversea.gp` 加入常用音源候选。兼顾国内版 `com.dragon.read`，处理播放器沿用旧音轨时手机仍出声、音箱无声的问题。静音策略按音源保存。 |
| 只想让音箱读小说 | 无感模式选「单 App 隔离」和「智能」。优先让所选应用单独送到音箱，检测到旧音轨未切换才尝试兼容路径。其他应用可以继续在手机播放，效果取决于系统和播放器。 |
| 想让几个应用一起响 | 「兼容模式（旧机投屏）」固定为全局媒体。投屏确认后可同时采集多个应用允许共享的媒体声音，例如番茄朗读和小红书视频。 |
| 每次投送都要找开关 | 已配对且授权后，无感模式可在主动投送时按需开启无线调试。按需音量键辅助在投送期间接管音量加减。正常停止后，仅恢复本次临时改过的开关。 |
| 在电脑选输出设备 | 新增 Windows 客户端。用系统回环采集全局音频，或把 VB-CABLE 的播放端命名为「小米妙播」，从系统声音菜单切换。包含托盘、安装及卸载流程。 |
| 手机与电脑同时播放 | 手机经局域网把声音送给电脑。电脑混合两路音频，统一投给所选房间。两路分别调音量、静音和延迟，可开启混音限幅，以及手机出声时自动压低电脑音量。 |
| 两端相互遥控 | 自动发现、临时配对码、双向授权。手机可控电脑的音箱组、播放器与输出设备。电脑可控手机播放器、手机音源及手机直投时的音箱音量。 |
| 不同房间音量、延迟不同 | 总音量统一设置，分音量独立微调。可逐台加减或输入毫秒数，重连后沿用。支持高音量保护、空闲停投、交还手机直投和失联恢复。 |

## 第一次使用

### 手机直接投送

1. 手机与音箱接入同一局域网，确认音箱支持妙播。打开窝爱听，在输出设备里选择家庭屏或音箱。
2. 想先试声音，可选「兼容模式（旧机投屏）→ 全局媒体」，按系统提示确认共享。需要跨应用时，若系统提供范围选择，选「整个屏幕」。此模式通过系统投屏授权采集播放音频，无需无线调试。
3. 想投番茄同时在手机听其他声音，可在 Android 13 及以上选择「无感模式 → 单 App 隔离」。先按引导完成本机无线调试配对，再选「番茄免费小说」和「智能」静音策略。需要自动跟随正在播放的应用时，再开启通知使用权。
4. 在桌面、锁屏或其他应用中按音量键，先试「后台音量键控制音箱」。部分系统优先调手机，可另开「投送音量键辅助」。**侧键调当前音箱组总音量，单个房间用分音量滑块。**

### 手动和自动授权

**只想调音箱音量，可以先走手动路径。** 在 Link 打开「设置 → 投送与系统权限 → 后台音量键控制音箱」。如果桌面、锁屏和阅读页的侧键都能调音箱，到这里就够了。

| 需求 | 手动路径，无需额外 ADB 授权 | 自动路径，需要 `WRITE_SECURE_SETTINGS` |
| --- | --- | --- |
| 其他 App 在前台时用侧键控制音箱 | 到手机「设置 → 无障碍 → 已安装的服务」，选择「窝爱听 Link · 投送音量键辅助」并亲自确认。用完可在同处关闭 | 保留「后台音量键控制音箱」。未投送时先关闭「投送音量键辅助（可选）」，再打开「投送时按需开启音量键辅助」。音箱开始播放后临时启用，正常停止后恢复 |
| 无感模式的无线调试 | 在「开发者选项」手动开关「无线调试」，首次按 App 引导完成本机配对 | 保留开发者选项，先完成无线调试配对，再打开「投送时按需开启无线调试」。连接可信 Wi-Fi 后，从前台主动开始无感投送时按需启用 |

> [!WARNING]
> **权限范围**　[WRITE_SECURE_SETTINGS](https://developer.android.com/reference/android/Manifest.permission#WRITE_SECURE_SETTINGS) 可读写多项系统安全设置，权限范围大于这两个开关。Link 在这里用它切换无线调试、管理自己的音量键辅助。两项自动功能可分别关闭。只在信任安装包和电脑时授权。仅使用手动路径可跳过下面的命令。

**首次授权（Windows）**　先装「窝爱听 Link」。手机开启开发者选项和 USB 调试，用数据线连接一台可信电脑，在手机确认 USB 调试授权。下载并解压 [Android SDK Platform-Tools](https://developer.android.com/tools/releases/platform-tools)，在含 `adb.exe` 的文件夹打开 PowerShell。只连接一部 USB 手机，依次执行下列命令。

```powershell
.\adb.exe devices
.\adb.exe -d shell pm path io.github.matrixmatrix.cozyting.link
```

看到目标手机状态为 `device`，且第二条命令返回 `package:…/base.apk` 后，执行**授权**。

```powershell
.\adb.exe -d shell pm grant io.github.matrixmatrix.cozyting.link android.permission.WRITE_SECURE_SETTINGS
```

**验证**　授权命令成功时通常没有输出。运行下方命令，看到 `granted=true` 后重新进入 Link 的「投送与系统权限」，再打开需要的按需选项。完成后可关闭 USB 调试。

```powershell
.\adb.exe -d shell "dumpsys package io.github.matrixmatrix.cozyting.link | grep 'android.permission.WRITE_SECURE_SETTINGS: granted='"
```

**撤销**　先正常停止投送，退出遥控，关闭两项按需开关，检查系统中的辅助和无线调试是否已关闭。重新连接已授权的 USB 调试设备，单独执行下方命令，再用上面的验证命令检查。撤销写权限不会替你关闭已经开启的服务。

```powershell
.\adb.exe -d shell pm revoke io.github.matrixmatrix.cozyting.link android.permission.WRITE_SECURE_SETTINGS
```

只想停止自动开关其中一项时，在 Link 里关闭对应选项即可。撤销系统权限会同时影响两项。部分系统不允许授予此权限，可继续使用手动路径。详见 [首次配对、开关恢复规则和常见报错](docs/link/android.md#自动路径)。

### Windows 单独投送

1. 安装 .NET 8 桌面运行时和窝爱听。先用「系统回环」与「测试音」核对设备。回环模式下电脑也可能出声。
2. 勾选所有要听的房间。若发现设备却连接超时，在受信任的家庭专用网络中点「设置 → 允许所选音箱回连」，核对管理员提示。地址改变后可重选并更新规则。
3. 希望电脑扬声器安静时，安装官方 VB-CABLE，按安装器提示完成设置。把 **CABLE Input** 的播放设备别名改成「小米妙播」。在窝爱听选择「虚拟声卡」，勾选自动投送，让程序在托盘运行。
4. Windows 11 按 `Win + Ctrl + V`，选「小米妙播」。切回耳机或原扬声器可停止自动投送。独占输出或固定到其他声卡的程序可能不进入这一路。

<details>
<summary><b>查看 Windows 界面示例</b> · 客厅 45%，卧室 30%，卧室额外延迟 120 毫秒</summary>

<p align="center"><img src="docs/link/windows-rooms.png" width="600" alt="Windows 多房间投送界面。两个房间分别有音量和延迟按钮，下方可控制总音量、虚拟声卡和全组缓冲。"></p>

图片由正式界面的布局测试生成，使用两个模拟接收端和回环地址。示例数值可按自己的房间调整。

</details>

## 一起播放

**先在手机打开「电脑协同 · 遥控与混音」，再在 Windows 点「手机协同」。**

1. **找手机**　手机停在协同页时响应搜索。仅有一台应答时电脑自动选中，多台时从列表选择。必要时点「搜索手机」，不支持广播的网络可手填手机 Wi-Fi 地址。
2. **核对身份**　电脑点「开始配对」。按提示允许指定手机在专用网络回连。两端显示的指纹一致后，把电脑显示的 6 位临时码输入手机。配对会保留，地址变化可用「搜索手机 → 更新地址」。
3. **分别授权**　电脑按需勾选「允许手机遥控电脑」「允许接收手机声音」，手机按需开启「允许电脑控制手机播放」。只当遥控器用时，手机无需采音。
4. **开始混音**　电脑选择音箱并投送，手机点「加入混音」。手机已经直投时也能发起交接。看到「双端混音」后，两端可以播放不同内容，各房间听到同一份混合后的立体声节目。
5. **离开电脑**　手机点「手机接管」，或电脑点「交还手机」。电脑退出、休眠或失联时手机也会尝试恢复直投，前提是手机仍能采音并访问音箱。重建连接可能短暂停顿。

电脑托盘可以邀请混音或交还投送。手机可从协同通知进入，也可自行将「电脑协同」磁贴添加到控制中心。协商模式可选智能协商、混音优先、独占播放、每次询问。

### 怎么调声音

| 想调什么 | 操作 |
| --- | --- |
| 小说被音乐盖住 | 先降低电脑音源比例，或打开「手机出声时自动压低电脑音量」。手机安静后电脑音量逐渐恢复。该选项对手机发送的所有声音生效。 |
| 只想暂时听电脑 | 将手机音源比例调到 0，或点「暂停传输」。恢复后无需重新配对。 |
| 客厅与卧室音量不同 | 先设总音量，再分别微调。再次调整总音量会把已选音箱设为同一数值。Windows 范围 0–100%，默认跨过 60% 前确认，可在设置调整保护阈值或关闭保护。 |
| 两个房间有回声 | 给先响的房间增加单台补偿，建议从 10 毫秒开始。全组缓冲影响所有房间。电脑和手机的音源延迟只改变两路混合前的相对时间。 |
| 暂停很久也想保持连接 | 「空闲停投」设 0 表示保持。设为 1–60 分钟时，两路均持续安静达到设定时长后释放音箱。 |

## 常见问题

**能用哪些设备？** 接收端需要支持 MiPlay 并允许局域网连接。能连蓝牙或能在米家里看到设备，并不能保证支持妙播。此版未集成小爱音箱 Play 增强版的独立转发方案。多房间同步指各房间播同一份节目，不提供左右声道拆分或 5.1 环绕声。

**两端能控制对方的系统音量吗？** 双向遥控主要控制窝爱听的音源比例、投送总音量、分房间音量及播放器。电脑主音量和手机系统媒体音量仍由各自系统管理。切歌、暂停等命令需要播放器支持。

**只有一路或某个 App 没声音？** 先分别播放，检查混音比例、暂停传输、采集范围，以及播放器是否拿走了音频焦点。受保护内容或主动禁止共享的应用可能无法捕获。只有设备已连接且持续播放的音轨才能被混合。

**会把声音上传到云端吗？** 协同音频经局域网传输，双端链路使用 TLS 和配对证书指纹。混音无需小米账号或麦克风，不保存朗读或音乐。自动检查更新可能访问本 Fork 的 GitHub 发布服务。全局投送可能包含其他应用和提示音，请在可信网络里使用。

**验证到了哪一步？** Windows、魅族 22 与一台小米智能家庭屏 10 完成双端听感测试、双向遥控、交接和自动发现。两个模拟接收端验证了同一时间轴、分音量、独立延迟与重连。多台真实音箱的听感、突然断电和不同厂商的后台策略仍需实机验证。

## 源码与许可

- [构建与校验](docs/link/build.md) · [Windows 安装和卸载](windows/使用说明.txt) · [Android 采集与权限](docs/link/android.md)
- [Android 客户端](android/) · [Windows 客户端](windows/) · [共用 Rust 核心](core/) · [本次变更](docs/link/changes.md)
- 本分支保留上游代码及版权声明，按 [AGPL-3.0-only](LICENSE) 提供。Windows 音频使用 [NAudio](windows/NAudio-LICENSE.txt)。VB-CABLE 由 VB-Audio 独立分发。
