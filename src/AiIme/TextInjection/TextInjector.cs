using System.IO;
using System.Runtime.InteropServices;
using AiIme.Native;

namespace AiIme.TextInjection;

/// <summary>
/// 確定テキストをフォーカス中のアプリへ貼り付ける。クリップボードは一時退避し、
/// 貼り付け完了後に元の内容へ復元することでユーザーのクリップボードを汚さない。
/// </summary>
public static class TextInjector
{
    private static readonly string LogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TekitoIME", "paste-debug.log");

    /// <summary>
    /// <paramref name="hideOverlay"/>は<see cref="NativeMethods.SetForegroundWindow"/>の
    /// 呼び出し「後」に実行すること。Windowsはフォアグラウンドプロセスでない(または
    /// 直前に実入力を受け取っていない)プロセスによるフォーカス強奪を制限しているため、
    /// 先にオーバーレイを隠してしまうと自プロセスがフォアグラウンド資格を失い、
    /// SetForegroundWindowが暗黙的に失敗して貼り付け先を取り違える(あるいは
    /// ユーザーが手動でCtrl+Vする必要が生じる)。
    /// </summary>
    /// <returns>クリップボードへの書き込みに成功し、貼り付け処理を実行できた場合はtrue。</returns>
    public static async Task<bool> CommitAsync(IntPtr targetWindow, string text, Action hideOverlay)
    {
        Log($"start target=0x{targetWindow:X} textLength={text.Length}");
        try
        {
            var originalClipboardText = await ClipboardInterop.TryGetTextAsync().ConfigureAwait(true);
            Log($"read existing clipboard: ok (length={originalClipboardText?.Length ?? 0})");

            var setOk = await ClipboardInterop.TrySetTextAsync(text).ConfigureAwait(true);
            Log(setOk ? "set clipboard to result text: ok" : "set clipboard to result text: FAILED after retries (clipboard busy)");
            if (!setOk)
            {
                return false;
            }

            var foregroundBefore = NativeMethods.GetForegroundWindow();
            var setForegroundResult = NativeMethods.SetForegroundWindow(targetWindow);
            var setForegroundError = Marshal.GetLastWin32Error();
            Log($"SetForegroundWindow: foregroundBefore=0x{foregroundBefore:X} result={setForegroundResult} lastError={setForegroundError}");

            hideOverlay();
            Log("hideOverlay: ok");

            await Task.Delay(60).ConfigureAwait(true);
            Log("delay(60ms): ok");

            var foregroundAfter = NativeMethods.GetForegroundWindow();
            var sendInputResult = SendCtrlV();
            Log($"SendInput: foregroundAfter=0x{foregroundAfter:X} targetIsForeground={foregroundAfter == targetWindow} result={sendInputResult}/4");

            await Task.Delay(150).ConfigureAwait(true);
            Log("delay(150ms): ok");

            if (originalClipboardText is not null)
            {
                await ClipboardInterop.TrySetTextAsync(originalClipboardText).ConfigureAwait(true);
            }

            Log("restore clipboard: ok, done");
            return true;
        }
        catch (Exception ex)
        {
            Log($"EXCEPTION {ex.GetType().Name}: {ex.Message}");
            throw;
        }
    }

    private static uint SendCtrlV()
    {
        var inputs = new[]
        {
            NativeMethods.KeyDown(NativeMethods.VK_CONTROL),
            NativeMethods.KeyDown(NativeMethods.VK_V),
            NativeMethods.KeyUp(NativeMethods.VK_V),
            NativeMethods.KeyUp(NativeMethods.VK_CONTROL),
        };

        return NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<NativeMethods.INPUT>());
    }

    private static void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            File.AppendAllText(LogPath, $"{DateTimeOffset.Now:HH:mm:ss.fff} {message}{Environment.NewLine}");
        }
        catch (Exception)
        {
            // 診断ログの書き込み失敗は無視(貼り付け処理自体は続行)
        }
    }
}
