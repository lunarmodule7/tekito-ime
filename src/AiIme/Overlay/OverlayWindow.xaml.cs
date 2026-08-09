using System.IO;
using System.Net.Http;
using System.Text;
using System.Windows.Input;
using AiIme.Ai;
using AiIme.Dictionary;
using AiIme.Learning;
using AiIme.Native;
using AiIme.Settings;
using AiIme.TextInjection;
using AiIme.Usage;

namespace AiIme.Overlay;

public partial class OverlayWindow : System.Windows.Window
{
    private enum PanelState { Input, Converting, Result, Refining }

    private readonly IReadOnlyDictionary<AiProvider, IAiClient> _clients;
    private readonly AppSettings _settings;
    private readonly UsageTracker _usageTracker;
    private readonly Func<AiProvider, string?> _apiKeyProvider;
    private readonly List<ChatMessage> _conversation = [];

    private IntPtr _targetWindow;
    private PanelState _state = PanelState.Input;
    private CancellationTokenSource? _conversionCts;
    // 学習履歴に記録すべきは「ユーザーが最終的に確定した文字列」であり、AIが最初に返した
    // 生の変換結果ではない(編集やTabでの追加指示で修正されうるため)。この入力(最初の
    // ローマ字)と、AIが最初に返した変換結果(修正されたかどうかの判定用)をセッション開始時
    // から保持しておき、確定(CommitAsync)時に紐付けて記録する。
    private string? _initialUserInput;
    private string? _initialAiOutput;
    // InputBoxはIMEを強制OFFにしている(ローマ字を直接AIへ渡すため)。パネルを閉じた後、
    // 貼り付け先ウィンドウのIME状態がパネル表示前と変わってしまわないよう、表示直前の
    // 状態を保存しておき、パネルを閉じる際に復元する。
    private bool? _targetImeWasOpen;
    private System.Windows.Media.Brush _previewRecognizedBrush = System.Windows.Media.Brushes.White;
    private System.Windows.Media.Brush _previewUnrecognizedBrush = System.Windows.Media.Brushes.Gray;

    // 入力中/変換結果/追加指示の3状態でStatusTextの色を切り替え、パネルの見た目がほぼ同じで
    // 「今どちらの画面か分からない」という問題を軽減する(各Boxの背景・枠線色にも対応する色を使う)。
    private System.Windows.Media.Brush _inputStatusBrush = System.Windows.Media.Brushes.Gray;
    private System.Windows.Media.Brush _resultStatusBrush = System.Windows.Media.Brushes.Gray;
    private System.Windows.Media.Brush _refineStatusBrush = System.Windows.Media.Brushes.Gray;

    private static readonly string OverlayLogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TekitoIME", "overlay-debug.log");

    public OverlayWindow(
        IReadOnlyDictionary<AiProvider, IAiClient> clients,
        AppSettings settings,
        UsageTracker usageTracker,
        Func<AiProvider, string?> apiKeyProvider)
    {
        InitializeComponent();
        _clients = clients;
        _settings = settings;
        _usageTracker = usageTracker;
        _apiKeyProvider = apiKeyProvider;
    }

    public void ShowOverlay(IntPtr targetWindow, System.Windows.Point screenPosition)
    {
        Log($"ShowOverlay called target=0x{targetWindow:X} currentIsVisible={IsVisible} currentIsActive={IsActive}");
        CancelActiveConversion();

        _targetWindow = targetWindow;
        _targetImeWasOpen = CaptureTargetImeOpenState(targetWindow);
        _conversation.Clear();
        _initialUserInput = null;
        _initialAiOutput = null;
        ResetToInputState();
        ApplyContrastTheme();

        Left = screenPosition.X;
        Top = screenPosition.Y;

        Show();
        AcquireForegroundFocus();
    }

