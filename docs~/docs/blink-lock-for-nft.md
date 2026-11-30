# C03_Blink Lock For NFT

アバタールート（VRC Avatar Descriptor のある GameObject）に 1 つだけ付けるコンポーネントです。設定ウィンドウで有効にする必要はありません。

VRChat のアイトラッキングまたはフェイストラッキングが有効な間（`UserEyeTracking` または `UserFaceTracking`）、FX の自動まばたきアニメーションがトラッキングと競合して動くのをアップロード時に止めます。両方オフになると通常のまばたきに戻ります。

必要なもの: **NDMF 1.14.0 以降（2.x は未対応）、VRChat SDK - Base 3.5.0 以降**。パラメーターは VRChat 2026.4.1 以降で動作し、未対応のクライアントでは導入前と変わらずまばたきします。

## 使い方

1. アバタールートを選び、Add Component の「Poyo's Avatar Toolbox > PAT Blink Lock For NFT」を追加します。
2. 「まばたきブレンドシェイプ」欄で、Descriptor から検出されたブレンドシェイプ名を確認します。
3. そのままアップロードするか、Play Mode と Gesture Manager で `UserEyeTracking` や `UserFaceTracking` を切り替えて動きを確かめます。

自動検出では FX でまばたきアニメーションを繰り返すレイヤーをすべて対象にします。FaceEmo のまばたき置換が有効なときに作られる `BLINK` レイヤーも対象です。

## 設定

| 項目 | 内容 |
|---|---|
| 追加する名前 | 自動検出の対象に加えたいまばたきブレンドシェイプ名（完全一致）。Descriptor のまばたき設定と、名前に `blink` を含むブレンドシェイプは自動で対象になります |
| 自分で指定する | 自動検出を使わず、止める FX レイヤーを名前で直接指定します |
| レイヤー名 | 「自分で指定する」が有効なときに止める FX レイヤー名（完全一致） |

## 制限と注意

- VRC Avatar Descriptor の設定（Eyelids = Blendshapes で Blink を指定）で動く VRChat 標準のまばたきは止められません。FaceEmo のまばたき置換を有効にするか、Descriptor の Eyelids を Face Tracking に設定してください。
- トラッキングに合わせてまぶたを動かす機能はありません。止めている間のまぶたは、ほかのレイヤーやフェイストラッキング設定に委ねます。
- 元のアニメーションや Controller は書き換えません。コンポーネント自身もアップロード時に消えます。
- Gesture Manager では `UserEyeTracking` と `UserFaceTracking` を Bool パラメーターとして手動で切り替えて確認できます。

## よくある症状

| 症状 | 対処 |
|---|---|
| 「VRChat 標準のまばたきが使われています」と出る | Descriptor の Eyelids が Blendshapes になっています。FaceEmo のまばたき置換を有効にするか、Descriptor の Eyelids を Face Tracking に設定してください |
| 「まばたきレイヤーが見つかりません」と出る | まばたきに使うブレンドシェイプ名を「追加する名前」に入れるか、「自分で指定する」で対象の FX レイヤー名を指定してください |
| 「レイヤーが見つかりません」と出る | 「レイヤー名」に入れた名前が FX のレイヤー名と完全一致しているか確かめてください |
| 「2 つ以上あります」と出る | アバター全体で PAT Blink Lock For NFT を 1 つにしてください |
