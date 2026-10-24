using System.IO;
using System.Net.Http;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using GhostEdit.App.Configuration;
using GhostEdit.App.Platform;
using GhostEdit.Core.Configuration;
using GhostEdit.Core.Corrections;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using ComboBox = System.Windows.Controls.ComboBox;
using ContentControl = System.Windows.Controls.ContentControl;
using Control = System.Windows.Controls.Control;
using Image = System.Windows.Controls.Image;
using ToggleButton = System.Windows.Controls.Primitives.ToggleButton;
using Brush = System.Windows.Media.Brush;
using TextBox = System.Windows.Controls.TextBox;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using RelativeSource = System.Windows.Data.RelativeSource;

namespace GhostEdit.App.Views;

public sealed class SettingsWindow : Window
{
    private readonly SettingsStore _store;
    private readonly GlobalHotkeyService _hotkeyService;
    private readonly Action<UserSettings> _onSaved;
    private readonly ApplicationOperationRegistry _operationRegistry;
    private readonly bool _previewOnly;
    private UserSettings _currentSettings;
    private readonly ContentControl _pageHost = new();
    private readonly TextBox _endpoint = new();
    private readonly ComboBox _model = new() { IsEditable = true, IsTextSearchEnabled = true };
    private readonly PasswordBox _apiKey = new();
    private readonly TextBox _hotkeyField = new();
    private readonly TextBox _customPrompt = new();
    private readonly ComboBox _targetLanguage = new();
    private readonly ComboBox _tonePreset = new();
    private readonly ComboBox _timeout = new();
    private readonly CheckBox _launchAtStartup = new();
    private readonly CheckBox _playSound = new();
    private readonly CheckBox _notifyOnSuccess = new();
    private readonly CheckBox _diagnosticLogging = new();
    private readonly Slider _opacitySlider = new();
    private readonly TextBlock _opacityValue = new();
    private readonly TextBlock _keyStatus = new();
    private readonly TextBlock _status = new();
    private readonly Border _opacityPreview = new();
    private readonly TextBlock _opacityPreviewText = new();
    private readonly ComboBox _serviceSelector = new();
    private readonly ComboBox _providerPicker = new();
    private readonly ComboBox _newProviderPicker = new();
    private readonly TextBox _serviceName = new();
    private readonly TextBox _executablePath = new();
    private readonly CheckBox _useAsDefault = new();
    private readonly TextBlock _modelHint = new();
    private readonly Button _refreshModels = new();
    private readonly Button _testConnection = new();
    private Button? _addServiceButton;
    private Button? _saveButton;
    private readonly TextBlock _connectionStatus = new();
    private List<AiServiceProfile> _workingProfiles = [];
    private string _workingDefaultServiceId = "";
    private string? _editingProfileId;
    private bool _loadingServiceControls;
    private bool _serviceBusy;
    private bool _windowClosed;
    private readonly CancellationTokenSource _windowLifetime = new();
    private CancellationTokenSource? _serviceOperationCancellation;
    private FrameworkElement? _endpointSettingRow;
    private FrameworkElement? _keySettingRow;
    private FrameworkElement? _executableSettingRow;
    private readonly Dictionary<string, Button> _navigation = new(StringComparer.Ordinal);
    private readonly Dictionary<string, FrameworkElement> _pages = new(StringComparer.Ordinal);
    private readonly Brush _windowBrush;
    private readonly Brush _cardBrush;
    private readonly Brush _hoverBrush;
    private readonly Brush _inputBrush;
    private readonly Brush _accentSoftBrush;
    private readonly Brush _accentForegroundBrush;
    private readonly Brush _textBrush;
    private readonly Brush _mutedBrush;
    private readonly Brush _lineBrush;
    private readonly Brush _accentBrush;
    private uint _modifiers;
    private uint _virtualKey;
    private string _activePage = "general";

    public SettingsWindow(SettingsStore store, GlobalHotkeyService hotkey, UserSettings settings, Action<UserSettings> onSaved,
        bool previewOnly = false, ApplicationOperationRegistry? operationRegistry = null)
    {
        _store = store;
        _hotkeyService = hotkey;
        _onSaved = onSaved;
        _operationRegistry = operationRegistry ?? new ApplicationOperationRegistry();
        _previewOnly = previewOnly;
        _currentSettings = SettingsStore.Normalize(settings);
        _workingProfiles = _currentSettings.AiServices.ToList();
        _workingDefaultServiceId = _currentSettings.DefaultServiceId;
        _modifiers = settings.HotkeyModifiers;
        _virtualKey = settings.HotkeyVirtualKey;
        Closed += (_, _) =>
        {
            _windowClosed = true;
            _windowLifetime.Cancel();
            _serviceOperationCancellation?.Cancel();
        };

        var dark = IsDarkMode();
        _windowBrush = Brush(dark ? "#1A1A1E" : "#F4F4F6");
        _cardBrush = Brush(dark ? "#232327" : "#FFFFFF");
        _hoverBrush = Brush(dark ? "#36363D" : "#F4F4F7");
        _inputBrush = _cardBrush;
        _accentSoftBrush = Brush(dark ? "#2B2C47" : "#EEEDFD");
        _accentForegroundBrush = Brush(dark ? "#14142A" : "#FFFFFF");
        _textBrush = Brush(dark ? "#EDEDF1" : "#1C1C21");
        _mutedBrush = Brush(dark ? "#8B8B94" : "#85858D");
        _lineBrush = Brush(dark ? "#333339" : "#E3E3E8");
        _accentBrush = Brush(dark ? "#A5B4FC" : "#4F46E5");

        Title = "GhostEdit Settings";
        Icon = LoadGhostImage();
        Width = 900;
        Height = 640;
        MinWidth = 760;
        MinHeight = 540;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = _windowBrush;
        Foreground = _textBrush;
        FontFamily = new System.Windows.Media.FontFamily("Segoe UI");
        FontSize = 13;

        InitializeFields(_currentSettings);
        var root = new Grid { Margin = new Thickness(16) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var heading = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(2, 0, 0, 12) };
        heading.Children.Add(new Image { Source = LoadGhostImage(), Width = 30, Height = 30, Stretch = System.Windows.Media.Stretch.Uniform, Margin = new Thickness(0, 1, 10, 0) });
        var headingCopy = new StackPanel { VerticalAlignment = System.Windows.VerticalAlignment.Center };
        headingCopy.Children.Add(new TextBlock { Text = "Settings", FontSize = 21, FontWeight = FontWeights.SemiBold, Foreground = _textBrush });
        headingCopy.Children.Add(new TextBlock { Text = "Tune GhostEdit to fit your writing workflow.", Margin = new Thickness(0, 2, 0, 0), Foreground = _mutedBrush, FontSize = 12 });
        heading.Children.Add(headingCopy);
        root.Children.Add(heading);

        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(172) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.Children.Add(BuildNavigation());
        Grid.SetColumn(_pageHost, 1);
        _pageHost.Margin = new Thickness(16, 0, 0, 0);
        body.Children.Add(_pageHost);
        Grid.SetRow(body, 1);
        root.Children.Add(body);

        var footer = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _status.VerticalAlignment = System.Windows.VerticalAlignment.Center;
        _status.Foreground = _mutedBrush;
        footer.Children.Add(_status);
        var save = MakeButton("Save changes", primary: true);
        _saveButton = save;
        save.MinWidth = 132;
        save.IsEnabled = !_previewOnly;
        if (_previewOnly)
        {
            save.Content = "Preview only";
            _status.Text = "Developer preview: settings are read-only and will not be saved.";
        }
        save.Click += (_, _) => SaveSettings();
        Grid.SetColumn(save, 1);
        footer.Children.Add(save);
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);
        Content = root;

