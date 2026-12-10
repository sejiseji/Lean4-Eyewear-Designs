# Lean4 Eyewear Designs

ICE CRYSTALは、設計データからBlender上に再生成できるメガネの3Dモデルです。雪の結晶と雲の2種類があり、同じフレームに異なるレリーフを組み合わせます。ツルは折りたたみ、外開き、伸縮ができ、レンズの反射も切り替えられます。

[雪版・雲版のデモ動画（15秒）](docs/ICE_CRYSTAL_Snow_and_Cloud.mp4)

## モデルを生成する

Python 3.9以降、Lean 4.19.0、Blender 4.3.2を用意し、リポジトリ直下で実行します。

```sh
python3 build.py --design snow --output ICE_CRYSTAL_Snow.blend --verify
python3 build.py --design cloud --output ICE_CRYSTAL_Cloud.blend --verify
```

Leanが共通データとレリーフを合成・検査し、Blenderがモデルを組み立てます。元の `.blend` やAIへの指示は要りません。 `--verify` は同梱の雪版・雲版を、基準データに照らして確認するオプションです。既存の出力ファイルは上書きしません。

MacでBlenderがPATHにない場合は、コマンドに `--blender /Applications/Blender.app/Contents/MacOS/Blender` を追加してください。

## 設計ファイル

| 場所 | 内容 |
|---|---|
| [common/](common/) | フレーム、ヒンジ、レンズ、レリーフの取付位置と材質。Blenderのノード定義とLeanの検査もここにあります。 |
| [雪の結晶](variants/snow/relief.json)・[雲](variants/cloud/relief.json) | 左右のレリーフの形状。フレームや可動部のデータは含みません。 |
| [tests/](tests/) | 形状、材質、開閉・伸縮、入力データの検査。 |

[レリーフの追加方法](docs/reliefs.md) · [ヒンジの仕様と検査](docs/hinge.md) · [Blenderのノード構成](variants/cloud/)

## Unity・VRChatで使う

[VRChatOption](VRChatOption/) に、Unity用Prefabと配色・装着調整・レリーフ切替を用意しています。Modular Avatarでの着脱と、Lean 4からUnityへの自動取り込みも選べます。
