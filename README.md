# Tekito IME for Windows (Phase 3 雛形 + マルチプロバイダ対応)

NoSpace のコンセプトを踏襲した、AI(Claude / OpenAI)を使う日本語入力支援ツール。
基本設計は Artifact を参照: `ai-ime-design.html`(会話内で発行済み)。

ライセンス: [MIT](LICENSE)

## 構成

```
src/AiIme/
  App.xaml(.cs)          トレイ常駐ホスト、ホットキー登録・再登録、パネル表示位置解決
  Hotkeys/                RegisterHotKey ラッパー、ホットキー文字列パース
  Overlay/                オーバーレイ入力パネル(状態: 入力→変換中→結果→再指示)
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

## 対応AIプロバイダとモデル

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

OpenAI側は2026年7月リリースのGPT-5.6ファミリー(Sol/Terra/Luna)を採用。旧世代の
`gpt-4o`/`gpt-4o-mini`は現行ラインナップより割高かつ低性能なため、既定の選択肢には含めていない
(必要であれば`AiModelCatalog.cs`に追加可能)。価格は2026-08時点でOpenAI公式料金ページ
(developers.openai.com/api/docs/pricing)で確認した値を`Usage/PricingTable.cs`に反映済み。
モデル追加時はここと`AiModelCatalog.cs`の両方を更新する必要がある。

## ビルド・実行

```powershell
dotnet build AiIme.sln
dotnet run --project src/AiIme/AiIme.csproj
```

初回起動後、トレイアイコンから「設定を開く」→ Claude APIキーを登録してください
(https://console.anthropic.com/ で取得)。既定ホットキーは **Ctrl+Shift+Space**。

## インストーラーのビルド

```powershell
dotnet publish src/AiIme/AiIme.csproj -c Release -r win-x64 --self-contained `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
# Inno Setup Compiler (https://jrsoftware.org/isinfo.php) が必要
ISCC.exe installer\AiIme.iss
```

`installer\Output\TekitoIME-Setup.exe` が生成される。管理者権限不要(`%LocalAppData%`への
ユーザー単位インストール)。コード署名は未対応(基本設計書§8・§10、方針: 保留)。

## Phase 3 で追加した機能

- **ストリーミング表示**: Claude APIのSSEストリームを解析し、変換結果をトークン到着ごとに
  パネルへ逐次表示(`Claude/ClaudeClient.cs` `ConvertStreamingAsync`)。Escでのキャンセルは
  `CancellationTokenSource`でHTTPリクエスト自体を中断する。
- **学習履歴のfew-shot最適化**: 直近の学習履歴から現在の入力と単語単位で類似する例
  (最大3件、Jaccard類似度0.2以上)を選び、システムプロンプトに参考例として注入する
  (`Learning/FewShotSelector.cs`)。無関係な例を混入させないため、類似度が閾値未満なら
  何も注入しない。
- **アクセシビリティ対応**: オーバーレイ各コントロールへ`AutomationProperties.Name`/
  `HelpText`を付与、状態表示(`StatusText`)は`LiveSetting="Assertive"`でスクリーンリーダーへ
  即時通知。Windowsのハイコントラストモード時はOS標準の`SystemColors`へ自動切替
  (`OverlayWindow.xaml.cs` `ApplyContrastTheme`)。

## Phase 2 で追加した機能

- ユーザー辞書(読み・表記のCRUD、SQLite保存、変換プロンプトへ自動注入)
- 学習履歴の記録・件数表示・クリア(学習機能ON/OFFで記録有無を切替)
- 入力補助設定: 句読点スタイル・記号スタイル・スペース幅・自動英数変換・半角「,」「.」の
  句読点スタイルへの変換有無・カタカナ/アルファベット/数字/かっこ/引用符/区切り記号/
  その他記号の全角半角を変換結果へ反映(WidthConverterによる決定的なポスト処理)
- 設定ウィンドウをタブ化(一般/API・AI/辞書/入力補助/プライバシー・その他)
- ホットキーの一般タブでの再設定(保存時に自動再登録。競合時はトレイ通知でユーザーに知らせ、
  アプリを落とさない)
- キャレット追従表示: UI Automationでフォーカス中要素のキャレット位置を取得し、取得できない
  場合はカーソル座標にフォールバック。設定で「画面中央」表示にも切替可能
