# ZipPla 全面再設計計画（.NET 10 + Avalonia、Windows / macOS 対応）

## 結論（要約）

- 現行 ZipPla は **.NET Framework 4.5.2 / WinForms**、自前コード約 10.7 万行（同梱ライブラリ含め約 63 万行）で、Win32 API に強く依存している。**移植ではなく新規実装**とし、現行コードは仕様・アルゴリズムの参照元として `source/` に残す。
- UI 基盤は **Avalonia**（.NET 10 LTS）。macOS 対応の要件から WPF / WinUI 3 / WinForms は除外。
- **ユーザーデータ互換を最優先**：ファイル名埋め込みのレート・タグ（`{zpi$r=3;...}` 形式）は同一仕様で読み書きする。`config.xml` は初回起動時の取り込み（インポート）で対応し、保存形式は新形式にする。
- 同梱ソース（iTextSharp / SharpCompress / TagLib / HtmlRenderer 等）は取り込まず **NuGet パッケージに置き換える**。
- macOS で **実現不可または代替が必要な機能**：Susie プラグイン（Windows ネイティブ DLL）、Explorer ツリー/シェルコンテキストメニュー、ファイル関連付けの実装方式、Win タッチ API。プラットフォーム抽象化層で分離する。
- 段階的に 7 フェーズで進める。フェーズ 1（基盤＋コアロジック）は Linux コンテナ上でビルド・テストまで完結可能。UI の実機確認は Windows / macOS 実機が必要。

---

## 1. 現状調査結果（事実）

### 1.1 構成

| 項目 | 内容 |
|---|---|
| ターゲット | .NET Framework 4.5.2、AnyCPU、`AllowUnsafeBlocks` |
| UI | WinForms（Form 派生 24 クラス）。`CatalogForm.cs` 34,137 行、`ViewerForm.cs` 16,018 行に処理が集中 |
| 自前コード | ルート直下 約 106,800 行 |
| 同梱ソース | iTextSharp 355,004 行 / TagLib 84,562 行 / SharpCompress 43,754 行 / HtmlRenderer 25,903 行 / ImageFormat 11,602 行（DDS 等）/ ExplorerTreeView 1,951 行 / Susie 1,520 行 / SevenZipExtractor 1,300 行 / LibAPNG 1,047 行 / WinTouch 997 行 / TouchLibrary 662 行 / FileOperation 565 行 |
| 同梱バイナリ | Microsoft.Deployment.Compression(.Cab).dll（CAB 展開） |
| ライセンス | AGPL（再設計版も派生物として AGPL を継承） |

### 1.2 Windows 依存箇所（grep による件数、同梱ライブラリ含む）

| 依存 | ファイル数 | 主な用途 |
|---|---|---|
| `DllImport` | 28 | Win32 全般、Susie、7z.dll、タッチ |
| `ComImport` | 8 | シェル（ExplorerTreeView、ShellContextMenu、ショートカット解決） |
| `System.Runtime.Remoting`（IPC チャネル） | 3 | 多重起動時のプロセス間通信（`Program.cs`、`CatalogForm.cs`、`ViewerForm.cs`） |
| `System.Windows.Media`（WPF） | 12 | WDP/JXR デコード、DDS 処理、リサイズ |
| `Microsoft.VisualBasic` | 2 | ごみ箱削除、`ComputerInfo`、`AppActivate` |
| `Encoding.GetEncoding` | 19 | Shift_JIS 等（.NET 10 では `CodePagesEncodingProvider` の登録が必要） |
| Ngen 関連 | 11 | 起動高速化（.NET 10 では ReadyToRun で代替） |

### 1.3 ユーザーデータの保存方式

