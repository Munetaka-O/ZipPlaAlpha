# ZipPla雑改造版

## これはなに？
`https://sites.google.com/site/riostoolbox/zippla`（リンク切れ）で配布されていたZipPlaの雑改造版です。  
オリジナルのreadmeは[readme_original.txt](readme_original.txt)を参照。

## 改造内容
### サムネイル読み込み処理の改善
現在表示しているアイテムのみサムネイルを読み込むようにしました。  
これにより、ファイル数の多いフォルダを開いた場合でもメモリ使用量が増加しなくなります。

### WebP 表示対応
Susie プラグインや ffmpeg が無くても WebP（`.webp`）を表示できるようにしました。  
Windows Imaging Component（WIC）の WebP コーデックを使用するため、「WebP 画像拡張機能」（Windows 10 1809 以降は通常標準搭載。無い場合は Microsoft Store から入手可能）が必要です。  
WIC で読み込めない場合は、従来通り Susie プラグイン（ifwebp.spi 等）→ ffmpeg の順にフォールバックします。  
WIC の WebP コーデックも Susie プラグインも ffmpeg も無い環境では、従来通り `.webp` は対応形式として扱われません。  
拡張子が `.webp` でも中身が JPEG/PNG 等のファイルは、WIC が形式を判別して読み込みます。  
アニメーション WebP は先頭フレームのみ表示されます。

## ビルドに関して
Releaseビルドの場合サムネイルの読み込み失敗時にエラーダイアログが表示されます。  
AutoBuildビルドの場合はエラーダイアログが表示されないため、こちらを利用を推奨します。

## ライセンス
オリジナルのZipPlaと同じく、AGPLでライセンスされています。