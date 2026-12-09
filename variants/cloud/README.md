# ICE CRYSTAL / CLOUD

共通フレームの左右に雲のレリーフを付けたデザインです。このフォルダの設計ファイルは [relief.json](relief.json) だけ。生成器・寸法・取付位置・材質・ノードは [共通部分](../../common/) にあります。

リポジトリ直下から：

```sh
python3 build.py --design cloud --output ./ICE_CRYSTAL_Cloud.blend --verify
```

## Blenderで撮影した資料

- [部品生成のGeometry Nodes](media/ICE_CRYSTAL_Cloud_GeometryNodes.png)
- [リム＋接合部のGeometry Nodes](media/ICE_CRYSTAL_Cloud_FrameAssembly.png)
- [レンズ反射のシェーダー](media/ICE_CRYSTAL_Cloud_LensShader.png)
- [雪版と雲版の可動比較動画](../../docs/ICE_CRYSTAL_Snow_and_Cloud.mp4)

[ヒンジ調整の比較](../../docs/hinge.md)
