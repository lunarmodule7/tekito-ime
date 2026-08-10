<p align="center">
  <img src="assets/tekito-ime-wordmark.svg" alt="Tekito IME" width="420">
</p>

<p align="center">
NoSpace のコンセプトを踏襲した、AI(Claude / OpenAI)を使う日本語入力支援ツール。<br>
テキトーに(緩く)打ったローマ字を、AIが自然な日本語(漢字仮名交じり文)に変換する。
</p>

<p align="center">
  <a href="LICENSE">MIT License</a>
</p>

## 構成

```
src/AiIme/
  App.xaml(.cs)          トレイ常駐ホスト、ホットキー登録・再登録、パネル表示位置解決
  Hotkeys/                RegisterHotKey ラッパー、ホットキー文字列パース
  Overlay/                オーバーレイ入力パネル(状態: 入力→変換中→結果→再指示)、
                          ローマ字ライブプレビュー、全角/半角ポスト処理
  Caret/                  UI Automationによるキャレット位置取得(カーソル座標へフォールバック)
  Ai/                     プロバイダ非依存の共通層: IAiClient、ChatMessage、AiProvider、
                          AiModelCatalog(選択可能モデル一覧)、PromptBuilder
  Claude/                 Claude APIストリーミングクライアント(IAiClient実装、SSE)
  OpenAi/                 OpenAI Chat Completions ストリーミングクライアント(IAiClient実装、SSE)
  Settings/               設定モデル・永続化(JSON)・タブ付き設定ウィンドウ・自動起動登録
  Storage/                ユーザー辞書・学習履歴用ローカルSQLite(スキーマ管理)
  Dictionary/              ユーザー辞書CRUD
  Learning/                 学習履歴の記録・取得・クリア、few-shot候補選定(単語Jaccard類似度)
  Security/               APIキーをプロバイダ別にWindows資格情報マネージャーへ保存
  TextInjection/           クリップボード退避・貼り付け・復元
  Usage/                   月次トークン数・概算コストの記録(プロバイダ横断で集計)
  Tray/                    通知領域アイコン(設定を開く/終了、警告バルーン通知)
  Native/                  P/Invoke 宣言
installer/
  AiIme.iss                Inno Setup インストーラースクリプト
```

## 主な機能

### 変換・入力体験

- **オーバーレイ入力パネル**: 呼び出しキー(既定 Ctrl+Shift+Space)でカーソル付近に表示。
  入力中/変換結果/追加指示の3状態でBox本体の背景・枠線とステータス文字色を変え(青系/
  緑系/琥珀系)、テキストを読まなくても今どの画面かひと目で分かる(`OverlayWindow.xaml.cs`
  `ApplyContrastTheme`)。
- **ローマ字ライブプレビュー**: AIを呼ばずローカル完結でローマ字→ひらがなの下書きを
  即時表示(`Overlay/RomajiConverter.cs`)。母音省略・誤字等でローカルでは読みを特定できない
  区間は薄いグレーで表示し、「ここはAIに委ねる部分」であることを視覚的に伝える。
- **ストリーミング表示**: SSEストリームを解析し、変換結果をトークン到着ごとにパネルへ
  逐次表示。Escでのキャンセルは`CancellationTokenSource`でHTTPリクエスト自体を中断する。
- **確定後の編集・再指示**: 変換結果はその場で編集可能。Tabキーで「もっとカジュアルに」
  のような追加指示を出して再変換できる。
- **Escキーの二段階動作**: ローマ字入力欄で何か入力済みの状態でEscを押すと入力のクリアのみ
  行い、空の状態でEscを押すとパネルが閉じる。
- **IMEの強制OFFと復元**: ローマ字をAIへ直接渡すコンセプト上、入力欄は
  `InputMethod.IsInputMethodEnabled="False"`でIMEを強制OFF・トグル不可にしている。
  パネルを閉じたときに貼り付け先アプリのIME状態(ON/OFF)が変わってしまわないよう、
  パネル表示直前の状態を保存し閉じる際に復元する。
- **キャレット追従表示**: UI Automationでフォーカス中要素のキャレット位置を取得し、
  取得できない場合はカーソル座標にフォールバック。設定で「画面中央」表示にも切替可能。

### AIプロバイダ

設定ウィンドウの「API・AI」タブでプロバイダを切り替えられる(`Ai/AiModelCatalog.cs`)。
APIキーはプロバイダごとに別々に保存されるため、両方登録しておいていつでも切替可能。

| プロバイダ | モデル | 用途の目安 |
|---|---|---|
| Claude (Anthropic) | `claude-sonnet-5` | 既定・バランス |
| Claude (Anthropic) | `claude-haiku-4-5` | 高速・低コスト |
| Claude (Anthropic) | `claude-opus-5` | 最高精度 |
| OpenAI | `gpt-5.6-terra` | 既定・バランス |
| OpenAI | `gpt-5.6-luna` | 高速・低コスト |
| OpenAI | `gpt-5.6-sol` | 最高精度 |

価格は`Usage/PricingTable.cs`に反映済み。モデル追加時はここと`AiModelCatalog.cs`の
両方を更新する必要がある。

### 辞書・学習

- **ユーザー辞書**: 人名・固有名詞などの読み(ローマ字)・表記のCRUD。SQLite保存、
  変換プロンプトへ自動注入。