| データ | 保存先 / 形式 | 再設計での扱い |
|---|---|---|
| レート・タグ | **ファイル名に埋め込み**（`{zpi$r=1..5;...}`、`ZipPlaInfo.cs`） | 同一仕様で完全互換。正規表現・往復変換をテストで固定する |
| 設定 | 実行ファイルと同じ場所の `config.xml`（`XmlSerializer`、`Configuration.cs`） | 新形式（JSON）で保存。旧 `config.xml` からのインポート機能を用意する |
| サムネイルキャッシュ | 実行ファイル横の `thumbnails/` | 互換なし。新規生成する（キャッシュなので失っても再生成可能） |
| 仮想フォルダ | `.sor` ファイル（`VirtualFolder.cs`） | 形式互換で読み書きする |
| スマートフォルダ | 設定内（`SmartFolder.cs`） | 設定インポートで移行する |

注：macOS の `.app` バンドル内は書き込み不可のため、設定とキャッシュの保存先は OS 標準の場所（`~/Library/Application Support/ZipPla`、`%APPDATA%\ZipPla`）に変更する。ポータブル運用（実行ファイル横に保存）は Windows のみのオプションにする。

### 1.4 対応形式（オリジナル readme 記載）

- 書庫 / PDF：zip, rar, 7z, cab, tar, cbz, cbr, epub, pdf, rar5, lzh（一部は 7z.dll が必要）
- 画像：bmp, gif, jpeg, png, apng, wdp/hdp/jxr, exif, tiff, ico, emf, wmf, dds, tga, psd, jp2, webp（jp2/webp は ffmpeg が必要）
- サムネイルのみ：テキスト（txt/ini/html）、音声（59 種）、動画（ffmpeg が必要）

---

## 2. 技術選定

| 領域 | 採用 | 根拠 / 備考 |
|---|---|---|
| ランタイム | .NET 10（LTS、サポート期限は 2028 年 11 月） | ユーザー指定 |
| UI | Avalonia 11 系の最新安定版（12 系が安定版になっていればそちら） | Windows / macOS 対応。描画基盤が Skia で、独自描画の自由度が高い。**採用バージョンはフェーズ 0 で確定（要確認）** |
| MVVM | CommunityToolkit.Mvvm | ソースジェネレーター方式でリフレクションを使わない。AOT/トリミングと相性が良い |
| 画像デコード | SkiaSharp（Avalonia が依存）＋ Magick.NET（PSD/DDS/TGA/JP2/JXR/TIFF 等） | WPF（`System.Windows.Media`）依存を排除。Magick.NET のネイティブ部の macOS arm64 対応は **要確認** |
| 書庫 | SharpCompress（NuGet）＋ 7-Zip ネイティブ（`7z.dll` / macOS は `7zz` またはライブラリ） | SharpCompress は LZH 非対応。LZH と一部 RAR5 は 7-Zip 側に委譲する。macOS での 7-Zip ライブラリ呼び出し方式は **要確認** |
| PDF | PDFium バインディング（例：PDFtoImage / Docnet.Core） | iTextSharp（AGPL、旧版同梱）を置換。現行の `RiosFastPdfImageDecoder`（画像埋め込み PDF の高速抽出）はアルゴリズムを移植し、PDFium をフォールバックにする |
| 音声タグ | TagLibSharp（NuGet） | 同梱 TagLib の置換 |
| 動画 / jp2 / webp | ffmpeg（外部プロセス） | 現行と同じ方式。macOS でも同様に動作する |
| テキスト文字コード | `System.Text.Encoding.CodePages` | Shift_JIS 等 |
| 多重起動 IPC | 名前付きパイプ（`System.IO.Pipes`） | Remoting の置換。macOS では Unix ドメインソケットで動作する |
| 設定 | System.Text.Json（ソースジェネレーター） | |
| テスト | xUnit ＋ Avalonia.Headless | UI ロジックを Linux CI 上でも検証可能にする |
| 配布 | Windows：zip（ポータブル）/ macOS：`.app` ＋ dmg | macOS の署名・公証には Apple Developer Program（有料）が必要。未署名配布時は Gatekeeper の手動許可が必要 |

---

## 3. アーキテクチャ