- Windows起動時の自動起動(レジストリRunキー、管理者権限不要)
- Inno Setup インストーラースクリプト

## 実機デバッグで見つかった貼り付け関連の3つの実バグ(修正済み)

Phase 3完了後の実機テストで「変換は成功するがクリップボードへ貼り付けられない」という
不具合が発生し、以下3つの独立したバグが順に見つかった。同種のWindows P/Invokeコードを
書く際の注意点として記録しておく。

1. **フォーカス切替の順序**: `Hide()`(オーバーレイを隠す)を`SetForegroundWindow`より先に
   呼んでいたため、自プロセスがフォアグラウンド資格を失った状態で対象ウィンドウへの
   フォーカス要求を行っており、暗黙的に失敗する場合があった。`SetForegroundWindow`
   成功後に`Hide()`を呼ぶ順序へ修正(`TextInjector.CommitAsync`)。
2. **クリップボードの一時的な競合**: `System.Windows.Clipboard.SetText`が
   `CLIPBRD_E_CANT_OPEN`で失敗することがあった(他プロセスが瞬間的にクリップボードを
   掴んでいたと推測)。しかもこのWPF標準APIは失敗確定まで約1秒UIスレッドを同期ブロック
   する実装で、体感上「固まる」原因にもなっていた。Win32のクリップボードAPI
   (`OpenClipboard`/`SetClipboardData`等)を直接呼ぶ`ClipboardInterop`に置き換え、
   UIをブロックせず短間隔(75ms×最大20回)でリトライするようにした。
3. **`SendInput`用`INPUT`構造体のサイズ不一致(根本原因)**: Win32の`INPUT`構造体は内部に
   `union { MOUSEINPUT; KEYBDINPUT; HARDWAREINPUT }`を持つが、`KEYBDINPUT`のみを定義して
   いたため`Marshal.SizeOf<INPUT>()`が実際より小さい値(32バイト)を返していた。実際は
   最大サイズの`MOUSEINPUT`基準で64bit環境では40バイトになる必要がある。この
   `cbSize`不一致により、対象アプリの権限に関わらず`SendInput`が無条件に失敗していた
   (VS Code・メモ帳どちらでも同一症状だった理由)。`InputUnion`に`MOUSEINPUT`/
   `HARDWAREINPUT`も含めて定義し直して解決(`Native/NativeMethods.cs`)。

`%LocalAppData%\TekitoIME\paste-debug.log`に貼り付け処理の各ステップが記録される
(`TextInjector.cs`の`Log`呼び出し)。同様に`overlay-debug.log`にはパネルの表示・
フォーカス取得・非表示処理の各ステップが記録される(`OverlayWindow.xaml.cs`の`Log`呼び出し)。
どちらも診断用に残してあるが、不要であれば削除して構わない。ユーザーの入力内容や変換結果は
記録しておらず、ウィンドウハンドルやフォーカス状態などの内部情報のみを記録している。

## Phase 3以降・配布準備までに追加した機能

- **リブランディング**: アプリ名を「AI-IME」から「Tekito IME」(テキトーマ字入力)へ変更。
  実行ファイル名は`TekitoIME.exe`、データ保存先は`%LocalAppData%\TekitoIME`。
  内部の名前空間(`AiIme`)・ソリューション/プロジェクトファイル名は変更していない。
- **ローマ字のライブプレビュー**: AIを呼ばずローカル完結でローマ字→ひらがなの下書きを
  即時表示(`Overlay/RomajiConverter.cs`)。母音省略・誤字等でローカルでは読みを特定できない
  区間は薄いグレーで表示し、「ここはAIに委ねる部分」であることを視覚的に伝える。
- **パネル状態の色分け**: 入力中/変換結果/追加指示の3状態でBox本体の背景・枠線と
  ステータス文字色を変え(青系/緑系/琥珀系)、テキストを読まなくても今どの画面かが
  分かるようにした(`OverlayWindow.xaml.cs` `ApplyContrastTheme`)。
- **全角/半角のポスト処理化**: プロンプトでAIに指示するだけでは幅ルールが確実に守られない
  ため、`Overlay/WidthConverter.cs`で変換結果に対し決定的に補正するよう変更。
  カタカナ・アルファベット・数字・かっこ・引用符・区切り記号・その他記号を独立して
  全角/半角/学習(固定せずAI・学習履歴の判断に委ねる)から選べる(Google日本語入力の
  「全角・半角」相当)。
