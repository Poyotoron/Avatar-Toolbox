# 09_NFT Setting Helper

VRChat の Native Face Tracking、Eye Look、LipSync の設定を 1 つのウィンドウでまとめて確認し、編集・プレビュー・バックアップするためのツールです。

必要なもの: **VRChat SDK - Avatars 3.10.6 以降、VRChat SDK - Base 3.5.0 以降、NDMF 1.14.0 以降（2.x は未対応）**。

## 使い方

1. [設定ウィンドウ](settings.md)で「09_NFT Setting Helper」にチェックを入れて「適用」を押し、「開く」でウィンドウを開きます。
2. 対象アバター（`VRC Avatar Descriptor` を持つ GameObject）を選びます。
3. 「概要」タブで基本設定、診断結果、顔メッシュ、`C03_Blink Lock For NFT` の導入状態を整えます。
4. 「Tracking Keys」タブと「Viseme」タブで候補の提案と Scene ビューのプレビューを確かめ、「チェック項目を適用」で反映します。
5. 必要に応じて「Parameter Behaviors」タブで式の追加・編集を行い、「バックアップ」タブで現在の設定を保存します。

ウィンドウを開いたり候補を計算したりしただけでは、アバターの設定は変わりません。各タブの適用ボタンを押したときに変更します。

## 概要タブ

### 基本設定と診断

`enableFaceTracking`、`useAllTrackingKeys`、`enableEyeLook`、`eyeGazeMode`、`eyelidType`、`lipSync`、`visemeDampenMode`、`visemeDampenAmount` をまとめて編集できます。あわせて現在のメッシュ数・セット数・Parameter Behavior 数を表示します。

設定の組み合わせに不整合や割り当て先の不足があると「診断」欄へ表示します。`Eye Gaze Mode` の修正、欠けているメッシュの追加、未装着時の `C03_Blink Lock For NFT` セクションへの移動は、診断欄のボタンから実行できます。

### プリセットと Viseme Dampen 補助

- **フェイストラッキング推奨**: Face Tracking、Eye Look、まばたきの設定、`LipSync`（15 個の Viseme スロットが埋まっているとき）をまとめて設定します。
- **視線とまぶたのみ**: アイトラッキング関連（`enableEyeLook`、`eyelidType`、`eyeGazeMode`）だけを設定します。

どちらのプリセットも、実行前に変更内容の一覧ダイアログを出します。「Viseme Dampen 補助」欄では、`Use All Tracking Keys` と `LipSync` の前提条件を並べ、「前提をそろえる」ボタンで一度に有効化できます。

### 顔メッシュの自動検出

アバター配下のブレンドシェイプ付き `SkinnedMeshRenderer` を走査し、顔用とみられるメッシュの候補を提案します。「メッシュ一覧を反映」を押すと `faceTrackingMeshes` へ書き込みます。

### C03_Blink Lock For NFT との連携

アバター上の `PAT Blink Lock For NFT` の装着状態（未装着・ルートに装着・ルート以外に装着・複数装着）を確認し、未装着なら「追加」ボタンでアバタールートへ追加できます。

まばたき設定を切り替える前に割り当てていたシェイプ名や現在の `eyelidsBlendshapes[0]` 名に `blink` が含まれない場合、`PAT Blink Lock For NFT` への名前追加ボタンを表示します。

## Tracking Keys タブ

「対象セット」のポップアップで編集先のブレンドシェイプセットを選びます（新規セットは「セットを追加」で作れます）。

アバターの顔メッシュを名前の一致と頂点の動きの両面から解析し、各 Tracking Key に合うブレンドシェイプを提案します。

| 表示・機能 | 内容 |
|---|---|
| 候補一覧・検索・フィルタ | 「すべて」「変更あり」「未設定のみ」と部位フィルタ、文字列検索で絞り込めます。手動で「選択」や「×」クリアもできます |
| 既存の割り当てを上書き | オフのときは空欄のスロットだけへ書き込みます（手動選択と「×」クリアはトグルに関わらず反映します） |
| 左右共通候補 | L/R 専用の候補が無く中央で両方動くシェイプがある場合、左右どちらのキーにも倍率 `1.0` で提案し、「左右まとめ（P1）を作る」ボタンを出します |
| 倍率目安と「提案を反映」 | 同じ部位の他シェイプと動きの大きさを比べ、小さすぎる・大きすぎる場合に倍率の目安を出します。現在割り当て済みの名前が提案名と同じときに「提案を反映」を押すと倍率だけ反映します |

