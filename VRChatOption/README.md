# VRChatOption | ICE CRYSTAL
基本セットはUnity 2022.3 Built-in用です。このフォルダの `Assets/ICECrystal` と `Assets/ICECrystal.meta` をUnityプロジェクトの `Assets/` へコピーし、`ICECrystal/Ready/ICE_CRYSTAL_Ready.prefab` をHierarchyに置きます。メガネを置いて使うだけならLeanやBlenderは不要です。前の版と同名のアセットがあるため、最初は検証用のプロジェクトでお試しください。

- [新しい柄のモデルを生成する（Lean 4 → Blender → Unity）](README_Lean4.md)
- [Prefabのレリーフを切り替える（雪・雲・黒猫・柴犬・シマエナガ）](README_Reliefs.md)

## 装着調整
アバターに使うときは既存のHeadボーンの下に、メガネを置くための空オブジェクトを作って位置を合わせ、その子にPrefabを置きます。Prefabの原点はブリッジ中央、標準の幅は145 mmです。実際の鼻・耳への当たり方はアバターごとに確認します。

［Tools → ICE CRYSTAL → ツル調整］で、Hierarchyに置いた設定済みPrefabを指定します。
- 全体の上下傾き（X軸・現在値から±30°）と、全体サイズ（現在値から各軸同じ差分で±0.1）はライブでプレビューできます。［装着調整を確定］で見た目を保持し、スライダーだけ0へ戻ります。［プレビューを取り消す］は変更前に戻します。確定してからシーンやPrefabを保存してください。
- 左右の耳当ての前後位置は、左右別々に0〜100%で設定し［選択モデルに反映］。外開き・折りたたみも従来どおりです。
- 配色は［配色］。［モデル換装］は同じ出力規約のFBXを対象に、配色、左右の伸縮・ヒンジ、ModelSlotの取付姿勢とサイズを引き継いだ別名Prefabを作成します。元は上書きしません。

## VRChatで着脱
VRChat SDK – Avatars と Modular Avatar が入ったプロジェクトで、上記のPrefabをアバターの Head 配下に置き、Hierarchyで選択して［Tools → ICE CRYSTAL → VRChatの着脱メニューを追加］を実行します。ここでアバターと関連付けるため、Project上のPrefab単体を選択するのではありません。初期状態は装着、VRChatのExpressionsメニューで［メガネを外す］をオンにすると非表示、オフに戻すと再装着します。この切り替えはアバターを読み込み直すと装着状態に戻る設定です。手持ち演出は含めません。

着脱は安定した `ModelSlot` を切り替えます。設定済みPrefabを入れ替える際は、着脱メニュー付きPrefabを設定元とするか、新しいPrefabに上の操作で着脱メニューを追加してください。インストール先のアバターに同名の着脱メニューを重複で入れないでください。

Modular AvatarがないUnityプロジェクトでも配色・装着・モデル換装は利用できます。VRChatクライアントやQuestでの表示は未確認です。

着脱設定を付けたPrefabも同梱しています。基本セットを取り込んでから、Modular Avatar入りのプロジェクトで「ICE_CRYSTAL_Toggle_Menu.unitypackage」をインポートし、`Assets/ICECrystal/ModularAvatar/ICE_CRYSTAL_Ready_MA.prefab` を使用できます。この場合はメニュー追加コマンドは不要です。この追加機能はアバターのアップロードを行いません。

検証：MacのUnity 2022.3.22f1で装着調整と換装を確認し、同バージョンのIntel版Unity＋Modular Avatar 1.11.1＋VRChat SDK 3.7.5のテスト用アバターで、着脱のExpressions項目、初期装着、表示／非表示の両アニメーションが生成されることを確認しました。