        BuildPages();
        if (_workingProfiles.Count > 0)
            SelectProfileInList(_workingProfiles.FirstOrDefault(p => p.Id == _currentSettings.DefaultServiceId)?.Id ?? _workingProfiles[0].Id);
        else ShowServiceProfile(null);
        SelectPage("general", animate: false);
    }

    private void InitializeFields(UserSettings settings)
    {
        _endpoint.Text = "";
        _model.Text = "";
        _apiKey.Password = "";
        _keyStatus.TextWrapping = TextWrapping.Wrap;
        _hotkeyField.Text = GlobalHotkeyService.Format(_modifiers, _virtualKey);
        _hotkeyField.IsReadOnly = true;
        _hotkeyField.PreviewKeyDown += CaptureHotkey;

        foreach (var item in SettingsOptions.Languages)
            _targetLanguage.Items.Add(new ComboBoxItem { Content = item.Value, Tag = item.Key });
        SelectComboValue(_targetLanguage, settings.TargetLanguage);
        foreach (var item in SettingsOptions.TonePresets)
            _tonePreset.Items.Add(new ComboBoxItem { Content = item.Value, Tag = item.Key });
        SelectComboValue(_tonePreset, settings.TonePreset);
        foreach (var seconds in new[] { 10, 15, 20, 30, 45, 60, 90, 120 })
            _timeout.Items.Add(new ComboBoxItem { Content = $"{seconds} seconds", Tag = seconds });
        SelectComboValue(_timeout, settings.RequestTimeoutSeconds);

        _launchAtStartup.IsChecked = settings.LaunchAtStartup;
        _playSound.IsChecked = settings.PlaySoundOnSuccess;
        _notifyOnSuccess.IsChecked = settings.NotifyOnSuccess;
        _diagnosticLogging.IsChecked = settings.DiagnosticLogging;
        _opacitySlider.Minimum = 0.15;
        _opacitySlider.Maximum = 1;
        _opacitySlider.TickFrequency = 0.05;
        _opacitySlider.IsSnapToTickEnabled = true;
        _opacitySlider.Value = settings.FloaterOpacity;
        _opacitySlider.ValueChanged += (_, _) => UpdateOpacityPreview();
        UpdateOpacityPreview();
        _customPrompt.Text = settings.CustomPrompt;
        _customPrompt.MaxLength = 4000;
        _keyStatus.TextWrapping = TextWrapping.Wrap;
        foreach (var definition in AiServiceCatalog.All)
        {
            _providerPicker.Items.Add(new ComboBoxItem { Content = ProviderIdentity(definition.Id, definition.Name), Tag = definition.Id });
            _newProviderPicker.Items.Add(new ComboBoxItem { Content = ProviderIdentity(definition.Id, definition.Name), Tag = definition.Id });
        }
        SelectComboValue(_newProviderPicker, "custom-openai");
        _serviceSelector.SelectionChanged += (_, _) => SelectServiceProfile();
        _providerPicker.SelectionChanged += (_, _) => ProviderChanged();
        _useAsDefault.Checked += (_, _) =>
        {
            if (!_loadingServiceControls && _editingProfileId is not null)
                _workingDefaultServiceId = AiServiceProfileOperations.UpdateDefault(
                    _workingDefaultServiceId, _workingProfiles, _editingProfileId, isChecked: true);
        };
        _useAsDefault.Unchecked += (_, _) =>
        {
            if (_loadingServiceControls || _editingProfileId is null) return;
            _workingDefaultServiceId = AiServiceProfileOperations.UpdateDefault(
                _workingDefaultServiceId, _workingProfiles, _editingProfileId, isChecked: false);
        };
    }

    private FrameworkElement BuildNavigation()
    {
        var nav = new StackPanel { Margin = new Thickness(0, 2, 0, 0) };
        var items = new (string Id, string Name, string Glyph)[]
        {
            ("general", "General", "\uE713"),
            ("service", "AI service", "\uE945"),
            ("shortcut", "Shortcut", "\uE765"),
            ("behavior", "Behavior", "\uE7F4"),
            ("advanced", "Advanced", "\uE712"),
        };
        foreach (var item in items)
        {
            var button = new Button
            {
                Content = NavigationContent(item.Glyph, item.Name),
                Height = 38,
                HorizontalContentAlignment = System.Windows.HorizontalAlignment.Stretch,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 0, 8, 4),
                Padding = new Thickness(10, 0, 9, 0),
                Foreground = _mutedBrush,
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand,
                Tag = item.Id,
                ToolTip = item.Name,
            };
            button.Template = RoundedButtonTemplate(8);
            button.Click += (_, _) => SelectPage(item.Id, animate: true);
            _navigation[item.Id] = button;
            nav.Children.Add(button);
        }
        var divider = new Border { Height = 1, Background = _lineBrush, Margin = new Thickness(0, 14, 16, 13) };
        nav.Children.Add(divider);
        var brand = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0) };
        brand.Children.Add(new Image { Source = LoadGhostImage(), Width = 19, Height = 19, Stretch = System.Windows.Media.Stretch.Uniform, Margin = new Thickness(0, 0, 6, 0) });
        brand.Children.Add(new TextBlock { Text = "GhostEdit · Windows", FontSize = 10.5, Foreground = _mutedBrush, VerticalAlignment = System.Windows.VerticalAlignment.Center });
        nav.Children.Add(brand);
        return nav;
    }

    private UIElement NavigationContent(string glyph, string title)
    {
        var row = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = System.Windows.VerticalAlignment.Center };
        row.Children.Add(new TextBlock
        {
            Text = glyph,
            FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"),
            FontSize = 15,
            Width = 25,
            VerticalAlignment = System.Windows.VerticalAlignment.Center,
        });
        row.Children.Add(new TextBlock { Text = title, VerticalAlignment = System.Windows.VerticalAlignment.Center });
        return row;
    }

    private void BuildPages()
    {
        _pages["general"] = BuildPage("General", "Choose the language and tone GhostEdit uses when editing your text.",
            MakeCard("Writing preferences", "These options are included in the correction request.",
                SettingRow("Target language", "Auto keeps the language you wrote in. Choose another language to translate and correct.", _targetLanguage),
                SettingRow("Tone", "Keep your voice, or choose a writing style.", _tonePreset)));

        var addProvider = new Grid();
        addProvider.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        addProvider.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        addProvider.Children.Add(StyleCombo(_newProviderPicker));
        var addService = MakeButton("Add service", primary: false);
        _addServiceButton = addService;
        addService.Margin = new Thickness(0, 8, 0, 0);
        addService.HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch;
        addService.Click += (_, _) => AddServiceProfile();
        Grid.SetRow(addService, 1);
        addProvider.Children.Add(addService);
        var profilePicker = SettingRow("Configured services", "Choose the default service or add another profile.", _serviceSelector);
        _refreshModels.Content = "Refresh models";
        _refreshModels.Padding = new Thickness(10, 6, 10, 6);
        StyleButton(_refreshModels, primary: false);
        _refreshModels.Click += async (_, _) => await RefreshModelsAsync();
        var modelEditor = new StackPanel();
        modelEditor.Children.Add(StyleCombo(_model));
        _modelHint.Foreground = _mutedBrush;
        _modelHint.FontSize = 11;
        _modelHint.Margin = new Thickness(0, 5, 0, 0);
        modelEditor.Children.Add(_modelHint);
        _refreshModels.Margin = new Thickness(0, 6, 0, 0);
        modelEditor.Children.Add(_refreshModels);
        var connectionEditor = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        _testConnection.Content = "Test connection";
        _testConnection.Padding = new Thickness(10, 6, 10, 6);
        StyleButton(_testConnection, primary: true);
        _testConnection.Click += async (_, _) => await TestConnectionAsync();
        connectionEditor.Children.Add(_testConnection);
        _connectionStatus.Text = "Not tested";
        _connectionStatus.Foreground = _mutedBrush;
        _connectionStatus.VerticalAlignment = System.Windows.VerticalAlignment.Center;
        _connectionStatus.Margin = new Thickness(12, 0, 0, 0);
        connectionEditor.Children.Add(_connectionStatus);
        _endpointSettingRow = SettingRow("Endpoint", "Shown for services that accept a custom endpoint.", StyleInput(_endpoint));
        _keySettingRow = SettingRow("API key", "Required only by services that use an API key.", StylePassword(_apiKey));
        _executableSettingRow = SettingRow("Executable path", "Optional explicit CLI executable path; blank uses PATH discovery.", StyleInput(_executablePath));
        _pages["service"] = BuildPage("AI service", "Configure one or more correction providers. Only the selected default is used by the shortcut.",
            MakeCard("Provider profiles", "API keys are protected for this Windows account and never read back into the UI.",
                profilePicker,
                SettingRow("New provider type", "Choose a type, then add it as a separate profile. Custom OpenAI-compatible is selected initially.", addProvider),
                SettingRow("Provider type", "Change the selected profile's service protocol.", StyleCombo(_providerPicker)),
                SettingRow("Name", "A label shown in the service list.", StyleInput(_serviceName)),
                _endpointSettingRow,
                SettingRow("Model", "Select a suggestion or enter a model identifier.", modelEditor),
                _executableSettingRow,
                _keySettingRow,
                SettingRow("Key status", "Saved keys are never displayed again.", _keyStatus),
                SettingRow("Connection", "Sends a short synthetic correction only when you click Test connection.", connectionEditor),
                SettingRow("Default service", "Use this provider for the global correction shortcut.", _useAsDefault)));

        _pages["shortcut"] = BuildPage("Shortcut", "Select text in another app, then use this global shortcut.",
            MakeCard("Correction shortcut", "A shortcut conflict leaves the previous binding active.",
                SettingRow("Global shortcut", "Click the field and press a key combination with at least one modifier.", StyleInput(_hotkeyField))));

        _pages["behavior"] = BuildPage("Behavior", "Control how GhostEdit starts and how the floater appears.",
            MakeCard("Startup and feedback", "These options take effect after saving.",
                SettingRow("Launch at sign-in", "Start GhostEdit in the tray when you sign in to Windows.", _launchAtStartup),
                SettingRow("Completion sound", "Play a short system sound after a correction finishes.", _playSound),
                SettingRow("Completion notification", "Show a Windows tray notification when a result is ready.", _notifyOnSuccess)),
            MakeCard("Floater background", "This changes only the card background. Text and icons stay fully opaque.",
                OpacityRow(),
                PreviewRow()));

        _pages["advanced"] = BuildPage("Advanced", "Adjust request limits and optional diagnostics.",
            MakeCard("Request", "A timed-out request is discarded and shown as a failure.",
                SettingRow("Request timeout", "Maximum time to wait for the configured service.", _timeout),
                SettingRow("Custom instructions", "Additional guidance is appended to the selected tone and language contract.", PromptEditor())),
            MakeCard("Diagnostics", "Logs contain event codes and timestamps only—never selected text, keys, or model responses.",
                SettingRow("Enable diagnostic log", $"Writes safe event codes to %LOCALAPPDATA%\\GhostEdit\\logs.", _diagnosticLogging)));
    }

    private FrameworkElement BuildPage(string title, string description, params FrameworkElement[] cards)
    {
        var page = new StackPanel { Margin = new Thickness(0, 0, 8, 6) };
        page.Children.Add(new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = _textBrush });
        page.Children.Add(new TextBlock { Text = description, Foreground = _mutedBrush, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 12) });
        foreach (var card in cards)
        {
            card.Margin = new Thickness(0, 0, 0, 9);
            page.Children.Add(card);
        }
        return new ScrollViewer
        {
            Content = page,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            CanContentScroll = false,
        };
    }

    private FrameworkElement StyleCombo(ComboBox combo)
    {
        combo.Height = 32;
        combo.Padding = new Thickness(9, 4, 8, 4);
        combo.MinWidth = 160;
        combo.Background = _cardBrush;
        combo.Foreground = _textBrush;
        combo.BorderBrush = _lineBrush;
        combo.BorderThickness = new Thickness(1);
        combo.FontSize = 12.5;
        combo.Focusable = true;
        combo.PreviewMouseLeftButtonDown -= OnComboPreviewMouseLeftButtonDown;
        combo.PreviewMouseLeftButtonDown += OnComboPreviewMouseLeftButtonDown;
        combo.Template = MagpieComboTemplate();
        combo.ItemContainerStyle = MagpieComboItemStyle();
        return combo;
    }

    private static void OnComboPreviewMouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is not ComboBox combo || combo.IsEditable || !combo.IsEnabled) return;
        combo.Focus();
        combo.IsDropDownOpen = !combo.IsDropDownOpen;
        e.Handled = true;
    }

    private ControlTemplate MagpieComboTemplate()
    {
        var root = new FrameworkElementFactory(typeof(Grid));
        var chrome = new FrameworkElementFactory(typeof(Border), "Chrome");
        chrome.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        chrome.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = RelativeSource.TemplatedParent });
        chrome.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = RelativeSource.TemplatedParent });
        chrome.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = RelativeSource.TemplatedParent });
        root.AppendChild(chrome);

        var contents = new FrameworkElementFactory(typeof(Grid));
        contents.SetValue(Grid.MarginProperty, new Thickness(1));
        var selected = new FrameworkElementFactory(typeof(ContentPresenter), "SelectionPresenter");
        selected.SetBinding(ContentPresenter.ContentProperty, new System.Windows.Data.Binding("SelectionBoxItem") { RelativeSource = RelativeSource.TemplatedParent });
        selected.SetBinding(ContentPresenter.ContentTemplateProperty, new System.Windows.Data.Binding("SelectionBoxItemTemplate") { RelativeSource = RelativeSource.TemplatedParent });
        selected.SetValue(ContentPresenter.VerticalAlignmentProperty, System.Windows.VerticalAlignment.Center);
        selected.SetValue(ContentPresenter.MarginProperty, new Thickness(8, 0, 30, 0));
        contents.AppendChild(selected);

        var editable = new FrameworkElementFactory(typeof(TextBox), "PART_EditableTextBox");
        editable.SetValue(TextBox.VisibilityProperty, Visibility.Collapsed);
        editable.SetValue(TextBox.BorderThicknessProperty, new Thickness(0));
        editable.SetValue(TextBox.BackgroundProperty, System.Windows.Media.Brushes.Transparent);
        editable.SetValue(TextBox.PaddingProperty, new Thickness(7, 0, 26, 0));
        editable.SetValue(TextBox.FocusableProperty, true);
        editable.SetValue(TextBox.IsTabStopProperty, false);
        editable.SetBinding(TextBox.TextProperty, new System.Windows.Data.Binding("Text") { RelativeSource = RelativeSource.TemplatedParent, Mode = System.Windows.Data.BindingMode.TwoWay, UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged });
        editable.SetBinding(TextBox.IsReadOnlyProperty, new System.Windows.Data.Binding("IsReadOnly") { RelativeSource = RelativeSource.TemplatedParent });
        contents.AppendChild(editable);

        var toggle = new FrameworkElementFactory(typeof(System.Windows.Controls.Primitives.ToggleButton), "DropDownToggle");
        toggle.SetValue(Grid.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Right);
        toggle.SetValue(FrameworkElement.WidthProperty, 29d);
        toggle.SetValue(FrameworkElement.HeightProperty, 28d);
        toggle.SetValue(Control.FocusableProperty, false);
        toggle.SetValue(ContentControl.ContentProperty, "⌄");
        toggle.SetValue(Control.ForegroundProperty, _mutedBrush);
        toggle.SetValue(Control.BackgroundProperty, System.Windows.Media.Brushes.Transparent);
        toggle.SetValue(Control.BorderThicknessProperty, new Thickness(0));
        toggle.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty,
            new System.Windows.Data.Binding("IsDropDownOpen") { RelativeSource = RelativeSource.TemplatedParent, Mode = System.Windows.Data.BindingMode.TwoWay });
        toggle.SetValue(Control.TemplateProperty, SimpleToggleTemplate());
        contents.AppendChild(toggle);
        root.AppendChild(contents);

        var popup = new FrameworkElementFactory(typeof(System.Windows.Controls.Primitives.Popup), "PART_Popup");
        popup.SetValue(System.Windows.Controls.Primitives.Popup.PlacementProperty, System.Windows.Controls.Primitives.PlacementMode.Bottom);
        popup.SetValue(System.Windows.Controls.Primitives.Popup.AllowsTransparencyProperty, true);
        popup.SetValue(System.Windows.Controls.Primitives.Popup.FocusableProperty, false);
        popup.SetValue(System.Windows.Controls.Primitives.Popup.PopupAnimationProperty, SystemParameters.ClientAreaAnimation ? System.Windows.Controls.Primitives.PopupAnimation.Fade : System.Windows.Controls.Primitives.PopupAnimation.None);
        popup.SetBinding(System.Windows.Controls.Primitives.Popup.IsOpenProperty,
            new System.Windows.Data.Binding("IsDropDownOpen") { RelativeSource = RelativeSource.TemplatedParent, Mode = System.Windows.Data.BindingMode.TwoWay });
        popup.SetBinding(System.Windows.Controls.Primitives.Popup.PlacementTargetProperty,
            new System.Windows.Data.Binding("") { RelativeSource = RelativeSource.TemplatedParent });
        popup.SetBinding(FrameworkElement.MinWidthProperty,
            new System.Windows.Data.Binding("ActualWidth") { RelativeSource = RelativeSource.TemplatedParent });
        var listChrome = new FrameworkElementFactory(typeof(Border));
        listChrome.SetValue(Border.BackgroundProperty, _cardBrush);
        listChrome.SetValue(Border.BorderBrushProperty, _lineBrush);
        listChrome.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        listChrome.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        listChrome.SetValue(Border.PaddingProperty, new Thickness(4));
        listChrome.SetValue(Border.EffectProperty, new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 16, ShadowDepth = 3, Opacity = 0.16 });
        var scroll = new FrameworkElementFactory(typeof(ScrollViewer));
        scroll.SetValue(ScrollViewer.MaxHeightProperty, 240d);
        scroll.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto);
        scroll.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Disabled);
        var items = new FrameworkElementFactory(typeof(ItemsPresenter));
        scroll.AppendChild(items);
        listChrome.AppendChild(scroll);
        popup.AppendChild(listChrome);
        root.AppendChild(popup);

        var template = new ControlTemplate(typeof(ComboBox)) { VisualTree = root };
        var editableTrigger = new Trigger { Property = ComboBox.IsEditableProperty, Value = true };
        editableTrigger.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed, "SelectionPresenter"));
        editableTrigger.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "PART_EditableTextBox"));
        template.Triggers.Add(editableTrigger);
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, _hoverBrush, "Chrome"));
        template.Triggers.Add(hover);
        var focus = new Trigger { Property = UIElement.IsKeyboardFocusWithinProperty, Value = true };
        focus.Setters.Add(new Setter(Border.BorderBrushProperty, _accentBrush, "Chrome"));
        focus.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(1.5), "Chrome"));
        template.Triggers.Add(focus);
        var open = new Trigger { Property = ComboBox.IsDropDownOpenProperty, Value = true };
        open.Setters.Add(new Setter(Border.BorderBrushProperty, _accentBrush, "Chrome"));
        template.Triggers.Add(open);
        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.55));
        template.Triggers.Add(disabled);
        return template;
    }

    private ControlTemplate SimpleToggleTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border), "ToggleChrome");
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
        border.SetValue(Border.BackgroundProperty, System.Windows.Media.Brushes.Transparent);
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Center);
        content.SetValue(ContentPresenter.VerticalAlignmentProperty, System.Windows.VerticalAlignment.Center);
        content.SetBinding(ContentPresenter.ContentProperty, new System.Windows.Data.Binding("Content") { RelativeSource = RelativeSource.TemplatedParent });
        border.AppendChild(content);
        var template = new ControlTemplate(typeof(System.Windows.Controls.Primitives.ToggleButton)) { VisualTree = border };
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, _hoverBrush, "ToggleChrome"));
        template.Triggers.Add(hover);
        return template;
    }

    private Style MagpieComboItemStyle()
    {
        var style = new Style(typeof(ComboBoxItem));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(9, 6, 9, 6)));
        style.Setters.Add(new Setter(Control.ForegroundProperty, _textBrush));
        style.Setters.Add(new Setter(Control.BackgroundProperty, System.Windows.Media.Brushes.Transparent));
        style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, System.Windows.HorizontalAlignment.Stretch));
        style.Setters.Add(new Setter(Control.TemplateProperty, MagpieComboItemTemplate()));
        return style;
    }

    private ControlTemplate MagpieComboItemTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border), "ItemChrome");
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = RelativeSource.TemplatedParent });
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetBinding(ContentPresenter.ContentProperty, new System.Windows.Data.Binding("Content") { RelativeSource = RelativeSource.TemplatedParent });
        presenter.SetBinding(ContentPresenter.ContentTemplateProperty, new System.Windows.Data.Binding("ContentTemplate") { RelativeSource = RelativeSource.TemplatedParent });
        presenter.SetBinding(ContentPresenter.MarginProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = RelativeSource.TemplatedParent });
        border.AppendChild(presenter);
        var template = new ControlTemplate(typeof(ComboBoxItem)) { VisualTree = border };
        var hover = new Trigger { Property = ComboBoxItem.IsHighlightedProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, _hoverBrush, "ItemChrome"));
        template.Triggers.Add(hover);
        var selected = new Trigger { Property = ComboBoxItem.IsSelectedProperty, Value = true };
        selected.Setters.Add(new Setter(Border.BackgroundProperty, _accentSoftBrush, "ItemChrome"));
        template.Triggers.Add(selected);
        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.5));
        template.Triggers.Add(disabled);
        return template;
    }

    private void AddServiceProfile()
    {
        if (_loadingServiceControls || _serviceBusy) return;
        _workingProfiles = FlushSelectedProfile(_workingProfiles);
        var provider = SelectedComboTag(_newProviderPicker, "custom-openai");
        var definition = AiServiceCatalog.Get(provider);
        var profile = new AiServiceProfile
        {
            Id = Guid.NewGuid().ToString("N"),
            Provider = provider,
            Name = definition.Name,
            Endpoint = definition.DefaultEndpoint,
            Model = definition.DefaultModel,
        };
        _workingProfiles = AiServiceProfileOperations.AddIndependent(_workingProfiles, profile);
        RebuildServiceSelector(profile.Id);
        ShowServiceProfile(profile);
        _status.Text = $"Added {definition.Name}. Save changes to keep it.";
    }

    private void SelectServiceProfile()
    {
        if (_loadingServiceControls || _serviceBusy) return;
        _workingProfiles = FlushSelectedProfile(_workingProfiles);
        var id = (_serviceSelector.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        ShowServiceProfile(id is null ? null : _workingProfiles.FirstOrDefault(p => p.Id == id));
    }

    private void SelectProfileInList(string id)
    {
        RebuildServiceSelector(id);
        ShowServiceProfile(_workingProfiles.FirstOrDefault(p => p.Id == id));
    }

    private void RebuildServiceSelector(string? selectedId)
    {
        _loadingServiceControls = true;
        _serviceSelector.Items.Clear();
        foreach (var profile in _workingProfiles)
        {
            var providerName = AiServiceCatalog.Get(profile.Provider).Name;
            var displayName = string.Equals(profile.Name, providerName, StringComparison.OrdinalIgnoreCase)
                ? profile.Name
                : $"{profile.Name} · {providerName}";
            _serviceSelector.Items.Add(new ComboBoxItem
            {
                Content = ProviderIdentity(profile.Provider, displayName),
                Tag = profile.Id,
            });
        }
        _serviceSelector.SelectedItem = _serviceSelector.Items.Cast<ComboBoxItem>().FirstOrDefault(item => Equals(item.Tag?.ToString(), selectedId));
        _loadingServiceControls = false;
    }

    private void ShowServiceProfile(AiServiceProfile? profile)
    {
        _loadingServiceControls = true;
        _editingProfileId = profile?.Id;
        _editingProviderId = profile?.Provider;
        _serviceName.Text = profile?.Name ?? "";
        _endpoint.Text = profile?.Endpoint ?? "";
        _model.Items.Clear();
        if (profile is not null && AiServiceCatalog.Get(profile.Provider).StaticModels is { } modelList)
            foreach (var modelName in modelList.Split('|', StringSplitOptions.RemoveEmptyEntries))
                _model.Items.Add(new ComboBoxItem { Content = modelName, Tag = modelName });
        _model.Text = profile?.Model ?? "";
        _executablePath.Text = profile?.ExecutablePath ?? "";
        _apiKey.Clear();
        _keyStatus.Text = profile is { ProtectedApiKey.Length: > 0 }
            ? "A key is saved for this Windows account. Leave blank to keep it."
            : "No key is saved for this profile.";
        _useAsDefault.IsChecked = profile is not null && profile.Id == _workingDefaultServiceId;
        var provider = profile?.Provider ?? "custom-openai";
        SelectComboValue(_providerPicker, provider);
        UpdateServiceCapabilities(provider);
        _connectionStatus.Text = "Not tested";
        _connectionStatus.Foreground = _mutedBrush;
        _loadingServiceControls = false;
    }

    private string? _editingProviderId;

    private void ProviderChanged()
    {
        if (_loadingServiceControls || _serviceBusy) return;
        var provider = SelectedComboTag(_providerPicker, "custom-openai");
        var definition = AiServiceCatalog.Get(provider);
        if (!string.Equals(provider, _editingProviderId, StringComparison.Ordinal))
        {
            _editingProviderId = provider;
            _endpoint.Text = definition.DefaultEndpoint;
            _model.Text = definition.DefaultModel;
            _serviceName.Text = definition.Name;
            _executablePath.Clear();
            _apiKey.Clear();
            _keyStatus.Text = "Save this profile with a new key if required.";
        }
        UpdateServiceCapabilities(provider);
    }

    private void UpdateServiceCapabilities(string provider)
    {
        var definition = AiServiceCatalog.Get(provider);
        _endpointSettingRow!.Visibility = definition.UsesEndpoint ? Visibility.Visible : Visibility.Collapsed;
        _keySettingRow!.Visibility = definition.SupportsApiKey ? Visibility.Visible : Visibility.Collapsed;
        _executableSettingRow!.Visibility = definition.UsesExecutablePath ? Visibility.Visible : Visibility.Collapsed;
        _modelHint.Text = definition.ModelSource switch
        {
            "Live provider catalog" => "Refresh loads this provider’s current catalog.",
            "Refresh from running server" => "Refresh contacts the configured, already-running Ollama service; it does not start or download models.",
            "CLI discovery on explicit request" => provider == "codex"
                ? "Blank uses the Codex CLI default."
                : "Refresh reads model suggestions from the installed CLI. It does not send a correction request.",
            _ => $"Model list: {definition.ModelSource.ToLowerInvariant()}. You can enter a model name manually.",
        };
        _refreshModels.IsEnabled = !_previewOnly && definition.ModelSource is "Live provider catalog" or "Refresh from running server" or "Static suggestions" or "CLI discovery on explicit request";
    }

    private List<AiServiceProfile> FlushSelectedProfile(List<AiServiceProfile> profiles)
    {
        if (_editingProfileId is null) return profiles;
        var index = profiles.FindIndex(p => p.Id == _editingProfileId);
        if (index < 0) return profiles;
        var provider = SelectedComboTag(_providerPicker, "custom-openai");
        var previous = profiles[index];
        var updated = previous with
        {
            Provider = provider,
            Name = string.IsNullOrWhiteSpace(_serviceName.Text) ? AiServiceCatalog.Get(provider).Name : _serviceName.Text.Trim(),
            Endpoint = _endpoint.Text.Trim(),
            Model = _model.Text.Trim(),
            ExecutablePath = _executablePath.Text.Trim(),
            ProtectedApiKey = provider == previous.Provider ? previous.ProtectedApiKey : "",
        };
        if (!string.IsNullOrWhiteSpace(_apiKey.Password)) updated = _store.WithServiceApiKey(updated, _apiKey.Password);
        profiles[index] = updated;
        return profiles;
    }

    private async Task RefreshModelsAsync()
    {
        if (_serviceBusy || _windowClosed) return;
        if (_previewOnly) { _status.Text = "Model refresh is disabled in developer preview."; return; }
        var profiles = FlushSelectedProfile(_workingProfiles);
        var profile = profiles.FirstOrDefault(p => p.Id == _editingProfileId);
        if (profile is null) return;
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(_windowLifetime.Token);
        operation.CancelAfter(TimeSpan.FromSeconds(20));
        using var operationLease = _operationRegistry.Track(operation);
        _serviceOperationCancellation = operation;
        try
        {
            SetServiceBusy(true);
            _status.Text = "Loading model names…";
            using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            var names = await EasyDictModelCatalog.FetchAsync(http, profile, _store.ReadServiceApiKey(profile), operation.Token);
            if (_windowClosed) return;
            _model.Items.Clear();
            foreach (var name in names.Distinct(StringComparer.OrdinalIgnoreCase))
                _model.Items.Add(new ComboBoxItem { Content = name, Tag = name });
            _model.Text = profile.Model;
            _status.Text = names.Count == 0 ? "No models were returned. Enter a model name manually." : $"Loaded {names.Count} model names.";
        }
        catch (OperationCanceledException)
        {
            if (!_windowClosed)
                _status.Text = _windowLifetime.IsCancellationRequested ? "" : "Model list request timed out.";
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidOperationException or Easydict.TranslationService.TranslationException)
        {
            if (!_windowClosed) _status.Text = "Model list could not be loaded. Check the service configuration and try again.";
        }
        finally
        {
            if (ReferenceEquals(_serviceOperationCancellation, operation)) _serviceOperationCancellation = null;
            if (!_windowClosed)
            {
                SetServiceBusy(false);
                UpdateServiceCapabilities(SelectedComboTag(_providerPicker, "custom-openai"));
            }
        }
    }

    private async Task TestConnectionAsync()
    {
        if (_serviceBusy || _windowClosed) return;
        if (_previewOnly) { _connectionStatus.Text = "Connection tests are disabled in developer preview."; return; }
        var profiles = FlushSelectedProfile(_workingProfiles);
        var profile = profiles.FirstOrDefault(p => p.Id == _editingProfileId);
        if (profile is null) { _connectionStatus.Text = "Add this profile first."; return; }
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(_windowLifetime.Token);
        operation.CancelAfter(TimeSpan.FromSeconds(20));
        using var operationLease = _operationRegistry.Track(operation);
        _serviceOperationCancellation = operation;
        try
        {
            SetServiceBusy(true);
            _connectionStatus.Text = "Testing…";
            using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            var prompt = new CorrectionPromptOptions(
                SelectedComboTag(_targetLanguage, "auto"), SelectedComboTag(_tonePreset, "default"), _customPrompt.Text);
            var provider = EasyDictProviderFactory.Create(http, profile, _store.ReadServiceApiKey(profile), prompt, TimeSpan.FromSeconds(20));
            await provider.CorrectAsync("This sentence are only a connection test.", operation.Token);
            if (!_windowClosed)
            {
                _connectionStatus.Text = "Connected";
                _connectionStatus.Foreground = Brush("#3A9A61");
            }
        }
        catch (OperationCanceledException)
        {
            if (!_windowClosed)
            {
                _connectionStatus.Text = _windowLifetime.IsCancellationRequested ? "" : "Timed out";
                _connectionStatus.Foreground = Brush("#CF8A27");
            }
        }
        catch (Easydict.TranslationService.TranslationException ex)
        {
            if (!_windowClosed)
            {
                _connectionStatus.Text = ConnectionFailure(profile.Provider, ex);
                _connectionStatus.Foreground = Brush("#D24B4B");
            }
        }
        catch
        {
            if (!_windowClosed)
            {
                _connectionStatus.Text = "Could not connect; check the settings.";
                _connectionStatus.Foreground = Brush("#D24B4B");
            }
        }
        finally
        {
            if (ReferenceEquals(_serviceOperationCancellation, operation)) _serviceOperationCancellation = null;
            if (!_windowClosed) SetServiceBusy(false);
        }
    }

    private static string ConnectionFailure(string provider, Easydict.TranslationService.TranslationException exception)
    {
        if (provider != "codex") return "Request failed; check the endpoint, model, and credentials.";
        return exception.ErrorCode switch
        {
            Easydict.TranslationService.TranslationErrorCode.InvalidApiKey => "Codex is not signed in or its credentials are missing. Run codex login, then test again.",
            Easydict.TranslationService.TranslationErrorCode.InvalidModel => "This model is unavailable to Codex. Refresh the local model list or choose another model.",
            Easydict.TranslationService.TranslationErrorCode.RateLimited => "Codex usage limit reached. Try again later.",
            Easydict.TranslationService.TranslationErrorCode.Timeout => "Codex request timed out. Try again or increase the timeout.",
            Easydict.TranslationService.TranslationErrorCode.ServiceUnavailable when exception.Message.Contains("must be updated", StringComparison.OrdinalIgnoreCase)
                => "This Codex CLI version is not compatible. Update Codex CLI and try again.",
            Easydict.TranslationService.TranslationErrorCode.ServiceUnavailable => "Codex CLI could not start. Check the installation and executable path.",
            _ => "Codex request failed. Check the selected model and local Codex login.",
        };
    }

    private void SetServiceBusy(bool busy)
    {
        _serviceBusy = busy;
        _serviceSelector.IsEnabled = !busy;
        _providerPicker.IsEnabled = !busy;
        _newProviderPicker.IsEnabled = !busy;
        _serviceName.IsEnabled = !busy;
        _endpoint.IsEnabled = !busy;
        _model.IsEnabled = !busy;
        _executablePath.IsEnabled = !busy;
        _apiKey.IsEnabled = !busy;
        _useAsDefault.IsEnabled = !busy;
        _addServiceButton?.SetCurrentValue(IsEnabledProperty, !busy);
        _saveButton?.SetCurrentValue(IsEnabledProperty, !busy && !_previewOnly);
        _refreshModels.IsEnabled = !busy && !_previewOnly && (AiServiceCatalog.Get(SelectedComboTag(_providerPicker, "custom-openai")).ModelSource is "Live provider catalog" or "Refresh from running server" or "Static suggestions" or "CLI discovery on explicit request");
        _testConnection.IsEnabled = !busy && !_previewOnly;
    }

    private Border MakeCard(string title, string description, params FrameworkElement[] rows)
    {
        var content = new StackPanel();
        content.Children.Add(new TextBlock { Text = title, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = _textBrush });
        content.Children.Add(new TextBlock { Text = description, FontSize = 10.5, Foreground = _mutedBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 6) });
        foreach (var row in rows) content.Children.Add(row);
        return new Border
        {
            Background = _cardBrush,
            BorderBrush = _lineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(13, 10, 13, 5),
            Child = content,
        };
    }

    private FrameworkElement SettingRow(string title, string subtitle, UIElement control)
    {
        if (control is ComboBox comboBox) StyleCombo(comboBox);
        if (control is CheckBox checkBox) StyleCheckBox(checkBox);
        var grid = new Grid { Margin = new Thickness(0, 5, 0, 4) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(242) });
        var text = new StackPanel { Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = System.Windows.VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = title, Foreground = _textBrush, FontWeight = FontWeights.Medium });
        text.Children.Add(new TextBlock { Text = subtitle, Foreground = _mutedBrush, FontSize = 10.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        grid.Children.Add(text);
        if (control is FrameworkElement frameworkElement)
        {
            frameworkElement.VerticalAlignment = System.Windows.VerticalAlignment.Center;
            frameworkElement.HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch;
        }
        Grid.SetColumn(control, 1);
        grid.Children.Add(control);
        var border = new Border { BorderBrush = _lineBrush, BorderThickness = new Thickness(0, 0, 0, 1), Child = grid };
        border.Margin = new Thickness(0, 0, 0, 1);
        return border;
    }

    private FrameworkElement OpacityRow()
    {
        var grid = new Grid { Margin = new Thickness(0, 8, 0, 7) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = "Background opacity", Foreground = _textBrush, FontWeight = FontWeights.Medium });
        text.Children.Add(new TextBlock { Text = "Lower values let more of the desktop show through.", Foreground = _mutedBrush, FontSize = 11, Margin = new Thickness(0, 3, 0, 0) });
        grid.Children.Add(text);
        var controls = new Grid { VerticalAlignment = System.Windows.VerticalAlignment.Center };
        controls.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        controls.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        controls.Children.Add(_opacitySlider);
        _opacityValue.Width = 48;
        _opacityValue.TextAlignment = TextAlignment.Right;
        _opacityValue.Foreground = _mutedBrush;
        Grid.SetColumn(_opacityValue, 1);
        controls.Children.Add(_opacityValue);
        Grid.SetColumn(controls, 1);
        grid.Children.Add(controls);
        return new Border { BorderBrush = _lineBrush, BorderThickness = new Thickness(0, 0, 0, 1), Child = grid, Margin = new Thickness(0, 0, 0, 1) };
    }

    private FrameworkElement PreviewRow()
    {
        var grid = new Grid { Margin = new Thickness(0, 11, 0, 7) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
        grid.Children.Add(new TextBlock { Text = "Preview", Foreground = _mutedBrush, VerticalAlignment = System.Windows.VerticalAlignment.Center });
        _opacityPreviewText.Text = "GhostEdit correction preview";
        _opacityPreviewText.Foreground = _textBrush;
        _opacityPreviewText.Margin = new Thickness(12, 9, 12, 9);
        _opacityPreview.Child = _opacityPreviewText;
        _opacityPreview.BorderBrush = _lineBrush;
        _opacityPreview.BorderThickness = new Thickness(1);
        _opacityPreview.CornerRadius = new CornerRadius(7);
        Grid.SetColumn(_opacityPreview, 1);
        grid.Children.Add(_opacityPreview);
        return grid;
    }

    private FrameworkElement PromptEditor()
    {
        var wrapper = new DockPanel();
        var count = new TextBlock { Text = "", Foreground = _mutedBrush, FontSize = 10, HorizontalAlignment = System.Windows.HorizontalAlignment.Right, Margin = new Thickness(0, 3, 3, 0) };
        count.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Text.Length") { Source = _customPrompt, StringFormat = "{0}/4000" });
        DockPanel.SetDock(count, Dock.Bottom);
        wrapper.Children.Add(count);
        _customPrompt.AcceptsReturn = true;
        _customPrompt.TextWrapping = TextWrapping.Wrap;
        _customPrompt.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        _customPrompt.MinHeight = 84;
        _customPrompt.MaxHeight = 150;
        wrapper.Children.Add(StyleInput(_customPrompt));
        return wrapper;
    }

    private FrameworkElement StyleInput(TextBox box)
    {
        box.Foreground = _textBrush;
        box.Background = _inputBrush;
        box.BorderBrush = _lineBrush;
        box.BorderThickness = new Thickness(1);
        box.Padding = new Thickness(9, 5, 9, 5);
        box.VerticalContentAlignment = System.Windows.VerticalAlignment.Center;
        box.FontSize = 12.5;
        if (box.MinHeight < 32) box.MinHeight = 32;
        box.Template = MagpieTextBoxTemplate();
        return box;
    }

    private FrameworkElement StylePassword(PasswordBox box)
    {
        box.Foreground = _textBrush;
        box.Background = _inputBrush;
        box.BorderBrush = _lineBrush;
        box.BorderThickness = new Thickness(1);
        box.Padding = new Thickness(9, 5, 9, 5);
        box.FontSize = 12.5;
        box.MinHeight = 32;
        box.Template = MagpiePasswordBoxTemplate();
        return box;
    }

    private ControlTemplate MagpieTextBoxTemplate() => MagpieFieldTemplate(typeof(TextBox), typeof(ScrollViewer), "PART_ContentHost");

    private ControlTemplate MagpiePasswordBoxTemplate() => MagpieFieldTemplate(typeof(PasswordBox), typeof(ScrollViewer), "PART_ContentHost");

    private ControlTemplate MagpieFieldTemplate(Type controlType, Type hostType, string hostName)
    {
        var chrome = new FrameworkElementFactory(typeof(Border), "Chrome");
        chrome.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        chrome.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = RelativeSource.TemplatedParent });
        chrome.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = RelativeSource.TemplatedParent });
        chrome.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = RelativeSource.TemplatedParent });
        var host = new FrameworkElementFactory(hostType, hostName);
        host.SetValue(FrameworkElement.MarginProperty, new Thickness(1));
        chrome.AppendChild(host);
        var template = new ControlTemplate(controlType) { VisualTree = chrome };
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, _hoverBrush, "Chrome"));
        template.Triggers.Add(hover);
        var focus = new Trigger { Property = UIElement.IsKeyboardFocusWithinProperty, Value = true };
        focus.Setters.Add(new Setter(Border.BorderBrushProperty, _accentBrush, "Chrome"));
        focus.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(1.5), "Chrome"));
        template.Triggers.Add(focus);
        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.55));
        template.Triggers.Add(disabled);
        return template;
    }

    private void StyleCheckBox(CheckBox checkBox)
    {
        checkBox.Foreground = _textBrush;
        checkBox.Padding = new Thickness(0);
        checkBox.MinHeight = 28;
        checkBox.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        var root = new FrameworkElementFactory(typeof(StackPanel));
        root.SetValue(StackPanel.OrientationProperty, System.Windows.Controls.Orientation.Horizontal);
        root.SetValue(FrameworkElement.VerticalAlignmentProperty, System.Windows.VerticalAlignment.Center);
        var indicator = new FrameworkElementFactory(typeof(Border), "Indicator");
        indicator.SetValue(FrameworkElement.WidthProperty, 17d);
        indicator.SetValue(FrameworkElement.HeightProperty, 17d);
        indicator.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 8, 0));
        indicator.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
        indicator.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        indicator.SetValue(Border.BorderBrushProperty, _lineBrush);
        indicator.SetValue(Border.BackgroundProperty, _inputBrush);
        var mark = new FrameworkElementFactory(typeof(TextBlock), "Mark");
        mark.SetValue(TextBlock.TextProperty, "✓");
        mark.SetValue(TextBlock.FontSizeProperty, 11d);
        mark.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
        mark.SetValue(TextBlock.ForegroundProperty, _accentForegroundBrush);
        mark.SetValue(TextBlock.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Center);
        mark.SetValue(TextBlock.VerticalAlignmentProperty, System.Windows.VerticalAlignment.Center);
        mark.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
        indicator.AppendChild(mark);
        root.AppendChild(indicator);
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetBinding(ContentPresenter.ContentProperty, new System.Windows.Data.Binding("Content") { RelativeSource = RelativeSource.TemplatedParent });
        presenter.SetBinding(ContentPresenter.ContentTemplateProperty, new System.Windows.Data.Binding("ContentTemplate") { RelativeSource = RelativeSource.TemplatedParent });
        presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, System.Windows.VerticalAlignment.Center);
        root.AppendChild(presenter);
        var template = new ControlTemplate(typeof(CheckBox)) { VisualTree = root };
        var selected = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
        selected.Setters.Add(new Setter(Border.BackgroundProperty, _accentBrush, "Indicator"));
        selected.Setters.Add(new Setter(Border.BorderBrushProperty, _accentBrush, "Indicator"));
        selected.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "Mark"));
        template.Triggers.Add(selected);
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BorderBrushProperty, _accentBrush, "Indicator"));
        template.Triggers.Add(hover);
        var focus = new Trigger { Property = UIElement.IsKeyboardFocusWithinProperty, Value = true };
        focus.Setters.Add(new Setter(Border.BorderBrushProperty, _accentBrush, "Indicator"));
        focus.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(1.5), "Indicator"));
        template.Triggers.Add(focus);
        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.5));
        template.Triggers.Add(disabled);
        checkBox.Template = template;
    }

    private Button MakeButton(string title, bool primary)
    {
        var button = new Button
        {
            Content = title,
            Padding = new Thickness(13, 7, 13, 7),
            Foreground = primary ? System.Windows.Media.Brushes.White : _textBrush,
            Background = primary ? _accentBrush : _cardBrush,
            BorderBrush = primary ? _accentBrush : _lineBrush,
            BorderThickness = new Thickness(1),
            Cursor = System.Windows.Input.Cursors.Hand,
            FontWeight = FontWeights.Medium,
            FontSize = 12.5,
            MinHeight = 32,
        };
        button.Template = RoundedButtonTemplate(7, primary);
        return button;
    }

    private void StyleButton(Button button, bool primary)
    {
        button.Padding = new Thickness(10, 5, 10, 5);
        button.MinHeight = 32;
        button.FontSize = 12.5;
        button.FontWeight = FontWeights.Medium;
        button.Foreground = primary ? _accentForegroundBrush : _textBrush;
        button.Background = primary ? _accentBrush : _cardBrush;
        button.BorderBrush = primary ? _accentBrush : _lineBrush;
        button.BorderThickness = new Thickness(1);
        button.Cursor = System.Windows.Input.Cursors.Hand;
        button.Template = RoundedButtonTemplate(7, primary);
    }

    private ControlTemplate RoundedButtonTemplate(double radius, bool primary = false)
    {
        var border = new FrameworkElementFactory(typeof(Border), "Chrome");
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = RelativeSource.TemplatedParent });
        border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = RelativeSource.TemplatedParent });
        border.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = RelativeSource.TemplatedParent });
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Center);
        presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, System.Windows.VerticalAlignment.Center);
        presenter.SetBinding(ContentPresenter.MarginProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = RelativeSource.TemplatedParent });
        border.AppendChild(presenter);
        var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, primary ? _accentBrush : _hoverBrush, "Chrome"));
        if (primary) hover.Setters.Add(new Setter(UIElement.OpacityProperty, 0.88));
        template.Triggers.Add(hover);
        var focus = new Trigger { Property = UIElement.IsKeyboardFocusWithinProperty, Value = true };
        focus.Setters.Add(new Setter(Border.BorderBrushProperty, _accentBrush, "Chrome"));
        focus.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(1.5), "Chrome"));
        template.Triggers.Add(focus);
        var pressed = new Trigger { Property = System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty, Value = true };
        pressed.Setters.Add(new Setter(UIElement.OpacityProperty, 0.82));
        template.Triggers.Add(pressed);
        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.5));
        disabled.Setters.Add(new Setter(Control.CursorProperty, System.Windows.Input.Cursors.Arrow));
        template.Triggers.Add(disabled);
        return template;
    }

    private void UpdateOpacityPreview()
    {
        var alpha = (byte)Math.Round(Math.Clamp(_opacitySlider.Value, 0.15, 1) * 255);
        _opacityPreview.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(alpha, 250, 248, 242));
        _opacityValue.Text = $"{Math.Round(_opacitySlider.Value * 100)}%";
    }

    private void SelectPage(string id, bool animate)
    {
        if (!_pages.TryGetValue(id, out var page)) return;
        _activePage = id;
        foreach (var pair in _navigation)
        {
            var selected = pair.Key == id;
            pair.Value.Background = selected ? _cardBrush : System.Windows.Media.Brushes.Transparent;
            pair.Value.Foreground = selected ? _textBrush : _mutedBrush;
            pair.Value.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
            pair.Value.BorderBrush = selected ? _lineBrush : System.Windows.Media.Brushes.Transparent;
            pair.Value.BorderThickness = selected ? new Thickness(1) : new Thickness(0);
        }
        _pageHost.Content = page;
        page.Opacity = 1;
        page.RenderTransform = Transform.Identity;
        if (!animate || !SystemParameters.ClientAreaAnimation) return;
        var transform = new TranslateTransform(0, 5);
        page.RenderTransform = transform;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
        transform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(5, 0, TimeSpan.FromMilliseconds(240)) { EasingFunction = ease });
    }

    internal void SelectPreviewPage(string id)
    {
        if (!_previewOnly) throw new InvalidOperationException("Preview pages are available only in the isolated preview host.");
        SelectPage(id, animate: false);
    }

    private void CaptureHotkey(object sender, KeyEventArgs e)
    {
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin)
            return;
        var modifiers = Keyboard.Modifiers;
        if (modifiers == ModifierKeys.None)
        {
            _status.Text = "Add Ctrl, Shift, Alt, or Win to the shortcut.";
            return;
        }
        _modifiers = 0;
        if ((modifiers & ModifierKeys.Control) != 0) _modifiers |= HotkeyDefaults.ModControl;
        if ((modifiers & ModifierKeys.Shift) != 0) _modifiers |= HotkeyDefaults.ModShift;
        if ((modifiers & ModifierKeys.Alt) != 0) _modifiers |= HotkeyDefaults.ModAlt;
        if ((modifiers & ModifierKeys.Windows) != 0) _modifiers |= HotkeyDefaults.ModWin;
        _virtualKey = (uint)KeyInterop.VirtualKeyFromKey(key);
        _hotkeyField.Text = GlobalHotkeyService.Format(_modifiers, _virtualKey);
        _status.Text = "Shortcut will be checked when you save.";
    }

    private void SaveSettings()
    {
        if (_previewOnly) return;
        if (_serviceBusy) { _status.Text = "Wait for the AI service check to finish."; return; }
        _workingProfiles = FlushSelectedProfile(_workingProfiles);
        var defaultId = _workingDefaultServiceId;
        if (string.IsNullOrWhiteSpace(defaultId) || !_workingProfiles.Any(p => p.Id == defaultId))
            defaultId = _workingProfiles.FirstOrDefault()?.Id ?? "";
        var defaultProfile = _workingProfiles.FirstOrDefault(p => p.Id == defaultId);
        if (defaultProfile is null)
        {
            SelectPage("service", animate: true);
            _status.Text = "Add an AI service before saving settings.";
            return;
        }
        var defaultDefinition = AiServiceCatalog.Get(defaultProfile.Provider);
        if (defaultDefinition.UsesEndpoint && (!Uri.TryCreate(defaultProfile.Endpoint, UriKind.Absolute, out var endpoint) || endpoint.Scheme is not ("http" or "https")))
        {
            SelectPage("service", animate: true);
            _status.Text = "Enter a valid http or https endpoint for the default service.";
            return;
        }
        if (string.IsNullOrWhiteSpace(defaultProfile.Model))
        {
            SelectPage("service", animate: true);
            _status.Text = "Enter a model name for the default service.";
            return;
        }

        var updated = _currentSettings with
        {
            Endpoint = defaultProfile.Endpoint,
            Model = defaultProfile.Model,
            ProtectedApiKey = "",
            AiServices = _workingProfiles,
            DefaultServiceId = defaultId ?? "",
            HotkeyModifiers = _modifiers,
            HotkeyVirtualKey = _virtualKey,
            TargetLanguage = SelectedComboTag(_targetLanguage, "auto"),
            TonePreset = SelectedComboTag(_tonePreset, "default"),
            LaunchAtStartup = _launchAtStartup.IsChecked == true,
            PlaySoundOnSuccess = _playSound.IsChecked == true,
            NotifyOnSuccess = _notifyOnSuccess.IsChecked == true,
            FloaterOpacity = Math.Clamp(_opacitySlider.Value, 0.15, 1.0),
            RequestTimeoutSeconds = SelectedComboInt(_timeout, 30),
            CustomPrompt = _customPrompt.Text.Trim(),
            DiagnosticLogging = _diagnosticLogging.IsChecked == true,
        };

        string? saveFailure = null;
        try
        {
            updated = SettingsStore.Normalize(updated);
            if (!_hotkeyService.TrySetTransactional(_modifiers, _virtualKey, () =>
            {
                try
                {
                    StartupRegistration.SetEnabled(updated.LaunchAtStartup);
                    _store.Save(updated);
                    return true;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or InvalidOperationException)
                {
                    saveFailure = ex.Message;
                    try { StartupRegistration.SetEnabled(_currentSettings.LaunchAtStartup); }
                    catch (Exception rollbackError) when (rollbackError is IOException or UnauthorizedAccessException or SecurityException or InvalidOperationException) { }
                    return false;
                }
            }, out var error))
            {
                _status.Text = saveFailure is null ? error : "Settings could not be saved. Previous settings and shortcut remain active.";
                return;
            }

            _currentSettings = updated;
            _workingDefaultServiceId = updated.DefaultServiceId;
            _workingProfiles = updated.AiServices.ToList();
            RebuildServiceSelector(_editingProfileId);
            _onSaved(updated);
            _apiKey.Clear();
            ShowServiceProfile(_workingProfiles.FirstOrDefault(p => p.Id == _editingProfileId));
            _status.Text = "Settings saved.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or System.Security.Cryptography.CryptographicException)
        {
            _status.Text = "Settings could not be saved.";
        }
    }

    private static void SelectComboValue(ComboBox combo, string value)
    {
        combo.SelectedItem = combo.Items.Cast<ComboBoxItem>().FirstOrDefault(item => string.Equals(item.Tag?.ToString(), value, StringComparison.OrdinalIgnoreCase));
    }

    private static void SelectComboValue(ComboBox combo, int value)
    {
        combo.SelectedItem = combo.Items.Cast<ComboBoxItem>().FirstOrDefault(item => item.Tag is int tag && tag == value);
    }

    private static string SelectedComboTag(ComboBox combo, string fallback) => (combo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? fallback;
    private static int SelectedComboInt(ComboBox combo, int fallback) => (combo.SelectedItem as ComboBoxItem)?.Tag is int value ? value : fallback;

    private bool IsDarkMode()
    {
        try
        {
            var value = Microsoft.Win32.Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1);
            return value is int light && light == 0;
        }
        catch (SecurityException) { return false; }
    }

    private BitmapImage LoadGhostImage()
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri("pack://application:,,,/GhostEdit.App;component/assets/ghostedit.png", UriKind.Absolute);
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private FrameworkElement ProviderIdentity(string providerId, string label)
    {
        var normalized = providerId.ToLowerInvariant();
        var iconName = normalized switch
        {
            "openai" => "openai",
            "deepseek" => "deepseek",
            "groq" => "groq",
            "zhipu" => "zhipu",
            "kimi" => "kimi",
            "github-models" => "github",
            "gemini" => "gemini",
            "openrouter" => "openrouter",
            "claude-code" => "claude",
            "codex" => "codex",
            "ollama" => "ollama",
            _ => null,
        };
        var (glyph, color) = normalized switch
        {
            "orcarouter" => ("O", "#1789A6"),
            _ => ("API", "#63636B"),
        };
        var row = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = System.Windows.VerticalAlignment.Center };
        if (iconName is not null)
        {
            row.Children.Add(new Image
            {
                Source = LoadProviderImage(iconName),
                Width = 19,
                Height = 19,
                Stretch = System.Windows.Media.Stretch.Uniform,
                Margin = new Thickness(0, 0, 8, 0),
                ToolTip = label,
            });
        }
        else
        {
            row.Children.Add(new Border
            {
                Width = 20,
                Height = 20,
                CornerRadius = new CornerRadius(6),
                Background = Brush(color),
                Margin = new Thickness(0, 0, 8, 0),
                Child = new TextBlock
                {
                    Text = glyph,
                    Foreground = System.Windows.Media.Brushes.White,
                    FontSize = glyph.Length > 1 ? 8 : 11,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    VerticalAlignment = System.Windows.VerticalAlignment.Center,
                    TextAlignment = TextAlignment.Center,
                },
            });
        }
        row.Children.Add(new TextBlock { Text = label, VerticalAlignment = System.Windows.VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        return row;
    }

    private BitmapImage LoadProviderImage(string iconName)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri($"pack://application:,,,/GhostEdit.App;component/assets/provider-icons/{iconName}.png", UriKind.Absolute);
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private static SolidColorBrush Brush(string hex) => new((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex));
}

