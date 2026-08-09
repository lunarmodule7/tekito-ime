namespace AiIme.Settings;

public sealed class AppSettings
{
    // Win+Space and Ctrl+Alt+Space were both found already registered by other software
    // during scaffolding (see HotkeySpec.Default). Ctrl+Shift+Space tested free.
    public string HotkeyModifiers { get; set; } = "Ctrl+Shift";
    public string HotkeyKey { get; set; } = "Space";

    /// <summary>利用するAIプロバイダ: "Claude" または "OpenAi"(<see cref="Ai.AiProvider"/>参照)。</summary>
    public string Provider { get; set; } = "Claude";
    public string Model { get; set; } = "claude-sonnet-5";
    public string PunctuationStyle { get; set; } = "、。";
    public string SymbolStyle { get; set; } = "「」・";
    public string SpaceWidth { get; set; } = "半角";
    public string TonePreset { get; set; } = "丁寧語";
    public bool AutoAlphanumeric { get; set; } = true;
    public bool PunctuationConversionEnabled { get; set; } = true;
    public bool LearningEnabled { get; set; } = true;
    public bool StartWithWindows { get; set; }

    /// <summary>変換結果内の各文字種の全角/半角(設計書§5、Google日本語入力の「全角・半角」相当)。
    /// 記号は句読点(,.)・かぎ括弧/中点(SymbolStyle)を除き、Google日本語入力に倣って
    /// かっこ・引用符・区切り記号・その他に細分化している(用途によって幅の好みが違うため)。</summary>
    public string KatakanaWidth { get; set; } = "全角";
    public string AlphabetWidth { get; set; } = "半角";
    public string NumberWidth { get; set; } = "半角";
    public string BracketWidth { get; set; } = "半角";
    public string QuoteWidth { get; set; } = "半角";
    public string ColonWidth { get; set; } = "半角";
    public string OtherSymbolWidth { get; set; } = "半角";

    /// <summary>パネルの表示位置(設計書§5): "カーソル付近" / "画面中央"。</summary>
    public string PanelPosition { get; set; } = "カーソル付近";
}