- **学習履歴とfew-shot最適化**: 変換確定時に入力と最終確定文字列のペアを記録し、
  次回以降、現在の入力と単語単位で類似する例(最大3件、Jaccard類似度0.2以上)を
  システムプロンプトに参考例として注入する(`Learning/FewShotSelector.cs`)。
- **修正例の優先保持**: AIの一次変換結果とユーザーが最終確定した文字列が異なる場合を
  「修正あり」として、修正なし(200件)より多く(800件)優先的に長期保持する
  (`Learning/LearningHistoryStore.cs`)。ただし全角/半角の違いは次項のポスト処理が
  常に強制するため、幅だけの差は比較前に正規化し「修正あり」扱いにしない。

### 表記スタイル・全角半角

- 句読点スタイル・かぎ括弧/中点スタイル・スペース幅・文体プリセット・自動英数変換を
  プロンプトへ反映。
- **全角/半角のポスト処理化**: プロンプトでAIに指示するだけでは幅ルールが確実に守られない
  ため、`Overlay/WidthConverter.cs`で変換結果に対し決定的に補正する。カタカナ・
  アルファベット・数字・かっこ・引用符・区切り記号・その他記号を独立して全角/半角/学習
  (固定せずAI・学習履歴の判断に委ねる)から選べる(Google日本語入力の「全角・半角」相当)。

### 設定・システム統合

- 設定ウィンドウはタブ化(一般/API・AI/辞書/入力補助/プライバシー・その他)。
  OK/キャンセル方式(「初期値に戻す」を押してもUI表示のみ既定値になり、実際に確定・
  保存されるのはOK押下時のみ。キャンセルすれば変更前の状態を維持する)。
- ホットキーは一般タブで再設定可能(保存時に自動再登録。競合時はトレイ通知でユーザーに
  知らせ、アプリを落とさない)。
- トレイアイコンのダブルクリックで設定画面を開ける(右クリックは従来通り
  コンテキストメニュー)。
- Windows起動時の自動起動(レジストリRunキー、管理者権限不要)。

### アクセシビリティ

オーバーレイ各コントロールへ`AutomationProperties.Name`/`HelpText`を付与、状態表示
(`StatusText`)は`LiveSetting="Assertive"`でスクリーンリーダーへ即時通知。Windowsの
ハイコントラストモード時はOS標準の`SystemColors`へ自動切替する。

### セキュリティ・プライバシー

- APIキーはプロバイダ別にWindows資格情報マネージャー(DPAPIバック)へ保存。平文の
  settings.jsonには一切書き出さない。
- 変換対象のテキストは設定で選んだAIプロバイダへ送信される。学習履歴はこの端末内にのみ
  保存され、外部へは送信されない。テレメトリは収集していない。

## ビルド・実行

```powershell
dotnet build AiIme.sln
dotnet run --project src/AiIme/AiIme.csproj
```

初回起動後、トレイアイコンから「設定を開く」→ APIキーを登録してください
(Claude: https://console.anthropic.com/ 、OpenAI: https://platform.openai.com/ )。
既定ホットキーは **Ctrl+Shift+Space**。

## インストーラーのビルド

```powershell
dotnet publish src/AiIme/AiIme.csproj -c Release -r win-x64 --self-contained `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
# Inno Setup Compiler (https://jrsoftware.org/isinfo.php) が必要
ISCC.exe installer\AiIme.iss
```

`installer\Output\TekitoIME-Setup.exe` が生成される。管理者権限不要(`%LocalAppData%`への
ユーザー単位インストール)。コード署名は未対応。

## 診断ログ

`%LocalAppData%\TekitoIME\paste-debug.log`に貼り付け処理の各ステップ、
`overlay-debug.log`にパネルの表示・フォーカス取得・非表示処理の各ステップが記録される。
どちらも診断用に残してあるが、不要であれば削除して構わない。ユーザーの入力内容や変換結果は
記録しておらず、ウィンドウハンドルやフォーカス状態などの内部情報のみを記録している。

## 既知の注意点

- **既定ホットキー**: Win+Space はWindows自体が入力言語切替に予約しておりほぼ確実に
  競合する。Ctrl+Alt+Space も環境によっては他ソフト(リモートデスクトップ/VMクライアント等)
  が使用している。Ctrl+Shift+Space を既定にしている。一般タブから再設定可能。
- **既定キーも競合した場合**: アプリは例外で落とさず、トレイの警告バルーンで通知するのみに
  留めている(`App.xaml.cs` `ApplyHotkeyFromSettings`)。
- **App : Application の名前衝突**: `UseWPF` と `UseWindowsForms` を同一プロジェクトで
  有効化しているため(トレイアイコンに WinForms の `NotifyIcon` を使うため)、
  `Application`・`Clipboard`・`KeyEventArgs`・`ComboBox` など WPF/WinForms 両方に存在する
  型は完全修飾名(`System.Windows.Application` 等)で参照する必要がある。
- **キャレット位置の座標系**: UI Automationは物理ピクセル座標を返すため、高DPI・複数モニタ
  構成では厳密には WPF の DIP 座標とズレる場合がある(既知の制約)。
- **配布サイズ**: 自己完結型シングルファイル発行時、出力 exe は約150MB(ランタイム同梱のため)。
- **未対応**: 確定/取消/再指示キー自体の個別カスタマイズ(現状 Enter/Esc/Tab固定)、
  複数モニタ・高DPI環境でのキャレット座標系の厳密な補正、コード署名。