- **学習履歴の優先保持**: AIの一次変換結果とユーザーが最終確定した文字列が異なる場合を
  「修正あり」として、修正なし(200件)より多く(800件)優先的に長期保持する
  (`Learning/LearningHistoryStore.cs`)。ただし全角/半角はWidthConverterが常に強制するため、
  幅だけの差は比較前に正規化し「修正あり」扱いにしない(学習しても次回上書きされ意味が
  ないため)。
- **オーバーレイのフォーカス取得の頑健化**: `Show()`直後に`InputBox.Focus()`を呼ぶだけでは
  ウィンドウがまだ非アクティブでキャレットを取りこぼすことがあった。`AttachThreadInput`で
  強制フォアグラウンド化する方式も試したが、デタッチ直後にフォアグラウンドが元へ戻り
  パネルが一瞬出て消える不具合が実機ログで確認できたため不採用。代わりに自スレッドへ
  ダミーのAltキー入力を送ってからの`SetForegroundWindow`という、より安定した方式に
  切り替えた(`OverlayWindow.xaml.cs` `AcquireForegroundFocus`)。
- **IMEの強制OFFと復元**: ローマ字をAIへ直接渡すコンセプト上、`InputBox`は
  `InputMethod.IsInputMethodEnabled="False"`でIMEを強制OFF・トグル不可にしている。
  パネルを閉じたときに貼り付け先アプリのIME状態(ON/OFF)が変わってしまわないよう、
  パネル表示直前の状態を保存し閉じる際に復元する(`HideOverlay`)。
- **設定画面をOK/キャンセル方式に変更**: 「初期値に戻す」を押した瞬間に実設定が
  書き換わる旧仕様をやめ、UI表示のみ既定値に戻すよう変更。実際に確定・保存されるのは
  OK押下時のみで、キャンセルすれば変更前の状態を維持する。
- **トレイアイコンのダブルクリック**で設定画面を開けるようにした(右クリックは従来通り
  コンテキストメニュー)。
- **Escキーの二段階動作**: ローマ字入力欄で何か入力済みの状態でEscを押すと入力のクリアのみ
  行い、空の状態でEscを押すとパネルが閉じる。

## 既知の注意点

- **既定ホットキー**: 当初 Win+Space を既定にする想定だったが、Windows 自体が入力言語
  切替に予約しておりほぼ確実に競合する。Ctrl+Alt+Space も環境によっては他ソフト
  (リモートデスクトップ/VMクライアント等)が使用している。スキャフォールド時の実機検証で
  Ctrl+Shift+Space が空いていたためこれを既定にしている。一般タブから再設定可能。
- **既定キーも競合した場合**: アプリは例外で落とさず、トレイの警告バルーンで通知するのみに
  留めている(`App.xaml.cs` `ApplyHotkeyFromSettings`)。
- **App : Application の名前衝突**: `UseWPF` と `UseWindowsForms` を同一プロジェクトで
  有効化しているため(トレイアイコンに WinForms の `NotifyIcon` を使うため)、
  `Application`・`Clipboard`・`KeyEventArgs`・`ComboBox` など WPF/WinForms 両方に存在する
  型は完全修飾名(`System.Windows.Application` 等)で参照する必要がある。
- **キャレット位置の座標系**: UI Automationは物理ピクセル座標を返すため、高DPI・複数モニタ
  構成では厳密には WPF の DIP 座標とズレる場合がある(既知の制約。今後の課題)。
- **配布サイズ**: 自己完結型シングルファイル発行時、出力 exe は約150MB(ランタイム同梱のため)。
- **few-shot類似度アルゴリズム**: 実装当初は文字bigramのJaccard類似度を使ったが、短いローマ字
  文字列同士では無関係な入力でも偶然の部分一致で閾値を超えてしまうことがヘッドレステストで
  判明したため、単語(空白区切り)単位のJaccard類似度に変更した(`FewShotSelector.cs`)。
- **未対応**: 確定/取消/再指示キー自体の個別カスタマイズ(現状 Enter/Esc/Tab固定)、
  複数モニタ・高DPI環境でのキャレット座標系の厳密な補正、コード署名。
