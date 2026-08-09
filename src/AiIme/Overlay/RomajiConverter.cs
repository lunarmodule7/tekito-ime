using System.Text;

namespace AiIme.Overlay;

/// <summary>
/// ローマ字を簡易的にひらがなへ変換する、ローカル完結・AI非経由のライブプレビュー用コンバータ。
/// 目的はタイプ中の「読めないローマ字の羅列」を減らすことだけなので、厳密な正確性より
/// 反応速度と分かりやすさを優先する(最終的な変換はAIが行う。これはあくまで下書き表示)。
/// 未確定・未対応の文字列(母音省略・誤字・記号・数字等)はToSegmentsでIsRecognized=falseの
/// 区間として返す。呼び出し側はこれを「未確定」として視覚的に区別すること(RomajiSegment参照)。
/// </summary>
public static class RomajiConverter
{
    /// <summary>
    /// 下書き表示の1区間。IsRecognized=falseは、母音省略や誤字等でローカルの変換テーブルに
    /// マッチしなかった(=読みが不確定な)区間を示す。この入力アプリの核心は「多少崩れた
    /// ローマ字でもAIがよしなに正しい日本語へ変換する」ことなので、未認識区間は「間違い」
    /// ではなく「ここから先はAIに委ねる」区間として、呼び出し側で視覚的に区別すること。
    /// </summary>
    public readonly record struct RomajiSegment(string Text, bool IsRecognized);

    public static string ToHiragana(string romaji) =>
        string.Concat(ToSegments(romaji).Select(s => s.Text));

    public static IReadOnlyList<RomajiSegment> ToSegments(string romaji)
    {
        var segments = new List<RomajiSegment>();
        if (string.IsNullOrEmpty(romaji))
        {
            return segments;
        }

        var text = romaji.ToLowerInvariant();
        var i = 0;
        var buffer = new StringBuilder();
        bool? bufferRecognized = null;

        void Flush()
        {
            if (buffer.Length > 0)
            {
                segments.Add(new RomajiSegment(buffer.ToString(), bufferRecognized == true));
                buffer.Clear();
            }
        }

        void Append(string chunk, bool recognized)
        {
            if (bufferRecognized != recognized)
            {
                Flush();
                bufferRecognized = recognized;
            }

            buffer.Append(chunk);
        }

        while (i < text.Length)
        {
            var c = text[i];

            // 促音(っ): 子音が連続していて(nを除く)次のモーラに繋がる場合
            if (i + 1 < text.Length && c == text[i + 1] && IsConsonant(c) && c != 'n')
            {
                Append("っ", true);
                i++;
                continue;
            }

            // ん: nの直後が母音/yのいずれでもない、または文字列末尾の場合。
            // "nn"は特別扱いしない: 1文字ずつこの規則を適用すれば、
            // 例えば "konnichiwa" は 1個目のn(直後がnで母音でも y でもない)→ん、
            // 2個目のn(直後がiで母音)→通常の"ni"マッチ、という形で
            // 「こんにちは」に正しく分解される。
            if (c == 'n' && (i + 1 >= text.Length || (!IsVowel(text[i + 1]) && text[i + 1] != 'y')))
            {
                Append("ん", true);
                i++;
                continue;
            }

            var matched = false;
            for (var len = Math.Min(3, text.Length - i); len >= 1; len--)
            {
                if (Table.TryGetValue(text.Substring(i, len), out var kana))
                {
                    Append(kana, true);
                    i += len;
                    matched = true;
                    break;
                }
            }

            if (!matched)
            {
                // 母音省略・誤字・記号・数字など、ローカルでは読みを特定できない区間。
                // 生のローマ字のまま残し、呼び出し側で「未確定」として薄く表示する。
                Append(text[i].ToString(), false);
                i++;
            }
        }

        Flush();
        return segments;
    }

    private static bool IsVowel(char c) => c is 'a' or 'i' or 'u' or 'e' or 'o';

    private static bool IsConsonant(char c) => c is >= 'a' and <= 'z' && !IsVowel(c) && c != 'n';

