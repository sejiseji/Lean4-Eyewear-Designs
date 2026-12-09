# レリーフを追加する

1. `variants/cloud/relief.json` を新しい `variants/<id>/relief.json` にコピーする。 `<id>` は半角小文字・数字・ハイフン（40文字以内、先頭は英数字）。ファイルの `id` も同じ値にする。
2. `left` と `right` の形状を編集する。 `points` は共通の座面中心からのXYZオフセット。 `faces` と `sharp_edges` は0始まりの頂点番号、`smooth_faces` は面ごとの真偽値。任意の `uv` は面の角ごとの座標。
3. `python3 build.py --design <id> --output ./new.blend` 。同梱の `--verify` は雪・雲の現在の設計用。新作は生成後、着座と可動範囲を自分で確かめる。

レリーフの取付中心と材質は `common/assembly.json` の `relief_mounts` にあり、両デザインが共有する。共通側の材質や位置を変えるとすべてのデザインに反映される。左右の外向き法線を保つため、片側の形状を鏡映する場合は面の頂点順も反転する。

設計の単位はBlenderシーン単位。装飾の形状や仕上げを変えても、生成器やヒンジのデータをコピーする必要はない。
