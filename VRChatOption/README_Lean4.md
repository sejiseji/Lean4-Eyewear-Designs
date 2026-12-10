# ICE CRYSTAL: Lean 4 → Blender → Unity
対象は同梱のICE CRYSTAL設計です。任意のLeanプログラムやBlenderモデルを取り込む汎用ツールではありません。ネットへの公開やVRChatへのアップロードは行いません。

## 短いコマンドで生成

このフォルダを開き、Python 3.9以上、Lean 4.19.0、Blender 4.3.2を用意します。
`lean` と `blender` がPATHにあれば、設定ファイルなしで実行できます。

```powershell
python make_eyewear.py cat
```

- 使える柄: `snow` / `cloud` / `cat` / `shiba` / `shima-enaga`。
- 出力はこのフォルダの `out-cat/`。同名の出力があれば `out-cat-2/` のように別フォルダを選びます。
- 実行ファイルがPATHにない場合は、`eyewear.example.json` を `eyewear.local.json` にコピーして、各実行ファイルの場所を指定します。Windowsでは `C:/Program Files/…/blender.exe` のようにスラッシュで書けます。この設定ファイルはGitの対象外です。
- **UnityのPrefabまで生成する場合**は、先に付属のAssetsを検証用プロジェクトへ取り込み、Unityを閉じます。設定の `unity` にUnity 2022.3の実行ファイル、`project` にプロジェクトフォルダを指定すれば、同じコマンドでPrefabまで生成します。一時的にUnityを飛ばすには `python make_eyewear.py cat --fbx-only`。
- macOSなどで `python` が見つからない場合は `python3` を使います。毎回の引数で指定する方法も引き続き使えます。

## 詳細設定

- `--design` は snow / cloud / cat / shiba / shima-enaga。設計ファイルは `design/common` と `design/variants` です。別コピーを使う場合は `--source` にそのフォルダを指定します。
- Unityの設定がなければ、Leanで検査した設計から `.blend` と可動付き `.fbx` を書き出します。
- 着脱設定も継承したい場合は、ベースセットの後、Modular Avatar入りのプロジェクトで着脱用unitypackageをインポートし、設定の `template` に `Assets/ICECrystal/ModularAvatar/ICE_CRYSTAL_Ready_MA.prefab` を指定します（引数の `--template` からも指定可）。調整済みのPrefabをテンプレートにしても構いません。
- Unityの生成先は `Assets/ICECrystalGenerated` の新しいサブフォルダです。同名でも既存PrefabやFBXは上書きしません。モデルの割当・部品の不足や軸・寸法異常はエラーとして止めます。
- 変換倍率はUnity上で幅145 mmだった正本を基に固定しています。設計上の幅変更は毎回145 mmに引き伸ばさず、その比率で出力されます。アバターの鼻や耳への最終フィットは別途確認が必要です。
- Blender側のノードシェーダーをUnityへそのまま移植する機能はありません。Unityではテンプレートの材質を引き継ぎます。

## 検証結果
雪と猫について、Lean 4.19.0で設計を検査し、元の .blend なしでBlender 4.3.2から別々のFBXを生成しました。生成時の横幅は雪145.00 mm、猫145.07 mm。生成された同じFBXをMacのUnity 2022.3.22f1へ自動取り込みし、異なるレリーフ形状、初期配色、左右の伸縮、着脱切り替えへの参照が残ることを確認しています。Windowsでの一括実行とVRChat実機は未検証です。Lean/Blender/Unity本体は同梱していません。
