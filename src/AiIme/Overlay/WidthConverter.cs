using AiIme.Settings;

namespace AiIme.Overlay;

/// <summary>
/// AIの変換結果に対して、カタカナ・アルファベット・数字・記号の全角/半角を設定通りに
/// 強制するポスト処理。プロンプトで指示するだけではAIが確実に守るとは限らない
/// (LLMの限界)ため、決定的な文字マッピングで確実に反映する。
/// AIがどちらの幅で出力してきても、設定に合わせて正規化する(双方向対応)。
/// 設定が「学習」の場合は固定幅を強制せず、AIの出力(および学習履歴のfew-shot例)による
/// 判断をそのまま尊重する(Google日本語入力の「学習」相当)。
/// </summary>
public static class WidthConverter
{
    private const int FullWidthAsciiOffset = 0xFEE0;
    private const string LearnedWidth = "学習";

    public static string Apply(string text, AppSettings settings)
    {
        text = ApplyKatakanaWidth(text, settings.KatakanaWidth);
        text = ApplyCharWidth(text, settings.AlphabetWidth, IsAsciiAlpha, IsFullWidthAlpha);
        text = ApplyCharWidth(text, settings.NumberWidth, IsAsciiDigit, IsFullWidthDigit);
        text = ApplyCharWidth(text, settings.BracketWidth, IsAsciiBracket, IsFullWidthBracket);
        text = ApplyCharWidth(text, settings.QuoteWidth, IsAsciiQuote, IsFullWidthQuote);
        text = ApplyCharWidth(text, settings.ColonWidth, IsAsciiColon, IsFullWidthColon);
        text = ApplyCharWidth(text, settings.OtherSymbolWidth, IsAsciiOtherSymbol, IsFullWidthOtherSymbol);
        return text;
    }

    private static string ApplyCharWidth(string text, string widthSetting, Func<char, bool> isHalf, Func<char, bool> isFull)
    {
        if (widthSetting == LearnedWidth)
        {
            return text;
        }

        var toFullWidth = widthSetting == "全角";
        var chars = text.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            if (toFullWidth && isHalf(c))
            {
                chars[i] = (char)(c + FullWidthAsciiOffset);
            }
            else if (!toFullWidth && isFull(c))
            {
                chars[i] = (char)(c - FullWidthAsciiOffset);
            }
        }

