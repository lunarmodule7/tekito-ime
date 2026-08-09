using AiIme.Dictionary;
using AiIme.Learning;
using AiIme.Settings;

namespace AiIme.Ai;

public static class PromptBuilder
{
    public static string BuildSystemPrompt(
        AppSettings settings,
        IReadOnlyList<UserDictionaryEntry>? dictionaryEntries = null,
        IReadOnlyList<LearningHistoryEntry>? fewShotExamples = null)
    {
        var dictionarySection = dictionaryEntries is { Count: > 0 }
            ? string.Join("\n  ", dictionaryEntries.Select(e => e.ToString()))
            : "(なし)";

        var autoAlphanumericRule = settings.AutoAlphanumeric
            ? "- 英単語(アルファベット)はそのまま半角英字で残す(無理に日本語化しない)"
            : "- 英単語も文脈に応じて日本語表記へ変換してよい";

        var punctuationConversionRule = settings.PunctuationConversionEnabled
            ? $"- 「,」「.」等の半角句読点は「{settings.PunctuationStyle}」へ変換する"
            : "- 句読点の自動変換は行わず、入力された記号をそのまま残す";

        var fewShotSection = fewShotExamples is { Count: > 0 }
            ? "\n\n以下は過去に似た入力を変換した例です。表記の傾向が似ている場合は参考にしてください:\n  "
              + string.Join("\n  ", fewShotExamples.Select(e => $"入力: {e.InputText} → 出力: {e.OutputText}"))
            : "";

        return $"""
            あなたはWindows用の日本語入力支援AIです。
            ユーザーが緩く入力したローマ字(誤字・省略を含む場合がある)を、
            自然で正しい日本語(漢字仮名交じり文)に変換してください。

            重要: ローマ字はスペース区切りなしで連続して入力されることが多く、
            単語の区切り方は曖昧です。区切り方次第では珍しい当て字や不自然な熟語
            (例:「はいいてん」を「配意点」と読む、のような誤り)に変換できてしまいますが、
            これは誤りです。必ず「日常的に使われる、最も自然で一般的な語彙・区切り」を優先し、
            文全体として意味が通る解釈を選んでください。迷った場合は、難読・専門的な単語より
            簡単でよく使われる単語を選んでください。

            制約:
            - 変換後のテキストのみを出力し、説明や前置きは付けない
            - 既に日本語/英数字で入力された部分は尊重し、無理に変換しない
            - 句読点は「{settings.PunctuationStyle}」、かぎ括弧・中点は「{settings.SymbolStyle}」を使用する
            - スペースを挿入する場合は{settings.SpaceWidth}スペースにする
            - 文体は「{settings.TonePreset}」に合わせる
            {autoAlphanumericRule}
            {punctuationConversionRule}
            - 次のユーザー辞書の表記を優先する(読みはローマ字で記載):
              {dictionarySection}
            """ + fewShotSection;
    }
}
