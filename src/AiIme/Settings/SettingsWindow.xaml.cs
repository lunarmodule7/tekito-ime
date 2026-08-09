using System.Collections.ObjectModel;
using System.Windows.Controls;
using AiIme.Ai;
using AiIme.Dictionary;
using AiIme.Learning;
using AiIme.Security;
using AiIme.Usage;

namespace AiIme.Settings;

public partial class SettingsWindow : System.Windows.Window
{
    private readonly AppSettings _settings;
    private readonly UsageTracker _usageTracker;
    private readonly ObservableCollection<UserDictionaryEntry> _dictionaryEntries = [];

    public SettingsWindow(AppSettings settings, UsageTracker usageTracker)
    {
        InitializeComponent();
        _settings = settings;
        _usageTracker = usageTracker;

        DictionaryGrid.ItemsSource = _dictionaryEntries;

        LoadFromSettings(_settings);
        RefreshApiKeyStatus();
        RefreshUsageSummary();
        RefreshDictionary();
        RefreshLearningHistoryCount();
        RefreshPrivacyText();
    }

    // 引数でソースを取れるようにしているのは「初期値に戻す」がキャンセル可能であるべきため
    // (押した瞬間に_settingsを書き換えると、その後キャンセルしても元に戻らなくなる)。
    // 「初期値に戻す」はUIの表示だけを既定値にし、実際に_settingsへ反映するのはOK押下時のみ。
    private void LoadFromSettings(AppSettings source)
    {
        ModCtrl.IsChecked = source.HotkeyModifiers.Contains("Ctrl");
        ModAlt.IsChecked = source.HotkeyModifiers.Contains("Alt");
        ModShift.IsChecked = source.HotkeyModifiers.Contains("Shift");
        ModWin.IsChecked = source.HotkeyModifiers.Contains("Win");
        HotkeyKeyBox.Text = source.HotkeyKey;

        SelectComboBoxByContent(PunctuationComboBox, source.PunctuationStyle);
        SelectComboBoxByContent(SymbolComboBox, source.SymbolStyle);
        SelectComboBoxByContent(SpaceWidthComboBox, source.SpaceWidth);
        SelectComboBoxByContent(PanelPositionComboBox, source.PanelPosition);
        SelectComboBoxByContent(TonePresetComboBox, source.TonePreset);

        var provider = AiProviderExtensions.Parse(source.Provider);
        SelectComboBoxByTag(ProviderComboBox, provider.ToString());
        PopulateModelComboBox(provider, source.Model);

        LearningEnabledCheckBox.IsChecked = source.LearningEnabled;
        AutoAlphanumericCheckBox.IsChecked = source.AutoAlphanumeric;
        PunctuationConversionCheckBox.IsChecked = source.PunctuationConversionEnabled;
        StartWithWindowsCheckBox.IsChecked = source.StartWithWindows;

        SelectComboBoxByContent(KatakanaWidthComboBox, source.KatakanaWidth);
        SelectComboBoxByContent(AlphabetWidthComboBox, source.AlphabetWidth);
        SelectComboBoxByContent(NumberWidthComboBox, source.NumberWidth);
        SelectComboBoxByContent(BracketWidthComboBox, source.BracketWidth);
        SelectComboBoxByContent(QuoteWidthComboBox, source.QuoteWidth);
        SelectComboBoxByContent(ColonWidthComboBox, source.ColonWidth);
        SelectComboBoxByContent(OtherSymbolWidthComboBox, source.OtherSymbolWidth);

        RefreshPrivacyText();
    }

    private static void SelectComboBoxByContent(System.Windows.Controls.ComboBox comboBox, string value)
    {
        foreach (var item in comboBox.Items.OfType<ComboBoxItem>())
        {
            if (Equals(item.Content, value))
            {
                comboBox.SelectedItem = item;
                return;
            }
        }

        comboBox.SelectedIndex = 0;
    }