    private static readonly Dictionary<string, string> Table = new()
    {
        ["a"] = "あ", ["i"] = "い", ["u"] = "う", ["e"] = "え", ["o"] = "お",

        ["ka"] = "か", ["ki"] = "き", ["ku"] = "く", ["ke"] = "け", ["ko"] = "こ",
        ["kya"] = "きゃ", ["kyu"] = "きゅ", ["kyo"] = "きょ",

        ["sa"] = "さ", ["si"] = "し", ["shi"] = "し", ["su"] = "す", ["se"] = "せ", ["so"] = "そ",
        ["sha"] = "しゃ", ["shu"] = "しゅ", ["sho"] = "しょ",
        ["sya"] = "しゃ", ["syu"] = "しゅ", ["syo"] = "しょ",

        ["ta"] = "た", ["ti"] = "ち", ["chi"] = "ち", ["tu"] = "つ", ["tsu"] = "つ", ["te"] = "て", ["to"] = "と",
        ["cha"] = "ちゃ", ["chu"] = "ちゅ", ["cho"] = "ちょ",
        ["tya"] = "ちゃ", ["tyu"] = "ちゅ", ["tyo"] = "ちょ",

        ["na"] = "な", ["ni"] = "に", ["nu"] = "ぬ", ["ne"] = "ね", ["no"] = "の",
        ["nya"] = "にゃ", ["nyu"] = "にゅ", ["nyo"] = "にょ",

        ["ha"] = "は", ["hi"] = "ひ", ["hu"] = "ふ", ["fu"] = "ふ", ["he"] = "へ", ["ho"] = "ほ",
        ["hya"] = "ひゃ", ["hyu"] = "ひゅ", ["hyo"] = "ひょ",
        ["fa"] = "ふぁ", ["fi"] = "ふぃ", ["fe"] = "ふぇ", ["fo"] = "ふぉ",

        ["ma"] = "ま", ["mi"] = "み", ["mu"] = "む", ["me"] = "め", ["mo"] = "も",
        ["mya"] = "みゃ", ["myu"] = "みゅ", ["myo"] = "みょ",

        ["ya"] = "や", ["yu"] = "ゆ", ["yo"] = "よ",

        ["ra"] = "ら", ["ri"] = "り", ["ru"] = "る", ["re"] = "れ", ["ro"] = "ろ",
        ["rya"] = "りゃ", ["ryu"] = "りゅ", ["ryo"] = "りょ",

        ["wa"] = "わ", ["wo"] = "を", ["wi"] = "うぃ", ["we"] = "うぇ",

        ["ga"] = "が", ["gi"] = "ぎ", ["gu"] = "ぐ", ["ge"] = "げ", ["go"] = "ご",
        ["gya"] = "ぎゃ", ["gyu"] = "ぎゅ", ["gyo"] = "ぎょ",

        ["za"] = "ざ", ["zi"] = "じ", ["ji"] = "じ", ["zu"] = "ず", ["ze"] = "ぜ", ["zo"] = "ぞ",
        ["ja"] = "じゃ", ["ju"] = "じゅ", ["jo"] = "じょ",
        ["zya"] = "じゃ", ["zyu"] = "じゅ", ["zyo"] = "じょ",

        ["da"] = "だ", ["di"] = "ぢ", ["du"] = "づ", ["de"] = "で", ["do"] = "ど",

        ["ba"] = "ば", ["bi"] = "び", ["bu"] = "ぶ", ["be"] = "べ", ["bo"] = "ぼ",
        ["bya"] = "びゃ", ["byu"] = "びゅ", ["byo"] = "びょ",

        ["pa"] = "ぱ", ["pi"] = "ぴ", ["pu"] = "ぷ", ["pe"] = "ぺ", ["po"] = "ぽ",
        ["pya"] = "ぴゃ", ["pyu"] = "ぴゅ", ["pyo"] = "ぴょ",

        ["-"] = "ー",
    };
}