        return new string(chars);
    }

    private static bool IsAsciiAlpha(char c) => c is >= 'A' and <= 'Z' or >= 'a' and <= 'z';
    private static bool IsFullWidthAlpha(char c) => c is >= 'Ａ' and <= 'Ｚ' or >= 'ａ' and <= 'ｚ';
    private static bool IsAsciiDigit(char c) => c is >= '0' and <= '9';
    private static bool IsFullWidthDigit(char c) => c is >= '０' and <= '９';

    private static bool IsFullWidthAsciiRange(char c) => c is >= '！' and <= '～';

    // 記号は句読点(,.。別設定PunctuationConversionEnabled/PunctuationStyleで扱う)と
    // かぎ括弧・中点(別設定SymbolStyleで扱う)を除き、Google日本語入力に倣って用途別に
    // 4グループへ細分化する(用途によって幅の好みが違うため、ひとまとめにしない)。
    private static readonly HashSet<char> BracketChars = "()[]{}".ToHashSet();
    private static readonly HashSet<char> QuoteChars = "'\"`".ToHashSet();
    private static readonly HashSet<char> ColonChars = ";:".ToHashSet();
    private static readonly HashSet<char> OtherSymbolChars = "!#$%&*+-/<=>?@\\^_|~".ToHashSet();

    private static bool IsAsciiBracket(char c) => BracketChars.Contains(c);
    private static bool IsFullWidthBracket(char c) => IsFullWidthAsciiRange(c) && BracketChars.Contains((char)(c - FullWidthAsciiOffset));

    private static bool IsAsciiQuote(char c) => QuoteChars.Contains(c);
    private static bool IsFullWidthQuote(char c) => IsFullWidthAsciiRange(c) && QuoteChars.Contains((char)(c - FullWidthAsciiOffset));

    private static bool IsAsciiColon(char c) => ColonChars.Contains(c);
    private static bool IsFullWidthColon(char c) => IsFullWidthAsciiRange(c) && ColonChars.Contains((char)(c - FullWidthAsciiOffset));

    private static bool IsAsciiOtherSymbol(char c) => OtherSymbolChars.Contains(c);
    private static bool IsFullWidthOtherSymbol(char c) => IsFullWidthAsciiRange(c) && OtherSymbolChars.Contains((char)(c - FullWidthAsciiOffset));

    private static string ApplyKatakanaWidth(string text, string widthSetting)
    {
        if (widthSetting == LearnedWidth)
        {
            return text;
        }

        if (widthSetting == "全角")
        {
            var result = new System.Text.StringBuilder(text.Length);
            var i = 0;
            while (i < text.Length)
            {
                if (i + 1 < text.Length && HalfToFullKatakana.TryGetValue(text.Substring(i, 2), out var combined))
                {
                    result.Append(combined);
                    i += 2;
                    continue;
                }

                if (HalfToFullKatakana.TryGetValue(text[i].ToString(), out var single))
                {
                    result.Append(single);
                    i += 1;
                    continue;
                }

                result.Append(text[i]);
                i += 1;
            }

            return result.ToString();
        }
        else
        {
            var result = new System.Text.StringBuilder(text.Length);
            foreach (var c in text)
            {
                result.Append(FullToHalfKatakana.TryGetValue(c, out var half) ? half : c.ToString());
            }

            return result.ToString();
        }
    }

    // 半角カタカナ(1〜2文字。濁点/半濁点は結合して1文字の全角カタカナになる)→全角カタカナ。
    private static readonly Dictionary<string, string> HalfToFullKatakana = new()
    {
        ["ｱ"] = "ア", ["ｲ"] = "イ", ["ｳ"] = "ウ", ["ｴ"] = "エ", ["ｵ"] = "オ",
        ["ｶ"] = "カ", ["ｷ"] = "キ", ["ｸ"] = "ク", ["ｹ"] = "ケ", ["ｺ"] = "コ",
        ["ｻ"] = "サ", ["ｼ"] = "シ", ["ｽ"] = "ス", ["ｾ"] = "セ", ["ｿ"] = "ソ",
        ["ﾀ"] = "タ", ["ﾁ"] = "チ", ["ﾂ"] = "ツ", ["ﾃ"] = "テ", ["ﾄ"] = "ト",
        ["ﾅ"] = "ナ", ["ﾆ"] = "ニ", ["ﾇ"] = "ヌ", ["ﾈ"] = "ネ", ["ﾉ"] = "ノ",
        ["ﾊ"] = "ハ", ["ﾋ"] = "ヒ", ["ﾌ"] = "フ", ["ﾍ"] = "ヘ", ["ﾎ"] = "ホ",
        ["ﾏ"] = "マ", ["ﾐ"] = "ミ", ["ﾑ"] = "ム", ["ﾒ"] = "メ", ["ﾓ"] = "モ",
        ["ﾔ"] = "ヤ", ["ﾕ"] = "ユ", ["ﾖ"] = "ヨ",
        ["ﾗ"] = "ラ", ["ﾘ"] = "リ", ["ﾙ"] = "ル", ["ﾚ"] = "レ", ["ﾛ"] = "ロ",
        ["ﾜ"] = "ワ", ["ｦ"] = "ヲ", ["ﾝ"] = "ン",
        ["ｧ"] = "ァ", ["ｨ"] = "ィ", ["ｩ"] = "ゥ", ["ｪ"] = "ェ", ["ｫ"] = "ォ",
        ["ｬ"] = "ャ", ["ｭ"] = "ュ", ["ｮ"] = "ョ", ["ｯ"] = "ッ",
        ["ｰ"] = "ー",
        ["ｶﾞ"] = "ガ", ["ｷﾞ"] = "ギ", ["ｸﾞ"] = "グ", ["ｹﾞ"] = "ゲ", ["ｺﾞ"] = "ゴ",
        ["ｻﾞ"] = "ザ", ["ｼﾞ"] = "ジ", ["ｽﾞ"] = "ズ", ["ｾﾞ"] = "ゼ", ["ｿﾞ"] = "ゾ",
        ["ﾀﾞ"] = "ダ", ["ﾁﾞ"] = "ヂ", ["ﾂﾞ"] = "ヅ", ["ﾃﾞ"] = "デ", ["ﾄﾞ"] = "ド",
        ["ﾊﾞ"] = "バ", ["ﾋﾞ"] = "ビ", ["ﾌﾞ"] = "ブ", ["ﾍﾞ"] = "ベ", ["ﾎﾞ"] = "ボ",
        ["ｳﾞ"] = "ヴ",
        ["ﾊﾟ"] = "パ", ["ﾋﾟ"] = "ピ", ["ﾌﾟ"] = "プ", ["ﾍﾟ"] = "ペ", ["ﾎﾟ"] = "ポ",
    };

    // 全角カタカナ(1文字)→半角カタカナ(濁点/半濁点付きは2文字に分解)。上記の逆引き。
    private static readonly Dictionary<char, string> FullToHalfKatakana =
        HalfToFullKatakana.ToDictionary(kv => kv.Value[0], kv => kv.Key);
}
