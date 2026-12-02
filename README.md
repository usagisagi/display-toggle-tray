# DisplayToggleTray

![Icon](icon.png)

Windows の通知領域（タスクトレイ）に常駐し、右クリックメニューから
拡張ディスプレイごとに有効 / 無効を切り替える小さなアプリです。
管理者権限は不要です。
メニューの各ディスプレイには連番（1. 2. 3. …）が付き、番号は
ディスプレイごとに固定で、切り替えても他の番号は変わりません。

A tiny Windows tray app to enable / disable individual extended displays
from a right-click menu. No administrator rights required.

## 使い方

1. 起動すると通知領域にアイコンが現れます（ウィンドウはありません）。
2. 右クリックすると、接続されているディスプレイが名前付きで並びます。
   チェックが付いているものが現在有効なディスプレイです。
3. 項目をクリックすると、そのディスプレイだけ有効 / 無効が切り替わります。
4. アイコンをダブルクリックすると、全ディスプレイを有効化します
   （最後に保存された拡張デスクトップ構成を復元します）。
5. 終了はメニューの `Exit` から。

最後に残る 1 台だけは無効化できません（画面が全部消える事故を防ぐため）。

## SmartScreen の警告について

このアプリはコード署名をしていないため、ダウンロードした exe を
最初に起動するときに「Windows によって PC が保護されました」
（Microsoft Defender SmartScreen）が表示されることがあります。
その場合は「詳細情報」→「実行」を選んでください。
プロパティの「許可する」にチェックを入れるか、PowerShell で
`Unblock-File` を実行しても警告を外せます（版ごとに 1 回だけ必要です）。

## ビルド

要 .NET 8 SDK（Windows）。

```powershell
cd src
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true
```

成果物は `src/bin/Release/net8.0-windows/win-x64/publish/DisplayToggleTray.exe` です。
スタートアップに登録する場合は、この exe へのショートカットを
`shell:startup` フォルダに置いてください。

## 仕組み

Windows の CCD API（`QueryDisplayConfig` / `SetDisplayConfig`、
user32.dll）を使っています。

- **無効化**: 現在有効なパスから対象ディスプレイのパスを除き、
  `SDC_USE_SUPPLIED_DISPLAY_CONFIG` で再適用します。
- **有効化**: `QDC_ALL_PATHS` が返す候補パスは実在しない組み合わせも
  含むため、各候補を `SDC_VALIDATE` で検証し、通ったものだけを適用します。
  どの候補も通らない場合は `SDC_TOPOLOGY_EXTEND` で最後に保存された
  拡張構成を復元します。
- 適用時は `SDC_SAVE_TO_DATABASE` を付け、構成を Windows の
  永続化データベースに保存します。Windows が見たことのない組み合わせは
  `ERROR_GEN_FAILURE (31)` で失敗することがあり、その場合は一度
  Windows のディスプレイ設定でその組み合わせを有効化すると保存され、
  以後は切り替えできるようになります。

> 補足: Windows 11 24H2 では NirSoft MultiMonitorTool の `/enable` /
> `/disable` が動作しなくなったことが報告されています。本アプリが
> CCD API を直接使うのはそのためです。

## 既知の制限

- 複製（ミラーリング）構成は対象外です。拡張構成専用です。
- 有効化のフォールバック（`SDC_TOPOLOGY_EXTEND`）は、対象だけでなく
  保存された構成全体を復元します。そのため、複数台を個別に
  無効化した状態から 1 台だけを戻すと、保存時点の構成に戻ります。
- ディスプレイの名前は EDID の friendly name を表示します。
  取得できない場合は `Display <id>` と表示します。

## ライセンス

MIT License. See [LICENSE](LICENSE).
