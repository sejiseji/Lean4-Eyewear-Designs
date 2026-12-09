# ヒンジの仕様と検査

雪版と雲版は同じヒンジを使用します。テンプルは内側に折りたため、通常位置から外側に約10°開けます。伸縮は開閉とは別の調整です。可動側の外装は、回転軸や固定金具と干渉しないように間隔を確保しています。

## Blenderで検査する

モデルを生成した後、リポジトリ直下で実行します。以下は雪版の例です。雲版でも同じ検査が使えます。

```sh
blender -b --disable-autoexec ./ICE_CRYSTAL_Snow.blend --python-exit-code 1 --python tests/check_hinges_inward.py
blender -b --disable-autoexec ./ICE_CRYSTAL_Snow.blend --python-exit-code 1 --python tests/check_hinges_outward.py
blender -b --disable-autoexec ./ICE_CRYSTAL_Snow.blend --python-exit-code 1 --python tests/verify_hinge_geometry.py
```

検査の対象は3Dモデルの動きと干渉です。製造時の強度・耐久性や、VRChatの実機動作は対象外です。
