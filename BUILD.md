# VMM 1.1.2 — ビルド / Build

Windows 11 x64、.NET Framework 4.8 以降、Visual Studio 2022 または Build Tools 2022 の
「.NET デスクトップ開発」を用意し、展開先で PowerShell を開きます。
Use Windows 11 x64, .NET Framework 4.8 or later and VS 2022 or Build Tools with .NET desktop development.
Open PowerShell in the extracted directory. No NuGet restore is needed.

~~~powershell
.\Build.ps1
# Optional compiler override / 自動検出できない場合
# .\Build.ps1 -Compiler 'C:\path\to\Roslyn\csc.exe'
~~~

出力先は artifacts/ です。通常版には src/ のみを使用し、配布形式の ZIP に本体と説明書、規約を収録します。
Outputs go to artifacts/. The release ZIP contains the application built from src/ and both documents.
The deterministic build flag differs from the original release. Do not use the published checksum for local builds.
公開済みの版とはビルドオプションが異なるため、公式ハッシュは自作版の照合には使えません。

## テスト / Tests

~~~powershell
.\Test.ps1
~~~

対話可能なデスクトップで実行してください。テスト画面が一時的に開きます。
設定の復旧、音量ルール、更新と復旧、ショートカット、初回案内、日英の画面を確認します。
更新テストはローカルの模擬データを使用します。画像は artifacts/ に出力されます。
手動の実機テストは対象外です。独自ビルドの起動時には公式版と設定を共有するため、別ユーザーでの確認を推奨します。
独自の変更を残すには公式版への更新を適用しないでください。

Use an interactive desktop. Test windows open briefly. The suite checks volume rules, settings recovery,
local update and rollback fixtures, shortcuts, onboarding and Japanese/English UI.
Screenshots are saved in artifacts/. Live audio tests are excluded. Custom builds share settings with
the official application. Use a separate Windows account for manual trials and decline official updates
to keep local changes.
