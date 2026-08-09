using System.Windows.Automation;

namespace AiIme.Caret;

/// <summary>
/// フォーカス中の要素からキャレット位置を取得する(設計書§2 キャレット/フォーカス トラッカー)。
/// UI Automationで取得できない場合は呼び出し元がカーソル座標へフォールバックする。
/// 座標は物理ピクセル基準(UI Automation由来)であり、高DPI環境ではWPFのDIP座標と
/// 厳密には一致しない場合がある(Phase 2時点の既知の制約)。
/// </summary>
public static class CaretLocator
{
    public static bool TryGetCaretScreenPosition(out System.Windows.Point screenPosition)
    {
        screenPosition = default;

        try
        {
            var focused = AutomationElement.FocusedElement;
            if (focused is null)
            {
                return false;
            }

            if (focused.TryGetCurrentPattern(TextPattern.Pattern, out var patternObj) && patternObj is TextPattern textPattern)
            {
                var selection = textPattern.GetSelection();
                if (selection.Length > 0)
                {
                    var rects = selection[0].GetBoundingRectangles();
                    if (rects.Length > 0 && !rects[0].IsEmpty)
                    {
                        var rect = rects[0];
                        screenPosition = new System.Windows.Point(rect.Left, rect.Bottom + 4);
                        return true;
                    }
                }
            }

            var bounds = focused.Current.BoundingRectangle;
            if (!bounds.IsEmpty)
            {
                screenPosition = new System.Windows.Point(bounds.Left, bounds.Bottom + 4);
                return true;
            }
        }
        catch (Exception)
        {
            // UI Automationが使えないアプリ(一部のゲーム/独自描画アプリ等)ではフォールバックへ
        }

        return false;
    }
}
