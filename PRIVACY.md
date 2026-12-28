# 通信と保存データ / Privacy

- 音量管理は端末内で行います。Windows の音声セッション、音量、音声レベルを参照します。音声の録音・送信機能はありません。実装は src/Engine.cs、src/Peaks.cs にあります。
- 設定は %LOCALAPPDATA%\VolumeMemoryMixer の settings.xml とバックアップに保存されます。旧版 StellaGuardMix からの移行や破損ファイルの保管があります。アプリのパス、デバイス識別子、別名などから利用環境が分かることがあります。設定の書き出しやログを共有する前に内容をご確認ください。
- 更新確認は起動時と以後24時間ごとに GitHub API の noilog/VolumeMemoryMixer のリリース一覧を取得します。設定の「全般」で自動確認を無効にできます。手動確認も可能です。更新を承認すると GitHub の配布先から ZIP を取得します。通信先には接続元 IP や VMM のバージョンが伝わります。設定やアプリ一覧は送信しません。実装は src/Updates.cs にあります。

Volume control uses Windows audio sessions and level meters locally. VMM does not record or upload audio.
Local settings and recovery copies under %LOCALAPPDATA%\VolumeMemoryMixer may contain paths,
device identifiers and aliases. Review exports and diagnostic logs before sharing them.
VMM checks GitHub releases at startup and every 24 hours. Disable automatic checks in General
or check manually. Approved updates download a ZIP from GitHub. Requests expose your IP address
and VMM version, but do not upload settings or application lists.