```
src/
  ZipPla.Core/              (net10.0)  ドメイン：ファイル項目、zpi メタデータ、検索、並べ替え、
                                       スマート/仮想フォルダ、設定モデル、旧 config.xml インポート
  ZipPla.Media/             (net10.0)  書庫抽象（IArchiveReader）、画像デコード、PDF、
                                       サムネイル生成（自動トリミング解析）、サムネイルキャッシュ
  ZipPla.Platform/          (net10.0)  OS 抽象インターフェース
  ZipPla.Platform.Windows/  (net10.0-windows)  ごみ箱、シェルメニュー、関連付け、Susie、7z.dll
  ZipPla.Platform.MacOS/    (net10.0-macos または P/Invoke) ごみ箱（NSFileManager）、Finder 連携、7zz
  ZipPla.App/               (net10.0)  Avalonia UI：カタログ画面、ビューア画面、設定画面
tests/
  ZipPla.Core.Tests/ ZipPla.Media.Tests/ ZipPla.App.Tests/（Headless）
source/                     現行実装（参照用、ビルド対象外）
```

### 3.1 OS 抽象化（`ZipPla.Platform`）

| インターフェース | Windows | macOS |
|---|---|---|
| `IRecycleBin` | `SHFileOperation` / `IFileOperation` | `NSFileManager.trashItem` |
| `IShellIntegration`（コンテキストメニュー、エクスプローラー/Finder で表示） | COM `IContextMenu` | `NSWorkspace`（コンテキストメニューは自前メニューで代替） |
| `IFileAssociation` | レジストリ（現行は非使用のため任意） | `Info.plist` の `CFBundleDocumentTypes`（ビルド時に定義） |
| `ISingleInstance` | 名前付きパイプ（共通実装） | 同左 ＋ `open` イベント（Apple Event）でのファイル受け取り |
| `IPluginDecoder`（Susie） | 対応（.spi は 32bit DLL のため 32bit プロセスが必要。x64 での .sph の扱いは現行 `Susie/SusiePlugin.cs` を要確認） | **非対応** |
| `ISevenZipNative` | `7z.dll` | `7zz` / `lib7z.dylib`（**要確認**） |

### 3.2 UI 方針

- `CatalogForm` / `ViewerForm` のような巨大クラスは作らない。画面ごとに View ＋ ViewModel に分け、ViewModel は UI 非依存にしてテストする。
- サムネイル一覧は仮想化パネル（表示範囲のみ生成）。サムネイル読み込みは「表示中アイテムのみ・単一ワーカー」とする（本リポジトリでの改造内容 `8ea4928`、`07955f5` の方針を継承）。
- キーボードショートカット・マウスジェスチャーは、コマンド ID とバインディングを分離したコマンドテーブル方式にする。macOS では Ctrl を Cmd に読み替える既定値を持つ。
- タッチ操作は Avalonia のジェスチャー認識器で再実装する（WinTouch / TouchLibrary は廃止）。
- 多言語対応（現行 `Message.cs` の日英）は resx ＋ `IStringLocalizer` 相当で移行する。

---

## 4. 機能の扱い

| 機能 | 扱い | 備考 |
|---|---|---|
| カタログ（一覧・サムネイル・詳細表示） | 再実装 | |
| レート・タグ（ファイル名埋め込み） | 再実装（**完全互換**） | |
| 検索・並べ替え・フィルター | 再実装 | |
| スマートフォルダ / 仮想フォルダ（.sor） | 再実装 | |
| 内蔵ビューア（見開き、拡大縮小、トーンカーブ、フィルター） | 再実装 | `ToneCurves.cs`、`ViewerFormImageFilter.cs` のアルゴリズムを移植する |
| アニメーション GIF / APNG | 再実装 | |
| 自動トリミングサムネイル | 移植 | `BitmapAnalyzer.cs`、`GPSizeThumbnail.cs` の解析ロジックを移植する。`System.Drawing` を SkiaSharp に置き換える |
| 外部プログラム呼び出し | 再実装 | macOS では `open -a` 方式にも対応する |
| 動画・音声・テキストのサムネイル | 再実装 | HTML のサムネイルはテキスト抽出による簡易表示に縮退（HtmlRenderer 廃止）。完全再現が必要なら別途検討 |
| Explorer ツリー | 置換 | クロスプラットフォームの自前フォルダツリーにする |
| Susie プラグイン | Windows 限定 | |
| クリップボード監視ビューア | Windows 先行 | macOS はポーリング方式で対応可否を **要確認** |
| アップデートチェック | 廃止 | 配布元サイトがリンク切れのため |
| Ngen 管理 | 廃止 | ReadyToRun で代替する |
| ショートカット作成（.lnk） | Windows 限定 | macOS はエイリアス作成で代替するか、フェーズ 6 で判断する |