    /// <summary>
    /// Show()直後にInputBox.Focus()を呼んでも、ウィンドウがまだ実際にアクティブ化されて
    /// いない場合はWPFの内部フォーカス復元任せになり取りこぼすことがある(キャレットが
    /// 無い不具合の主因)。また、Windowsはフォアグラウンド切り替えを「直近に実入力を
    /// 受け取ったスレッド」からの要求に限定しているため、単純なSetForegroundWindowは
    /// タイミング次第で暗黙的に失敗する(TextInjector.CommitAsyncで踏んだのと同種の制限)。
    /// AttachThreadInputで一時的に入力キューを結合する方式も試したが、デタッチした
    /// 瞬間にフォアグラウンドが元のウィンドウへ戻ってしまう(オーバーレイが一瞬出て
    /// すぐ消える)ことが実機ログで確認できたため採用しない。代わりに、自スレッドへ
    /// ダミーのAltキー入力を送って「直近に実入力を受けたスレッド」の条件を満たしてから
    /// 通常のSetForegroundWindowを呼ぶ、より安定した回避策を用いる。
    /// </summary>
    private void AcquireForegroundFocus()
    {
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        Log($"AcquireForegroundFocus: hwnd=0x{hwnd:X} foregroundWindow=0x{NativeMethods.GetForegroundWindow():X}");

        var altKeyInputs = new[]
        {
            NativeMethods.KeyDown(NativeMethods.VK_MENU),
            NativeMethods.KeyUp(NativeMethods.VK_MENU),
        };
        NativeMethods.SendInput(
            (uint)altKeyInputs.Length, altKeyInputs, System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.INPUT>());

        var setOk = NativeMethods.SetForegroundWindow(hwnd);
        Log($"AcquireForegroundFocus: SetForegroundWindow={setOk} IsActive={IsActive}");
        base.Activate();
        Log($"AcquireForegroundFocus: after base.Activate() IsActive={IsActive} " +
            $"nowForeground=0x{NativeMethods.GetForegroundWindow():X}");

        System.Windows.Input.Keyboard.Focus(InputBox);
        Log($"AcquireForegroundFocus: sync Keyboard.Focus done, focused={System.Windows.Input.Keyboard.FocusedElement}");
        Dispatcher.BeginInvoke(
            System.Windows.Threading.DispatcherPriority.Input,
            new Action(() =>
            {
                System.Windows.Input.Keyboard.Focus(InputBox);
                Log($"AcquireForegroundFocus: deferred Keyboard.Focus done, " +
                    $"focused={System.Windows.Input.Keyboard.FocusedElement} IsActive={IsActive} IsVisible={IsVisible}");
            }));
    }

    /// <summary>
    /// 対象ウィンドウのIME開閉状態(ON/OFF)を取得する。取得できなければnull。
    /// </summary>
    private static bool? CaptureTargetImeOpenState(IntPtr targetWindow)
    {
        var himc = NativeMethods.ImmGetContext(targetWindow);
        if (himc == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            return NativeMethods.ImmGetOpenStatus(himc);
        }
        finally
        {
            NativeMethods.ImmReleaseContext(targetWindow, himc);
        }
    }

    /// <summary>
    /// パネル表示前に保存しておいた対象ウィンドウのIME開閉状態を復元してから隠す。
    /// パネル自身のInputBoxはIMEを強制OFFにしているが、それによって貼り付け先アプリの
    /// IME状態まで変わってしまわないよう、閉じるタイミングで必ずこれを通す
    /// (直接Hide()を呼ばないこと)。
    /// </summary>
    private void HideOverlay()
    {
        if (_targetImeWasOpen is { } wasOpen && _targetWindow != IntPtr.Zero)
        {
            var himc = NativeMethods.ImmGetContext(_targetWindow);
            if (himc != IntPtr.Zero)
            {
                NativeMethods.ImmSetOpenStatus(himc, wasOpen);
                NativeMethods.ImmReleaseContext(_targetWindow, himc);
            }
        }

        _targetImeWasOpen = null;
        Hide();
    }

