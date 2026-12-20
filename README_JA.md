# CozyTing Link · Windows と Android の連携版

[简体中文](README.md) · [English](README_EN.md) · [ダウンロード](https://github.com/matrix-matrix/cozyting/releases/tag/link-v0.6.3) · [ビルド手順](docs/link/build.md)

[JasirVoriya/cozyting](https://github.com/JasirVoriya/cozyting) の [v0.9.14](https://github.com/JasirVoriya/cozyting/releases/tag/v0.9.14) に上流の画面共有修正を含めた [a0e3357](https://github.com/JasirVoriya/cozyting/tree/a0e3357e9baa71d9eb1594a17f46366be7857fbb) を基にした非公式派生版です。Windows 版と、スマートフォンと PC の音声を家庭内 LAN でミックスする機能を追加しました。追加機能の画面表示は主に中国語です。

[Windows 0.6.1 x64](https://github.com/matrix-matrix/cozyting/releases/download/link-v0.6.3/CozyTing-Windows-0.6.1-x64-Setup.exe) · [Android 0.9.14+smart.14.3 arm64](https://github.com/matrix-matrix/cozyting/releases/download/link-v0.6.3/CozyTing-Link-Android-0.9.14-smart14.3-arm64-v8a.apk) · [SHA-256](https://github.com/matrix-matrix/cozyting/releases/download/link-v0.6.3/SHA256SUMS.txt)

CozyTing Link は独立したパッケージ名 `io.github.matrixmatrix.cozyting.link` を使用し、元の `com.cozyting.app` と共存できます。元のアプリを削除する必要はありません。権限とペアリングは Link で別途設定してください。Link のキャストと PC 連携は一つの常駐通知にまとまります。同じ部屋に配信する前に、もう一方のアプリの配信を停止してください。Windows 版のインストーラーは未署名です。

Link のアイコンは青い背景になりました。ホーム画面と通知から開く操作パネルでは、PC 連携のボタンか右側の歯車をタップすると設定を開けます。[画面例](docs/link/android.md#图标和电脑协同入口)もご覧ください。前の Link 版から上書きで更新できます。

## 使い方

1. PC、スマートフォン、MiPlay 対応機器を同じ家庭内 LAN に接続します。Windows 10 バージョン 2004 以降と [.NET 8 デスクトップ ランタイム x64](https://dotnet.microsoft.com/download/dotnet/8.0) が必要です。システムのループバックか、別途導入した [VB-CABLE](https://vb-audio.com/Cable/) を使用します。
2. Android 10 以降では、システムで画面共有を許可すると対象メディアの音声を送れます。Android 11 以降ではワイヤレス デバッグのペアリングが利用できます。アプリごとの分離は Android 13 以降に対応します。Google Play 版の番茄小説で切り替え前から再生中の音声を扱う処理も追加しました。
3. スマートフォンの「电脑协同」と PC の「手机协同」を開きます。両方の画面で指紋が一致することを確認し、一時コードをスマートフォンに入力します。リモコンと音声受信は別々に許可できます。「加入混音」で PC に音声を送ります。
4. PC でミックスした同じステレオ音声を各部屋に送ります。音源ごとの音量と、部屋ごとの音量・遅延を調整できます。「手机接管」を選ぶとスマートフォンからの直接再生に戻ります。

音量キー補助は Android のユーザー補助設定で手動で有効にできます。この補助機能とワイヤレス デバッグの自動切り替えには、強力な `WRITE_SECURE_SETTINGS` 権限と対応する OS が必要です。[設定と権限の取り消し手順（中国語）](docs/link/android.md) を確認してください。

実機でのミックス再生は Xiaomi Smart Home Screen 10 一台で確認しました。複数台の同期と再接続は二台の模擬受信機で検証しています。[変更点](docs/link/changes.md) · [AGPL-3.0-only](LICENSE)

## Android の任意の権限

**手動**　Link のバックグラウンド音量操作を有効にし、必要なら Android のユーザー補助で Link の音量キー補助を手動でオン・オフします。ワイヤレス デバッグはペア設定後に開発者向けオプションから切り替えます。手動操作には下記の権限は不要です。

**自動**　[WRITE_SECURE_SETTINGS](https://developer.android.com/reference/android/Manifest.permission#WRITE_SECURE_SETTINGS) は、複数のシステム設定を変更できる強い権限です。Link は自分の音量キー補助とワイヤレス デバッグの切り替えに使います。信頼できる APK と PC でのみ設定してください。USB デバッグを許可したスマートフォンを一台だけ接続し、[Platform-Tools](https://developer.android.com/tools/releases/platform-tools) のフォルダで PowerShell を開きます。

```powershell
.\adb.exe -d shell pm grant io.github.matrixmatrix.cozyting.link android.permission.WRITE_SECURE_SETTINGS
.\adb.exe -d shell "dumpsys package io.github.matrixmatrix.cozyting.link | grep 'android.permission.WRITE_SECURE_SETTINGS: granted='"
```

`granted=true` を確認し、Link で必要な自動設定を選びます。音量キー補助はキャスト前にオフにし、バックグラウンド音量操作はオンにします。ワイヤレス デバッグには初回のペア設定、開発者向けオプションと Wi-Fi 接続が必要です。

**取り消し**　キャストとリモコンを終了し、二つの自動設定をオフにして、Android 側でも不要なサービスを停止します。取り消しだけでは動作中のサービスは止まりません。次のコマンドを実行し、上記の確認を繰り返します。

```powershell
.\adb.exe -d shell pm revoke io.github.matrixmatrix.cozyting.link android.permission.WRITE_SECURE_SETTINGS
```