---

## 5. フェーズ計画

| # | フェーズ | 成果物 | 完了条件 | 実施環境 |
|---|---|---|---|---|
| 0 | 基盤 | ソリューション雛形、Directory.Build.props、GitHub Actions（windows-latest / macos-latest / ubuntu でビルド＋テスト） | 空の Avalonia アプリが 3 OS の CI でビルドできる | このコンテナ＋CI |
| 1 | コア | zpi メタデータ読み書き、検索、並べ替え、仮想フォルダ、旧 config.xml インポート | 現行実装と同じ入出力になることをテストで確認（現行の正規表現・ソート比較を基にテストケース化） | このコンテナ |
| 2 | メディア | 書庫読み込み、画像デコード、PDF、サムネイル生成＋キャッシュ | 対応形式ごとのサンプルファイルでデコードテストが通る | このコンテナ＋CI（macOS ネイティブ依存の確認） |
| 3 | カタログ UI | 一覧・サムネイル・レート/タグ編集・検索 | 1 万ファイルのフォルダでスクロールが破綻せず、メモリ使用量が増え続けない | Windows / macOS 実機 |
| 4 | ビューア UI | 画像・書庫の閲覧、見開き、拡大縮小、アニメーション | 現行の主要操作を再現できる | 実機 |
| 5 | 設定・操作系 | 設定画面、ショートカット、マウスジェスチャー、多言語 | 旧 config.xml の主要設定が反映される | 実機 |
| 6 | OS 統合 | ごみ箱、シェル連携、Susie（Win）、多重起動、ファイルを開く連携 | 各 OS で動作する | 実機 |
| 7 | 配布 | Windows zip、macOS .app/dmg（arm64 / x64） | CI で成果物が生成される | CI（署名・公証は **要確認**） |

工数見積もりは、フェーズ 1 完了時点の実測値から算出する（現時点で根拠のある数値は出せない）。

---

## 6. リスク

| リスク | 影響 | 対策 |
|---|---|---|
| 現行の暗黙仕様（巨大クラス内の分岐）の取りこぼし | 機能の退行 | フェーズごとに現行コードの該当箇所を特定し、テストケース化する |
| ネイティブ依存（Magick.NET、PDFium、7-Zip）の macOS arm64 対応 | 一部形式が非対応になる | フェーズ 2 の最初に、3 OS の CI で読み込みを試すスパイクを行う |
| UI の実機確認がこのクラウド環境ではできない | UI 不具合の検出が遅れる | ViewModel を Headless テストで検証し、実機確認はユーザー側で行う |
| AGPL 継承 | 再配布時にソース公開義務がある | LICENSE を継承する。採用する NuGet のライセンス互換性を確認する |
| 現行の Susie / シェル統合に依存しているユーザー | macOS で機能差が生じる | 機能差を README に明記する |

---

## 7. 決定事項 / 未決事項

**決定済み**
- 全面再設計、.NET 10、Avalonia、Windows ＋ macOS 対応

**要確認（ユーザー判断）**
1. Linux も正式対応に含めるか（Avalonia なので追加コストは比較的小さい）
2. macOS の署名・公証を行うか（Apple Developer Program 加入の有無）
3. 設定の保存先：OS 標準の場所（推奨）か、ポータブル運用の維持か
4. HTML サムネイルの縮退（テキスト表示）を許容するか
5. 新コードの配置：本リポジトリの `src/` に置くか（推奨）、別リポジトリにするか
