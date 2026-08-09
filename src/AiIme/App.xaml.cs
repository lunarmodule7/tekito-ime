using AiIme.Ai;
using AiIme.Caret;
using AiIme.Claude;
using AiIme.Hotkeys;
using AiIme.Native;
using AiIme.OpenAi;
using AiIme.Overlay;
using AiIme.Security;
using AiIme.Settings;
using AiIme.Tray;
using AiIme.Usage;

namespace AiIme;

public partial class App : System.Windows.Application
{
    // 固定GUID: 同一マシン上でのTekito IMEの多重起動検出専用。他アプリとの衝突を避けるためだけの値。
    private const string SingleInstanceMutexName = "AiIme-SingleInstance-9F2E1B7A-6C1D-4E5F-8A2B-3C4D5E6F7A8B";

    private AppSettings _settings = null!;
    private UsageTracker _usageTracker = null!;
    private OverlayWindow _overlayWindow = null!;
    private GlobalHotkeyListener _hotkeyListener = null!;
    private TrayIconManager _trayIcon = null!;
    private System.Threading.Mutex? _singleInstanceMutex;

    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new System.Threading.Mutex(initiallyOwned: true, SingleInstanceMutexName, out var createdNew);
        if (!createdNew)
        {
            // 既に別インスタンスが起動中。二重起動(ホットキー競合・トレイアイコン重複)を防ぐため、
            // 何も初期化せず静かに終了する。
            _singleInstanceMutex.Dispose();
            Shutdown();
            return;
        }

        _settings = SettingsStore.Load();
        _usageTracker = new UsageTracker();

        var clients = new Dictionary<AiProvider, IAiClient>
        {
            [AiProvider.Claude] = new ClaudeClient(),
            [AiProvider.OpenAi] = new OpenAiClient(),
        };
        _overlayWindow = new OverlayWindow(clients, _settings, _usageTracker, CredentialStore.LoadApiKey);

        _trayIcon = new TrayIconManager();
        _trayIcon.OpenSettingsRequested += OnOpenSettingsRequested;
        _trayIcon.ExitRequested += OnExitRequested;

        _hotkeyListener = new GlobalHotkeyListener();
        _hotkeyListener.Pressed += OnHotkeyPressed;

        ApplyHotkeyFromSettings();
    }

    private void ApplyHotkeyFromSettings()
    {
        try
        {
            var hotkey = HotkeySpec.Parse(_settings.HotkeyModifiers, _settings.HotkeyKey);
            _hotkeyListener.Register(hotkey);
            return;
        }
        catch (InvalidOperationException)
        {
            // 設定されたキーが競合 → 既定(Ctrl+Shift+Space)へフォールバック
        }

        try
        {
            _hotkeyListener.Register(HotkeySpec.Default);
        }
        catch (InvalidOperationException)
        {
            // 既定キーも競合している場合はアプリを落とさず、通知のみ行う。
            // ユーザーは設定画面からキーを変更して再登録できる。
            _trayIcon.ShowWarning(
                "Tekito IME: ホットキー未登録",
                "設定したホットキーが他のアプリと競合しています。設定画面から呼び出しキーを変更してください。");
        }
    }

    private void OnHotkeyPressed()
    {
        // オーバーレイにフォーカスが移る前に、必ず呼び出し元のウィンドウを記憶する
        var targetWindow = NativeMethods.GetForegroundWindow();

        var position = ResolveOverlayPosition();
        _overlayWindow.ShowOverlay(targetWindow, position);
    }

    private System.Windows.Point ResolveOverlayPosition()
    {
        if (_settings.PanelPosition == "画面中央")
        {
            return new System.Windows.Point(
                (System.Windows.SystemParameters.PrimaryScreenWidth / 2) - 220,
                (System.Windows.SystemParameters.PrimaryScreenHeight / 2) - 100);
        }

        if (CaretLocator.TryGetCaretScreenPosition(out var caretPosition))
        {
            return caretPosition;
        }

        NativeMethods.GetCursorPos(out var cursor);
        return new System.Windows.Point(cursor.X, cursor.Y);
    }

    private void OnOpenSettingsRequested()
    {
        var window = new SettingsWindow(_settings, _usageTracker);
        window.ShowDialog();

        // ホットキー設定が変更された可能性があるため再登録する(未変更でも無害)
        ApplyHotkeyFromSettings();
    }

    private void OnExitRequested()
    {
        _hotkeyListener.Dispose();
        _trayIcon.Dispose();
        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        Shutdown();
    }
}
