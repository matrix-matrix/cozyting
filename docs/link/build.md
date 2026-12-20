# 构建与校验 · link-v0.7.3

[项目主页](../../README.md) · [发布文件](https://github.com/matrix-matrix/cozyting/releases/tag/link-v0.7.3) · [修改范围](changes.md)

本次发布提供 Windows x64 安装程序、Android ARM64 APK、两个平台的源码包、更新清单和 SHA-256 校验值。也可在仓库检出 `link-v0.7.3`。平台源码包只保留各自的构建材料，共用的 Rust 核心随两包提供。完整代码及上游记录请查看 Git 标签。

## 安装前校验

在下载目录打开 PowerShell，分别执行下列命令，将输出与 [SHA256SUMS.txt](https://github.com/matrix-matrix/cozyting/releases/download/link-v0.7.3/SHA256SUMS.txt) 的同名文件逐字比较。

```powershell
Get-FileHash -Algorithm SHA256 .\CozyTing-Windows-0.7.0-x64-Setup.exe
Get-FileHash -Algorithm SHA256 .\CozyTing-Link-Android-0.7.3-arm64-v8a.apk
```

Windows 程序使用 Inno Setup 打包，无商业代码签名。Android 包名为 `io.github.matrixmatrix.cozyting.link`，版本号 62，证书标识为 `CN=CozyTing Link, O=matrix-matrix`。可用 Android SDK Build Tools 中的 `apksigner verify --verbose --print-certs` 核对。此处列的是 **APK 签名证书** 的 SHA-256，和 APK 文件本身的哈希值不同。

```text
6E:CA:AA:90:5E:CD:B7:26:12:AC:C8:35:04:70:A7:D0:10:43:79:D8:7B:A4:BF:95:1F:41:0D:9F:CC:27:08:4A
```

正式发布密钥不随源码提供。自行构建请使用自己的签名。只有同一包名需要匹配更新签名。Link 与原版包名不同，可以共存。参考 [Android 应用签名](https://developer.android.com/studio/publish/app-signing)。

## Windows

在源码根目录运行。依赖 Rust 稳定版、可用的 Windows x64 链接器、.NET 8 SDK 和 Inno Setup 6.7.4。首次构建需要下载依赖。详见 [Windows 构建说明](../../windows/BUILD.md)。

```powershell
.\windows\Build.ps1
dotnet run --project .\windows\Tests\GroupTests.csproj -c Release -- --mix
dotnet run --project .\windows\Tests\GroupTests.csproj -c Release --no-build -- --peer
dotnet run --project .\windows\Tests\GroupTests.csproj -c Release --no-build -- --layout
dotnet run --project .\windows\Tests\GroupTests.csproj -c Release --no-build
```

生成的安装程序在 `.local/setup`。脚本不会把 VB-CABLE 驱动打进安装包。虚拟声卡模式按 [Windows 使用说明](../../windows/使用说明.txt) 单独安装驱动。只需系统回环时可以不装驱动。

## Android

使用 JDK 17、Android SDK 36、NDK r28c、Rust 稳定版和 Gradle Wrapper。将 `ANDROID_HOME` 指向 SDK。如使用发布页的 Android 源码包，已附本次构建的 ARM64 核心库，可直接到下面的 Gradle 步骤。Git 源码需要先生成该库。

以下命令适用于 Windows x64 的 PowerShell，在源码根目录执行。

```powershell
rustup target add aarch64-linux-android
$llvm = Join-Path $env:ANDROID_HOME 'ndk\28.2.13676358\toolchains\llvm\prebuilt\windows-x86_64\bin'
$env:CARGO_TARGET_AARCH64_LINUX_ANDROID_LINKER = Join-Path $llvm 'clang.exe'
$env:CARGO_TARGET_AARCH64_LINUX_ANDROID_RUSTFLAGS = '-C link-arg=--target=aarch64-linux-android29 -C link-arg=-Wl,-z,max-page-size=16384'
cargo build --locked --release -p cozyting-core --features jni --target aarch64-linux-android
$abi = 'android/app/src/main/jniLibs/arm64-v8a'
New-Item -ItemType Directory -Force -Path $abi
Copy-Item -LiteralPath 'target/aarch64-linux-android/release/libcozyting_core.so' -Destination $abi
```

生成 APK、运行单元测试与 Lint。项目自带 Gradle Wrapper 的 JAR 文件。

```powershell
Set-Location android
java -classpath gradle/wrapper/gradle-wrapper.jar org.gradle.wrapper.GradleWrapperMain :app:assembleStandardRelease :app:testStandardDebugUnitTest :app:lintStandardDebug
```

APK 位于 `app/build/outputs/apk/standard/release`。没有配置发布签名时输出未签名包。使用自有 keystore 和 Android SDK 的 `apksigner` 完成签名，不要把密钥、密码、配对资料、诊断日志和本地配置提交到 Git。

## 版本核对

Windows 安装程序沿用已验证的 0.7.0，客户端代码未变。Windows 和 Android 的 Rust 构建使用 `--remap-path-prefix` 移除本机用户目录。下表列出本次 Android 构建的检查结果，以及 Windows 0.7.0 的原有验证记录。

| 项目 | 结果 |
| --- | --- |
| Windows 核心 | 103 项通过 |
| 混音、播放去向和发现 | 37 项通过，覆盖四种去向之间的转换 |
| 配对与传输 | 8 项通过 |
| 界面 | 5 项通过，包括双栏、矮屏滚动和窄屏换行 |
| 两个模拟接收端 | 21 项通过 |
| Android 标准调试版单元测试 | 326 项通过，无失败或跳过 |
| Android Lint | 0 个错误，84 条警告，包含本地化和证书校验等提示 |

在一部 Android 手机上撤销旧权限后，通过 Link 本机配对完成授权、撤销和再次授权，逐次核对系统结果。验证了从无线调试、音量键辅助均关闭的状态启动双端投送，两个开关按需启用。Windows 上核对了实际双栏主窗口。四种去向通过手机、电脑到同一台智能家庭屏 10 的连接状态及系统输出进行核对。多台实体音箱之间的声学同步仍需现场确认。覆盖安装后，配对与原按需设置均保留。

**首页与版本更新验证**　在 Android 16 手机上连接电脑和一台家庭屏，依次从首页选择「仅电脑投送」「双端投送」「各自本地」「仅手机投送」。核对选中状态、手机投送服务、协同连接和电脑输出。检查通知仅显示标题及两个开关。在「关于窝爱听」手动检查更新，核对版本号及 GitHub 仓库。多台实体接收端不在本次测试范围内。

**通知栏既有验证**　在一部 Android 16 手机上，让 Link 退到后台后下拉一次通知栏，分别从双端投送、仅电脑投送、仅手机投送、各自本地切换手机或电脑，共八种单步切换。逐次核对通知栏是否保持展开、快捷面板是否被唤起、手机服务和两端到家庭屏的连接。随后断开协同，复测手机停止、重复点当前选项和从快捷通知恢复。只有点标题时打开快捷面板。其他厂商系统和需要新投屏授权的会话不在此次实机验证范围内。

[Windows 主窗口预览](windows-rooms.png)由布局测试在独立配置目录里生成，使用模拟房间。正式安装包不包含测试配对资料。手机通知预览由 Android 测试直接渲染，示例使用模拟设备名。首次配对请核对指纹并使用可信网络。