## Viseme タブ

上部の切替で 2 つの対象を選べます。

- **セットの Viseme**: 選択中セットの `visemeBlendshapeNames` と倍率を編集します。
- **LipSync の Viseme**: Descriptor 本体の `VisemeBlendShapes` を編集します。

「LipSync からコピー」を押すと、Descriptor 側の `VisemeBlendShapes` に入っている名前を、セット側の空欄スロットへまとめてコピーします。無音スロット（`sil`）は変位がゼロでも名前が完全一致すればそのまま候補に出します。

## Scene ビューでのプレビュー

Tracking Keys タブや Viseme タブの各行にある「▶」を押すと、「プレビュー重み」スライダー（`0`〜`1`）に応じた一時的な表情を Scene ビュー上で確認できます。L/R ペアの行では「左右同時」で両側を同時に動かせます。

- プレビュー中の重み変更は Undo 履歴にも、シーンや Prefab の変更履歴にも残りません。
- 「停止」ボタンのほか、対象やタブの変更、ウィンドウを閉じる操作、スクリプトの再コンパイル、Play Mode への移行、シーンや Prefab の保存、Undo の実行、Unity 終了時に自動で元の値へ戻ります。
- プレビュー中は誤操作を防ぐため、設定の適用や保存などのボタンをすべて無効にします。

## Parameter Behaviors タブ

`faceTrackingParameterBehaviors` の追加・削除・並べ替えと、対象モード（`ForwardToAnimator`、`ApplyBlendSetWeight`、`ApplyToBlendshape`、`LimitBlendshapeMax`、`LimitBlendshapeMin`）やカスタム式の編集ができます。

カスタム式には字句・構文・識別子・命令数上限のチェック結果を出し、エラーは概要タブの「診断」にも出ます。なお、このチェックは編集時の簡易確認です。最終的な確認は `VRC Avatar Descriptor` のインスペクターで行ってください。

### 定番プリセット

| プリセット | 内容 |
|---|---|
| 左右まとめ（P1） | 左右キーを `Max` で 1 つのシェイプへまとめ、同じ Undo 操作で対象セットの左右割り当てを空欄にします |
| まばたきの遊び（P2） | `EyeClosedLeft` / `EyeClosedRight` に遊びを付けたカスタム式でまばたきシェイプを動かします |
| 笑うと目を閉じすぎない（P3） | 笑顔キー（`MouthCornerPullLeft` / `MouthCornerPullRight`）に応じてまばたきの最大値に上限を掛けます |
| 舌出しは口を開けたときだけ（P4） | 口の開き（`JawOpen`）に合わせて `TongueOut` の効き方を制限します |
| Animator へ送る（P5） | 選んだキーの値を `ForwardToAnimator`（出力名 `PAT/NFT/<キー名>`）で Animator へ送ります |

## バックアップと復元

「バックアップ」タブでは、Face Tracking、Eye Look、LipSync の 3 区分ごとに現在の設定をアセット（`NftSettingBackupAsset`）へ保存し、あとから差分を見比べて戻せます。

- 既定の保存先は `Assets/zzz_pytr/Avatar-Toolbox/NftSettingBackups` です（サブフォルダの指定や保存先の変更ができます）。
- まばたき設定の `eyelidsBlendshapes` はシェイプ名も記録し、復元時に現在のメッシュから名前で番号を引き直します。アバター更新でブレンドシェイプの並び順が変わっても同じ形状へ戻せます。
- 保存アセットの型はパッケージ共通部にあるため、09_NFT Setting Helper や VRChat SDK が無い環境でもファイルが破損せず中身を確認できます。

## 制限と注意

- 適用・修正・復元・C03 追加などの変更は、1 回の操作ごとにまとまった Undo（Ctrl+Z）で取り消せます。プレビュー中および Play Mode 中は書き込み操作を行えません。
- 保存したバックアップの `.asset` ファイルを消したいときは、Unity の Project ウィンドウから削除してください。
