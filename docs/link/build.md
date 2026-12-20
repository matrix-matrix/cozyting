# 构建与校验 · link-v0.6.3

[项目主页](../../README.md) · [发布文件](https://github.com/matrix-matrix/cozyting/releases/tag/link-v0.6.3) · [修改范围](changes.md)

本次发布提供 Windows x64 安装程序、Android ARM64 APK、两个平台的源码包、更新清单和 SHA-256 校验值。也可在仓库检出 `link-v0.6.3`。平台源码包只保留各自的构建材料，共用的 Rust 核心随两包提供。完整代码及上游记录请查看 Git 标签。

## 安装前校验

在下载目录打开 PowerShell，分别执行下列命令，将输出与 [SHA256SUMS.txt](https://github.com/matrix-matrix/cozyting/releases/download/link-v0.6.3/SHA256SUMS.txt) 的同名文件逐字比较。

```powershell
Get-FileHash -Algorithm SHA256 .\CozyTing-Windows-0.6.1-x64-Setup.exe
Get-FileHash -Algorithm SHA256 .\CozyTing-Link-Android-0.9.14-smart14.3-arm64-v8a.apk
```

Windows 程序使用 Inno Setup 打包，无商业代码签名。Android 包名为 `io.github.matrixmatrix.cozyting.link`，版本号 57，证书标识为 `CN=CozyTing Link, O=matrix-matrix`。可用 Android SDK Build Tools 中的 `apksigner verify --verbose --print-certs` 核对。此处列的是 **APK 签名证书** 的 SHA-256，和 APK 文件本身的哈希值不同。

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

本次公开构建在编译时使用 Rust 的 `--remap-path-prefix` 移除本机用户目录。Windows 核心测试 103 项通过。另有混音和发现 12 项、配对与传输 8 项、界面布局 1 项、两个模拟接收端 21 项检查通过。Android 单元测试 303 项通过（含 4 项通知合并与服务切换测试和 3 项界面测试），Lint 报告 0 个错误、84 条警告。警告涉及本地化、自定义 TLS 证书校验等。首配请核对指纹，勿在公共网络配对。

此版在魅族 22 上覆盖安装，已核对主页和点击投送通知打开的快捷面板。两个齿轮均可进入电脑协同页。原有的无线调试配对、电脑配对和按需设置保留，覆盖安装后已重新加入混音。图标预览使用 Android 测试环境分别渲染浅色与深色自适应图标。
