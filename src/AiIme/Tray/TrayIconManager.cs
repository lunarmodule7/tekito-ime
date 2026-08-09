using System.Drawing;
using System.Windows.Forms;

namespace AiIme.Tray;

public sealed class TrayIconManager : IDisposable
{
    private readonly NotifyIcon _notifyIcon;

    public event Action? OpenSettingsRequested;
    public event Action? ExitRequested;

    public TrayIconManager()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("設定を開く", null, (_, _) => OpenSettingsRequested?.Invoke());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("終了", null, (_, _) => ExitRequested?.Invoke());

        _notifyIcon = new NotifyIcon
        {
            // 実行ファイル自体(csprojのApplicationIcon)からアイコンを取り出して使う。
            // 別ファイルを配布物に同梱する必要がなく、single-file発行時も確実に見つかる。
            Icon = LoadAppIcon(),
            Text = "Tekito IME",
            Visible = true,
            ContextMenuStrip = menu,
        };
        // DoubleClickは左ボタンのダブルクリックのみで発火する(右クリックはコンテキストメニュー扱い)。
        _notifyIcon.DoubleClick += (_, _) => OpenSettingsRequested?.Invoke();
    }

    private static Icon LoadAppIcon()
    {
        var exePath = Environment.ProcessPath;
        if (exePath is not null)
        {
            var extracted = Icon.ExtractAssociatedIcon(exePath);
            if (extracted is not null)
            {
                return extracted;
            }
        }

        return SystemIcons.Application;
    }

    public void ShowWarning(string title, string text)
    {
        _notifyIcon.ShowBalloonTip(8000, title, text, ToolTipIcon.Warning);
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