    private static void SelectComboBoxByTag(System.Windows.Controls.ComboBox comboBox, string tag)
    {
        foreach (var item in comboBox.Items.OfType<ComboBoxItem>())
        {
            if (Equals(item.Tag, tag))
            {
                comboBox.SelectedItem = item;
                return;
            }
        }

        comboBox.SelectedIndex = 0;
    }

    private void ProviderComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // プロバイダを切り替えたら、モデル一覧もそのプロバイダのものへ差し替える
        // (既定モデルを選択。ユーザーが手で選び直した既存モデルは引き継がない)。
        PopulateModelComboBox(CurrentProviderSelection(), preferredModelId: null);
        RefreshPrivacyText();
    }

    private void RefreshPrivacyText()
    {
        var providerLabel = CurrentProviderSelection() == AiProvider.Claude
            ? "Anthropic の Claude API"
            : "OpenAI の API";
        PrivacyProviderText.Text =
            $"変換対象のテキストは {providerLabel} へ送信されます。" +
            "学習機能を有効にした場合、変換ペアはこの端末内にのみ保存され、外部へは送信されません。" +
            "テレメトリは収集していません。";
    }

    private AiProvider CurrentProviderSelection() =>
        ProviderComboBox.SelectedItem is ComboBoxItem { Tag: string tag }
            ? AiProviderExtensions.Parse(tag)
            : AiProvider.Claude;

    private void PopulateModelComboBox(AiProvider provider, string? preferredModelId)
    {
        ModelComboBox.Items.Clear();
        foreach (var option in AiModelCatalog.GetModels(provider))
        {
            ModelComboBox.Items.Add(new ComboBoxItem { Content = option.DisplayName, Tag = option.Id });
        }

        var targetModel = preferredModelId is not null && AiModelCatalog.BelongsTo(provider, preferredModelId)
            ? preferredModelId
            : AiModelCatalog.GetDefaultModel(provider);

        SelectComboBoxByTag(ModelComboBox, targetModel);
    }

    private void RefreshApiKeyStatus()
    {
        ClaudeApiKeyStatusText.Text = FormatKeyStatus(CredentialStore.LoadApiKey(AiProvider.Claude));
        OpenAiApiKeyStatusText.Text = FormatKeyStatus(CredentialStore.LoadApiKey(AiProvider.OpenAi));
    }

    private static string FormatKeyStatus(string? existing) => existing is { Length: > 0 }
        ? $"登録済み (末尾: ...{existing[^Math.Min(4, existing.Length)..]})"
        : "未登録";

    private void RefreshUsageSummary()
    {
        var usage = _usageTracker.CurrentMonth;
        UsageSummaryText.Text =
            $"リクエスト数: {usage.RequestCount} 件\n" +
            $"入力トークン: {usage.InputTokens:N0} / 出力トークン: {usage.OutputTokens:N0}\n" +
            $"概算コスト: ${usage.EstimatedCostUsd:0.0000}";
    }

    private void RefreshDictionary()
    {
        _dictionaryEntries.Clear();
        foreach (var entry in UserDictionaryStore.GetAll())
        {
            _dictionaryEntries.Add(entry);
        }
    }

    private void RefreshLearningHistoryCount()
    {
        LearningHistoryCountText.Text = $"保存件数: {LearningHistoryStore.Count()} 件";
    }

    private void DictAddButton_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        var reading = DictReadingBox.Text.Trim();
        var surface = DictSurfaceBox.Text.Trim();
        if (reading.Length == 0 || surface.Length == 0)
        {
            return;
        }

        UserDictionaryStore.Add(reading, surface);
        DictReadingBox.Clear();
        DictSurfaceBox.Clear();
        RefreshDictionary();
    }

    private void DictDeleteButton_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (DictionaryGrid.SelectedItem is UserDictionaryEntry entry)
        {
            UserDictionaryStore.Delete(entry.Id);
            RefreshDictionary();
        }
    }

    private void ClearHistoryButton_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        LearningHistoryStore.Clear();
        RefreshLearningHistoryCount();
    }

    private void OkButton_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        var modifiers = string.Join("+", new[]
        {
            ModCtrl.IsChecked == true ? "Ctrl" : null,
            ModAlt.IsChecked == true ? "Alt" : null,
            ModShift.IsChecked == true ? "Shift" : null,
            ModWin.IsChecked == true ? "Win" : null,
        }.Where(m => m is not null));

        if (modifiers.Length > 0 && HotkeyKeyBox.Text.Trim().Length > 0)
        {
            _settings.HotkeyModifiers = modifiers;
            _settings.HotkeyKey = HotkeyKeyBox.Text.Trim();
        }

        _settings.PunctuationStyle = GetComboBoxContent(PunctuationComboBox) ?? _settings.PunctuationStyle;
        _settings.SymbolStyle = GetComboBoxContent(SymbolComboBox) ?? _settings.SymbolStyle;
        _settings.SpaceWidth = GetComboBoxContent(SpaceWidthComboBox) ?? _settings.SpaceWidth;
        _settings.PanelPosition = GetComboBoxContent(PanelPositionComboBox) ?? _settings.PanelPosition;
        _settings.TonePreset = GetComboBoxContent(TonePresetComboBox) ?? _settings.TonePreset;

        _settings.Provider = CurrentProviderSelection().ToString();

        if (ModelComboBox.SelectedItem is ComboBoxItem { Tag: string model })
        {
            _settings.Model = model;
        }

        _settings.LearningEnabled = LearningEnabledCheckBox.IsChecked == true;
        _settings.AutoAlphanumeric = AutoAlphanumericCheckBox.IsChecked == true;
        _settings.PunctuationConversionEnabled = PunctuationConversionCheckBox.IsChecked == true;

        _settings.KatakanaWidth = GetComboBoxContent(KatakanaWidthComboBox) ?? _settings.KatakanaWidth;
        _settings.AlphabetWidth = GetComboBoxContent(AlphabetWidthComboBox) ?? _settings.AlphabetWidth;
        _settings.NumberWidth = GetComboBoxContent(NumberWidthComboBox) ?? _settings.NumberWidth;
        _settings.BracketWidth = GetComboBoxContent(BracketWidthComboBox) ?? _settings.BracketWidth;
        _settings.QuoteWidth = GetComboBoxContent(QuoteWidthComboBox) ?? _settings.QuoteWidth;
        _settings.ColonWidth = GetComboBoxContent(ColonWidthComboBox) ?? _settings.ColonWidth;
        _settings.OtherSymbolWidth = GetComboBoxContent(OtherSymbolWidthComboBox) ?? _settings.OtherSymbolWidth;

        var startupRequested = StartWithWindowsCheckBox.IsChecked == true;
        if (startupRequested != StartupRegistration.IsEnabled())
        {
            StartupRegistration.SetEnabled(startupRequested);
        }
        _settings.StartWithWindows = startupRequested;

        if (ClaudeApiKeyBox.Password.Length > 0)
        {
            CredentialStore.SaveApiKey(AiProvider.Claude, ClaudeApiKeyBox.Password);
            ClaudeApiKeyBox.Clear();
        }

        if (OpenAiApiKeyBox.Password.Length > 0)
        {
            CredentialStore.SaveApiKey(AiProvider.OpenAi, OpenAiApiKeyBox.Password);
            OpenAiApiKeyBox.Clear();
        }

        SettingsStore.Save(_settings);
        RefreshApiKeyStatus();
        Close();
    }

    private static string? GetComboBoxContent(System.Windows.Controls.ComboBox comboBox) =>
        (comboBox.SelectedItem as ComboBoxItem)?.Content as string;

    private void ResetButton_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        // ここでは_settingsを直接書き換えない(UI表示のみ既定値にする)。実際に確定させるのは
        // OKボタンを押した時。これによりリセット後でもキャンセルすれば変更前の状態に戻せる。
        LoadFromSettings(new AppSettings());
    }

    private void CancelButton_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        Close();
    }
}