    private static void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(OverlayLogPath)!);
            File.AppendAllText(OverlayLogPath, $"{DateTimeOffset.Now:HH:mm:ss.fff} {message}{Environment.NewLine}");
        }
        catch (Exception)
        {
            // 診断ログの書き込み失敗は無視
        }
    }

    private void ResetToInputState()
    {
        InputBox.Text = "";
        InputBox.Visibility = System.Windows.Visibility.Visible;
        InputBox.IsEnabled = true;
        RomajiPreviewText.Inlines.Clear();
        RomajiPreviewText.Visibility = System.Windows.Visibility.Visible;
        ResultBox.Visibility = System.Windows.Visibility.Collapsed;
        RefineBox.Visibility = System.Windows.Visibility.Collapsed;
        StatusText.Text = "ローマ字を入力して Enter";
        StatusText.Foreground = _inputStatusBrush;
        HintText.Text = "Enter: 変換　Esc: キャンセル";
        _state = PanelState.Input;
    }

    private void InputBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        // AIを呼ばないローカル変換。読めないローマ字の羅列を減らすための下書き表示。
        // 母音省略・誤字などでローカルでは読みを特定できない区間は薄く表示し、
        // 「ここはAIが判断する未確定部分」であることを視覚的に伝える(=正確に打つ必要はない)。
        RomajiPreviewText.Inlines.Clear();
        foreach (var segment in RomajiConverter.ToSegments(InputBox.Text))
        {
            RomajiPreviewText.Inlines.Add(new System.Windows.Documents.Run(segment.Text)
            {
                Foreground = segment.IsRecognized ? _previewRecognizedBrush : _previewUnrecognizedBrush
            });
        }
    }

    /// <summary>
    /// Windowsのハイコントラストモードが有効な場合、独自ダークテーマの代わりに
    /// OS標準の配色(SystemColors)へ切り替える。毎回の表示時にチェックすることで、
    /// アプリ起動後に設定が変わった場合にも追従する。
    /// </summary>
    private void ApplyContrastTheme()
    {
        var boxes = new[] { InputBox, ResultBox, RefineBox };

        if (System.Windows.SystemParameters.HighContrast)
        {
            RootBorder.Background = System.Windows.SystemColors.WindowBrush;
            RootBorder.BorderBrush = System.Windows.SystemColors.WindowTextBrush;
            StatusText.Foreground = System.Windows.SystemColors.WindowTextBrush;
            HintText.Foreground = System.Windows.SystemColors.GrayTextBrush;
            RomajiPreviewText.Foreground = System.Windows.SystemColors.GrayTextBrush;
            _previewRecognizedBrush = System.Windows.SystemColors.WindowTextBrush;
            _previewUnrecognizedBrush = System.Windows.SystemColors.GrayTextBrush;
            // ハイコントラストモードではOSのテーマ色を優先し、状態ごとの色分けは行わない
            // (アクセシビリティ設定を尊重し、独自の色を混ぜない)。
            _inputStatusBrush = System.Windows.SystemColors.WindowTextBrush;
            _resultStatusBrush = System.Windows.SystemColors.WindowTextBrush;
            _refineStatusBrush = System.Windows.SystemColors.WindowTextBrush;

            foreach (var box in boxes)
            {
                box.Background = System.Windows.SystemColors.WindowBrush;
                box.Foreground = System.Windows.SystemColors.WindowTextBrush;
                box.BorderBrush = System.Windows.SystemColors.WindowTextBrush;
            }
        }
        else
        {
            RootBorder.Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0x1E, 0x1E, 0x1E));
            RootBorder.BorderBrush = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0x3D, 0x6F, 0xB4));
            HintText.Foreground = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0x6E, 0x76, 0x81));
            RomajiPreviewText.Foreground = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0x6E, 0x9A, 0xCC));
            _previewRecognizedBrush = RomajiPreviewText.Foreground;
            _previewUnrecognizedBrush = HintText.Foreground;

            // 入力中(青系)・変換結果(緑系)・追加指示(琥珀系)でBox本体の背景・枠線と
            // StatusTextの文字色を揃え、テキストを読まなくても今どの画面かが分かるようにする。
            _inputStatusBrush = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0x9A, 0xA5, 0xB1));
            _resultStatusBrush = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0x4C, 0xAF, 0x7A));
            _refineStatusBrush = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0xD9, 0x9A, 0x4E));
            StatusText.Foreground = _inputStatusBrush;

            foreach (var box in boxes)
            {
                box.Foreground = System.Windows.Media.Brushes.White;
            }

            InputBox.Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0x2A, 0x2A, 0x2A));
            InputBox.BorderBrush = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0x44, 0x44, 0x44));

            ResultBox.Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0x24, 0x32, 0x28));
            ResultBox.BorderBrush = _resultStatusBrush;

            RefineBox.Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0x33, 0x29, 0x1E));
            RefineBox.BorderBrush = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0xB2, 0x73, 0x2E));
        }
    }

    private void InputBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            if (InputBox.Text.Length > 0)
            {
                // 何か入力済みならまず入力のクリアのみ行い、パネルは閉じない
                // (もう一段階Escを押せば従来通り閉じられる)。
                InputBox.Text = "";
                return;
            }

            CancelActiveConversion();
            HideOverlay();
            return;
        }

        if (e.Key == Key.Enter && _state == PanelState.Input)
        {
            e.Handled = true;
            _ = ConvertAsync(InputBox.Text);
        }
    }

    private void ResultBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CancelActiveConversion();
            HideOverlay();
            return;
        }

        if (e.Key == Key.Enter && Keyboard.Modifiers != ModifierKeys.Shift && _state == PanelState.Result)
        {
            e.Handled = true;
            _ = CommitAsync();
            return;
        }

        if (e.Key == Key.Tab && _state == PanelState.Result)
        {
            e.Handled = true;
            ShowRefine();
        }
    }

    private void RefineBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            RefineBox.Visibility = System.Windows.Visibility.Collapsed;
            FinalizeResult(ResultBox.Text);
            return;
        }

        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            var instruction = RefineBox.Text;
            RefineBox.Visibility = System.Windows.Visibility.Collapsed;
            if (!string.IsNullOrWhiteSpace(instruction))
            {
                _ = ConvertAsync(instruction);
            }
        }
    }

    private async Task ConvertAsync(string userInput)
    {
        if (string.IsNullOrWhiteSpace(userInput))
        {
            return;
        }

        var provider = AiProviderExtensions.Parse(_settings.Provider);
        var apiKey = _apiKeyProvider(provider);
        if (apiKey is null)
        {
            StatusText.Text = "APIキーが未設定です。トレイメニューの「設定」から登録してください。";
            return;
        }

        var client = _clients[provider];
        var isInitialConversion = _conversation.Count == 0;
        if (isInitialConversion)
        {
            _initialUserInput = userInput;
        }

        _conversionCts?.Cancel();
        _conversionCts = new CancellationTokenSource();
        var cancellationToken = _conversionCts.Token;

        _state = PanelState.Converting;
        StatusText.Text = "変換中...";
        InputBox.IsEnabled = false;

        try
        {
            var dictionary = SafeGetDictionary();
            var fewShotExamples = SafeGetFewShotExamples(userInput);
            _conversation.Add(new ChatMessage("user", userInput));
            var systemPrompt = PromptBuilder.BuildSystemPrompt(_settings, dictionary, fewShotExamples);

            var usage = new StreamingUsage();
            var buffer = new StringBuilder();
            var startedStreaming = false;

            await foreach (var chunk in client.ConvertStreamingAsync(
                apiKey, _settings.Model, systemPrompt, _conversation, usage, cancellationToken).ConfigureAwait(true))
            {
                buffer.Append(chunk);
                if (!startedStreaming)
                {
                    BeginResultStreaming();
                    startedStreaming = true;
                }

                UpdateStreamingText(buffer.ToString());
            }

            // 全角/半角はプロンプトでAIに指示するだけでは確実に守られないため、
            // 設定通りになるようここで決定的に補正する(WidthConverter参照)。
            var finalText = WidthConverter.Apply(buffer.ToString(), _settings);
            _conversation.Add(new ChatMessage("assistant", finalText));
            _usageTracker.RecordUsage(_settings.Model, usage.InputTokens, usage.OutputTokens);

            if (isInitialConversion)
            {
                _initialAiOutput = finalText;
            }

            FinalizeResult(finalText);
        }
        catch (OperationCanceledException)
        {
            // ユーザーがEsc等でキャンセルした場合は何もしない(パネルは既に非表示)
        }
        catch (AiClientException ex)
        {
            StatusText.Text = "変換に失敗しました: " + ex.Message;
            StatusText.Foreground = _inputStatusBrush;
            _state = PanelState.Input;
        }
        catch (HttpRequestException ex)
        {
            StatusText.Text = "通信エラー: " + ex.Message;
            StatusText.Foreground = _inputStatusBrush;
            _state = PanelState.Input;
        }
        finally
        {
            InputBox.IsEnabled = true;
        }
    }

    private void BeginResultStreaming()
    {
        InputBox.Visibility = System.Windows.Visibility.Collapsed;
        RomajiPreviewText.Visibility = System.Windows.Visibility.Collapsed;
        ResultBox.Text = "";
        ResultBox.Visibility = System.Windows.Visibility.Visible;
        StatusText.Text = "受信中...";
        StatusText.Foreground = _resultStatusBrush;
        HintText.Text = "受信完了までお待ちください (Esc: キャンセル)";
        // Escキャンセルを受け付けられるよう、ストリーミング中もResultBoxへフォーカスを移す。
        // _stateはConvertingのままにし、受信途中のテキストがEnter/Tabで誤確定されないようにする。
        ResultBox.Focus();
    }

    private void UpdateStreamingText(string text)
    {
        ResultBox.Text = WidthConverter.Apply(text, _settings);
        ResultBox.CaretIndex = ResultBox.Text.Length;
    }

    private void FinalizeResult(string text)
    {
        ResultBox.Text = text;
        ResultBox.Visibility = System.Windows.Visibility.Visible;
        InputBox.Visibility = System.Windows.Visibility.Collapsed;
        StatusText.Text = "変換結果(編集可)";
        StatusText.Foreground = _resultStatusBrush;
        HintText.Text = "Enter: 確定　Tab: 再指示　Esc: キャンセル";
        _state = PanelState.Result;
        ResultBox.Focus();
        ResultBox.SelectAll();
    }

    private void ShowRefine()
    {
        RefineBox.Text = "";
        RefineBox.Visibility = System.Windows.Visibility.Visible;
        StatusText.Text = "追加指示を入力して Enter (例: もっとカジュアルに)";
        StatusText.Foreground = _refineStatusBrush;
        _state = PanelState.Refining;
        RefineBox.Focus();
    }

    private async Task CommitAsync()
    {
        var finalText = ResultBox.Text;
        try
        {
            // Hideは TextInjector 内で SetForegroundWindow の直後に呼ぶ(フォーカス強奪の
            // 資格を先に失わないようにするため)。詳細は TextInjector.CommitAsync のコメント参照。
            var succeeded = await TextInjection.TextInjector.CommitAsync(_targetWindow, finalText, HideOverlay).ConfigureAwait(true);
            if (succeeded)
            {
                // 学習履歴には、AIの生の変換結果ではなく、ユーザーが編集・確定した最終文字列を
                // 記録する(そうしないと、ユーザーが誤りとして直した表記を「正解」として
                // 学習してしまう)。貼り付けが実際に成功した時点で「確定した」とみなす。
                // AIの最初の変換結果と最終確定文字列が異なる場合は「修正が必要だった例」として
                // 記録し、LearningHistoryStore側で優先的に長く保持する。ただし全角/半角は
                // WidthConverterが常に決定的に強制するため、幅だけの差はユーザーが手作業で
                // 直して学習履歴に残しても次回また上書きされてしまい「学習」が意味を持たない。
                // 比較前に両者をWidthConverterで正規化し、幅だけの違いは修正ありと数えない。
                if (_settings.LearningEnabled && _initialUserInput is not null)
                {
                    var wasCorrected = _initialAiOutput is not null
                        && !string.Equals(
                            WidthConverter.Apply(finalText, _settings), _initialAiOutput, StringComparison.Ordinal);
                    SafeRecordHistory(_initialUserInput, finalText, wasCorrected);
                }
            }
            else
            {
                // クリップボードが他プロセスに使用中で書き込めなかった場合。パネルはまだ
                // 表示されたままなので、エラーを出してもう一度Enterで再試行できるようにする。
                StatusText.Text = "クリップボードが使用中のため貼り付けに失敗しました。もう一度Enterを押してください";
            }
        }
        catch (Exception)
        {
            // 呼び出し元は fire-and-forget (`_ = CommitAsync()`) のため、ここで捕まえないと
            // 例外が誰にも観測されず「何も起きない」ように見える。詳細は paste-debug.log に記録済み。
        }
    }

    private void Window_Deactivated(object? sender, EventArgs e)
    {
        Log($"Window_Deactivated fired, hiding. currentForeground=0x{NativeMethods.GetForegroundWindow():X}");
        CancelActiveConversion();
        HideOverlay();
    }

    private void CancelActiveConversion()
    {
        // Disposeはしない: UIイベントハンドラをまたいだ寿命管理でObjectDisposedExceptionを
        // 踏みやすいため、キャンセルのみ行いGCに任せる。
        _conversionCts?.Cancel();
    }

    private static List<UserDictionaryEntry> SafeGetDictionary()
    {
        try
        {
            return UserDictionaryStore.GetAll();
        }
        catch (Exception)
        {
            // 辞書読み込みに失敗しても変換自体は続行する(辞書なしとして扱う)
            return [];
        }
    }

    private List<LearningHistoryEntry> SafeGetFewShotExamples(string userInput)
    {
        if (!_settings.LearningEnabled)
        {
            return [];
        }

        try
        {
            var candidates = LearningHistoryStore.GetRecent(50);
            return FewShotSelector.SelectRelevant(userInput, candidates);
        }
        catch (Exception)
        {
            return [];
        }
    }

    private static void SafeRecordHistory(string inputText, string outputText, bool wasCorrected)
    {
        try
        {
            LearningHistoryStore.Record(inputText, outputText, wasCorrected);
        }
        catch (Exception)
        {
            // 学習履歴の保存失敗はユーザー操作をブロックしない
        }
    }
}
