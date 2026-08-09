using System.Runtime.InteropServices;
using AiIme.Native;

namespace AiIme.TextInjection;

/// <summary>
/// Win32クリップボードAPIを直接呼び出す薄いラッパー。
/// <see cref="System.Windows.Clipboard"/>(WPF標準)はOpenClipboard失敗時に内部で
/// 約1秒間UIスレッドを同期ブロックしながらリトライするため、他プロセス(クリップボード
/// 同期ツール等)がクリップボードを掴んでいる間、パネルが「固まった」ように見えてしまう。
/// ここでは各試行を即座に返るraw APIで行い、試行間は<see cref="Task.Delay"/>で待つことで
/// UIスレッドをブロックせずに短間隔リトライする。
/// </summary>
public static class ClipboardInterop
{
    public static async Task<bool> TrySetTextAsync(string text, int maxAttempts = 20, int delayMs = 75)
    {
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            if (TrySetTextOnce(text))
            {
                return true;
            }

            if (attempt < maxAttempts)
            {
                await Task.Delay(delayMs).ConfigureAwait(true);
            }
        }

        return false;
    }

    public static async Task<string?> TryGetTextAsync(int maxAttempts = 10, int delayMs = 75)
    {
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            if (TryGetTextOnce(out var text))
            {
                return text;
            }

            if (attempt < maxAttempts)
            {
                await Task.Delay(delayMs).ConfigureAwait(true);
            }
        }

        return null;
    }

    private static bool TrySetTextOnce(string text)
    {
        if (!NativeMethods.OpenClipboard(IntPtr.Zero))
        {
            return false;
        }

        try
        {
            NativeMethods.EmptyClipboard();

            var byteCount = (text.Length + 1) * sizeof(char);
            var hGlobal = NativeMethods.GlobalAlloc(NativeMethods.GMEM_MOVEABLE, (UIntPtr)byteCount);
            if (hGlobal == IntPtr.Zero)
            {
                return false;
            }

            var target = NativeMethods.GlobalLock(hGlobal);
            if (target == IntPtr.Zero)
            {
                NativeMethods.GlobalFree(hGlobal);
                return false;
            }

            try
            {
                Marshal.Copy(text.ToCharArray(), 0, target, text.Length);
                Marshal.WriteInt16(target, text.Length * sizeof(char), 0); // NUL終端
            }
            finally
            {
                NativeMethods.GlobalUnlock(hGlobal);
            }

            if (NativeMethods.SetClipboardData(NativeMethods.CF_UNICODETEXT, hGlobal) == IntPtr.Zero)
            {
                NativeMethods.GlobalFree(hGlobal);
                return false;
            }

            // 所有権はクリップボードへ移るため、成功時はGlobalFreeしない
            return true;
        }
        finally
        {
            NativeMethods.CloseClipboard();
        }
    }

    private static bool TryGetTextOnce(out string? text)
    {
        text = null;

        if (!NativeMethods.OpenClipboard(IntPtr.Zero))
        {
            return false;
        }

        try
        {
            var handle = NativeMethods.GetClipboardData(NativeMethods.CF_UNICODETEXT);
            if (handle == IntPtr.Zero)
            {
                // クリップボードは開けたが、テキスト形式のデータが無いだけ(失敗ではない)
                return true;
            }

            var pointer = NativeMethods.GlobalLock(handle);
            if (pointer == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                text = Marshal.PtrToStringUni(pointer);
            }
            finally
            {
                NativeMethods.GlobalUnlock(handle);
            }

            return true;
        }
        finally
        {
            NativeMethods.CloseClipboard();
        }
    }
}
