using System.IO;
using System.Net.Http;
using System.Security;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GhostEdit.App.Configuration;
using GhostEdit.App.Localization;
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
    private readonly bool _allowModelRefreshInPreview;
    private UserSettings _currentSettings;
    private readonly ContentControl _pageHost = new();
    private readonly Brush _sidebarBrush;
    private readonly TextBox _endpoint = new();
    private readonly ComboBox _model = new() { IsEditable = true, IsTextSearchEnabled = true };
    private readonly PasswordBox _apiKey = new();
    private readonly TextBox _hotkeyField = new();
    private readonly TextBox _customPrompt = new();
    private readonly ComboBox _targetLanguage = new();
    private readonly ComboBox _interfaceLanguagePicker = new();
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
    private readonly TextBox _serviceName = new();
    private readonly TextBox _executablePath = new();
    private readonly CheckBox _useAsDefault = new();
    private readonly TextBlock _modelHint = new();
    private readonly Button _refreshModels = new();
    private readonly Button _probeMagpie = new();
    private readonly Button _testConnection = new();
    private Button? _addProfileButton;
    private Button? _saveButton;
    private Button? _discardButton;
    private string? _savedDraft;
    private DispatcherOperation? _pendingDraftUpdate;
    private readonly TextBlock _connectionStatus = new();
    private readonly TextBlock _savedDefaultService = new();
    private Expander? _customPromptOptions;
    private Expander? _profileManagement;
    private Expander? _advancedServiceOptions;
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
    private FrameworkElement? _keyStatusSettingRow;
    private FrameworkElement? _executableSettingRow;
    private readonly Dictionary<string, Button> _navigation = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string Name, string Glyph)> _navigationItems = new(StringComparer.Ordinal);
    private readonly Dictionary<string, FrameworkElement> _pages = new(StringComparer.Ordinal);
    private ColumnDefinition? _navigationColumn;
    private StackPanel? _navigationPanel;
    private StackPanel? _navigationBrand;
    private TextBlock? _navigationBrandLabel;
    private readonly List<TextBlock> _navigationSectionLabels = [];
    private Button? _navigationToggle;
    private bool _navigationCollapsed;
    private int _navigationAnimationVersion;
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
    private readonly string _interfaceLanguage;

    public SettingsWindow(SettingsStore store, GlobalHotkeyService hotkey, UserSettings settings, Action<UserSettings> onSaved,
        bool previewOnly = false, ApplicationOperationRegistry? operationRegistry = null, bool allowModelRefreshInPreview = false,
        double? previewWidth = null, double? previewHeight = null)
    {
        _store = store;
        _hotkeyService = hotkey;
        _onSaved = onSaved;
        _operationRegistry = operationRegistry ?? new ApplicationOperationRegistry();
        _previewOnly = previewOnly;
        _allowModelRefreshInPreview = previewOnly && allowModelRefreshInPreview;
        _currentSettings = SettingsStore.Normalize(settings);
        _interfaceLanguage = _currentSettings.InterfaceLanguage;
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
        _windowBrush = Brush(dark ? "#1A1A1E" : "#F7F8FA");
        _sidebarBrush = Brush(dark ? "#202024" : "#F1F2F5");
        _cardBrush = Brush(dark ? "#232327" : "#FFFFFF");
        _hoverBrush = Brush(dark ? "#36363D" : "#F4F4F7");
        _inputBrush = _cardBrush;
        _accentSoftBrush = Brush(dark ? "#2B2C47" : "#EEF0FE");
        _accentForegroundBrush = Brush(dark ? "#14142A" : "#FFFFFF");
        _textBrush = Brush(dark ? "#EDEDF1" : "#171920");
        _mutedBrush = Brush(dark ? "#ABABB5" : "#6C7280");
        _lineBrush = Brush(dark ? "#333339" : "#E4E6EB");
        _accentBrush = Brush(dark ? "#A5B4FC" : "#4F46E5");

        Title = T("Settings");
        System.Windows.Automation.AutomationProperties.SetAutomationId(this, "GhostEditSettingsWindow");
        System.Windows.Automation.AutomationProperties.SetName(this, T("Settings"));
        Icon = LoadGhostImage();
        Width = 900;
        Height = 640;
        MinWidth = 760;
        MinHeight = 540;
        if (previewOnly)
        {
            Width = Math.Max(MinWidth, previewWidth ?? Width);
            Height = Math.Max(MinHeight, previewHeight ?? Height);
        }
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = _windowBrush;
        Foreground = _textBrush;
        var resolvedLanguage = AppText.Resolve(_interfaceLanguage);
        FontFamily = WindowsUiFontFamily(resolvedLanguage);
        Language = System.Windows.Markup.XmlLanguage.GetLanguage(resolvedLanguage);
        FontSize = 13;

        InitializeFields(_currentSettings);
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _navigationColumn = new ColumnDefinition { Width = new GridLength(208) };
        root.ColumnDefinitions.Add(_navigationColumn);
        root.ColumnDefinitions.Add(new ColumnDefinition());
        var sidebar = new Border
        {
            Background = _sidebarBrush,
            BorderBrush = _lineBrush,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = BuildNavigation(),
        };
        Grid.SetRowSpan(sidebar, 2);
        root.Children.Add(sidebar);
        Grid.SetColumn(_pageHost, 1);
        root.Children.Add(_pageHost);

        var footer = new Grid { Margin = new Thickness(24, 10, 24, 10) };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _status.VerticalAlignment = System.Windows.VerticalAlignment.Center;
        _status.Foreground = _mutedBrush;
        _status.TextWrapping = TextWrapping.Wrap;
        _status.Margin = new Thickness(0, 0, 12, 0);
        footer.Children.Add(_status);
        var save = MakeButton(T("Save changes"), primary: true);
        _saveButton = save;
        save.MinWidth = 132;
        save.IsEnabled = !_previewOnly;
        if (_previewOnly)
        {
            save.Content = T("Preview only");
            _status.Text = T("Developer preview: settings are read-only and will not be saved.");
        }
        save.Click += (_, _) => SaveSettings();
        var actions = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        _discardButton = MakeButton("Discard changes", primary: false);
        _discardButton.Margin = new Thickness(0, 0, 8, 0);
        _discardButton.Click += (_, _) => DiscardChanges();
        actions.Children.Add(_discardButton);
        actions.Children.Add(save);
        Grid.SetColumn(actions, 1);
        footer.Children.Add(actions);
        var footerSurface = new Border
        {
            Background = _cardBrush,
            BorderBrush = _lineBrush,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = footer,
        };
        Grid.SetRow(footerSurface, 1);
        Grid.SetColumn(footerSurface, 1);
        root.Children.Add(footerSurface);
        Content = root;

        BuildPages();
        if (_workingProfiles.Count > 0)
            SelectProfileInList(_workingProfiles.FirstOrDefault(p => p.Id == _currentSettings.DefaultServiceId)?.Id ?? _workingProfiles[0].Id);
        else ShowServiceProfile(null);
        SelectPage("general", animate: false);
        _savedDraft = CaptureDraft();
        UpdateDraftStatus();
        foreach (var box in new[] { _hotkeyField, _customPrompt, _serviceName, _endpoint, _executablePath })
            box.TextChanged += (_, _) => QueueDraftUpdate();
        _model.AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler((_, _) => QueueDraftUpdate()));
        _apiKey.PasswordChanged += (_, _) => QueueDraftUpdate();
        foreach (var combo in new[] { _targetLanguage, _tonePreset, _interfaceLanguagePicker, _timeout, _model, _serviceSelector, _providerPicker })
            combo.SelectionChanged += (_, _) => QueueDraftUpdate();
        foreach (var toggle in new[] { _launchAtStartup, _playSound, _notifyOnSuccess, _diagnosticLogging, _useAsDefault })
        {
            toggle.Checked += (_, _) => QueueDraftUpdate();
            toggle.Unchecked += (_, _) => QueueDraftUpdate();
        }
        _opacitySlider.ValueChanged += (_, _) => QueueDraftUpdate();
    }

    private string CaptureDraft()
    {
        var profiles = _workingProfiles.Select(profile => profile.Id == _editingProfileId
            ? profile with { Name = _serviceName.Text.Trim(), Endpoint = _endpoint.Text.Trim(), Model = _model.Text.Trim(), ExecutablePath = _executablePath.Text.Trim() }
            : profile);
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            Profiles = profiles,
            _workingDefaultServiceId,
            _modifiers,
            _virtualKey,
            TargetLanguage = SelectedComboTag(_targetLanguage, "auto"),
            Tone = SelectedComboTag(_tonePreset, "default"),
            Language = SelectedComboTag(_interfaceLanguagePicker, AppText.SystemLanguage),
            Timeout = SelectedComboInt(_timeout, 30),
            Launch = _launchAtStartup.IsChecked,
            Sound = _playSound.IsChecked,
            Notification = _notifyOnSuccess.IsChecked,
            Diagnostics = _diagnosticLogging.IsChecked,
            Opacity = _opacitySlider.Value,
            Prompt = _customPrompt.Text.Trim(),
        });
    }

    private void QueueDraftUpdate()
    {
        if (_previewOnly || _pendingDraftUpdate is not null) return;
        _pendingDraftUpdate = Dispatcher.InvokeAsync(() =>
        {
            _pendingDraftUpdate = null;
            if (!_windowClosed) UpdateDraftStatus();
        });
    }

    private void SetOperationStatus(string message)
    {
        _pendingDraftUpdate?.Abort();
        _pendingDraftUpdate = null;
        RefreshDraftActions();
        _status.Text = message;
    }

    private void UpdateDraftStatus()
    {
        var dirty = RefreshDraftActions();
        if (!_previewOnly)
            _status.Text = dirty ? T("Unsaved changes") : T("All changes saved");
    }

    private bool RefreshDraftActions()
    {
        var dirty = !_previewOnly && (_apiKey.Password.Length > 0 || CaptureDraft() != _savedDraft);
        _saveButton!.IsEnabled = dirty && !_serviceBusy;
        _discardButton!.IsEnabled = dirty && !_serviceBusy;
        return dirty;
    }

    private void NavigateTo(string page)
    {
        if (page == _activePage) return;
        if (RefreshDraftActions())
        {
            if (_serviceBusy) return;
            var choice = System.Windows.MessageBox.Show(this, T("Save changes before switching pages?"),
                Title, MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Cancel);
            if (choice == MessageBoxResult.Cancel) return;
            if (choice == MessageBoxResult.Yes)
            {
                SaveSettings();
                if (RefreshDraftActions()) return;
            }
            else DiscardChanges();
        }
        SelectPage(page, animate: true);
    }

    private void DiscardChanges()
    {
        _workingProfiles = _currentSettings.AiServices.ToList();
        _workingDefaultServiceId = _currentSettings.DefaultServiceId;
        _modifiers = _currentSettings.HotkeyModifiers;
        _virtualKey = _currentSettings.HotkeyVirtualKey;
        _hotkeyField.Text = GlobalHotkeyService.Format(_modifiers, _virtualKey);
        SelectComboValue(_targetLanguage, _currentSettings.TargetLanguage);
        SelectComboValue(_tonePreset, _currentSettings.TonePreset);
        SelectComboValue(_interfaceLanguagePicker, _currentSettings.InterfaceLanguage);
        SelectComboValue(_timeout, _currentSettings.RequestTimeoutSeconds);
        _launchAtStartup.IsChecked = _currentSettings.LaunchAtStartup;
        _playSound.IsChecked = _currentSettings.PlaySoundOnSuccess;
        _notifyOnSuccess.IsChecked = _currentSettings.NotifyOnSuccess;
        _diagnosticLogging.IsChecked = _currentSettings.DiagnosticLogging;
        _opacitySlider.Value = _currentSettings.FloaterOpacity;
        _customPrompt.Text = _currentSettings.CustomPrompt;
        _editingProfileId = null;
        RebuildServiceSelector(_currentSettings.DefaultServiceId);
        ShowServiceProfile(_workingProfiles.FirstOrDefault(profile => profile.Id == _currentSettings.DefaultServiceId));
        UpdateDraftStatus();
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

        foreach (var language in new[]
                 {
                     (Id: AppText.SystemLanguage, Name: "System"),
                     (Id: AppText.SimplifiedChinese, Name: "简体中文"),
                     (Id: AppText.English, Name: "English"),
                 })
            _interfaceLanguagePicker.Items.Add(new ComboBoxItem { Content = T(language.Name), Tag = language.Id });
        SelectComboValue(_interfaceLanguagePicker, settings.InterfaceLanguage);

        foreach (var item in SettingsOptions.Languages)
            _targetLanguage.Items.Add(new ComboBoxItem { Content = T(item.Value), Tag = item.Key });
        SelectComboValue(_targetLanguage, settings.TargetLanguage);
        foreach (var item in SettingsOptions.TonePresets)
            _tonePreset.Items.Add(new ComboBoxItem { Content = T(item.Value), Tag = item.Key });
        SelectComboValue(_tonePreset, settings.TonePreset);
        foreach (var seconds in new[] { 10, 15, 20, 30, 45, 60, 90, 120 })
            _timeout.Items.Add(new ComboBoxItem { Content = T("{0} seconds", seconds), Tag = seconds });
        SelectComboValue(_timeout, settings.RequestTimeoutSeconds);

        _launchAtStartup.IsChecked = settings.LaunchAtStartup;
        _playSound.IsChecked = settings.PlaySoundOnSuccess;
        _notifyOnSuccess.IsChecked = settings.NotifyOnSuccess;
        _diagnosticLogging.IsChecked = settings.DiagnosticLogging;
        _opacitySlider.Minimum = 0.10;
        _opacitySlider.Maximum = 1;
        _opacitySlider.TickFrequency = 0.05;
        _opacitySlider.IsSnapToTickEnabled = true;
        _opacitySlider.IsMoveToPointEnabled = true;
        _opacitySlider.Value = settings.FloaterOpacity;
        _opacitySlider.ValueChanged += (_, _) => UpdateOpacityPreview();
        UpdateOpacityPreview();
        _customPrompt.Text = settings.CustomPrompt;
        _customPrompt.MaxLength = 4000;
        _keyStatus.TextWrapping = TextWrapping.Wrap;
        foreach (var definition in AiServiceCatalog.All)
            _providerPicker.Items.Add(new ComboBoxItem { Content = ProviderIdentity(definition.Id, definition.Name), Tag = definition.Id });
        SelectComboValue(_providerPicker, "custom-openai");
        _serviceSelector.SelectionChanged += (_, _) => SelectServiceProfile();
        _providerPicker.SelectionChanged += (_, _) => SelectProviderFromCatalog();
        System.Windows.Automation.AutomationProperties.SetAutomationId(_providerPicker, "AiProviderPicker");
        System.Windows.Automation.AutomationProperties.SetAutomationId(_serviceSelector, "AiConfiguredProfiles");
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
        var nav = new StackPanel { Margin = new Thickness(8, 14, 4, 0) };
        _navigationPanel = nav;
        _navigationToggle = new Button
        {
            Content = $"‹ {T("Collapse")}",
            Height = 28,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch,
            HorizontalContentAlignment = System.Windows.HorizontalAlignment.Left,
            Margin = new Thickness(0, 0, 4, 5),
            Padding = new Thickness(8, 0, 6, 0),
            Foreground = _mutedBrush,
            Background = _cardBrush,
            BorderBrush = _lineBrush,
            BorderThickness = new Thickness(1),
            Cursor = System.Windows.Input.Cursors.Hand,
            ToolTip = T("Collapse navigation"),
        };
        _navigationToggle.Template = RoundedButtonTemplate(7);
        System.Windows.Automation.AutomationProperties.SetName(_navigationToggle, T("Collapse navigation"));
        _navigationToggle.Click += (_, _) => SetNavigationCollapsed(!_navigationCollapsed);
        nav.Children.Add(_navigationToggle);
        var items = new (string Id, string Name, string Glyph)[]
        {
            ("general", "General", "\uE713"),
            ("service", "AI service", "\uE945"),
            ("behavior", "Appearance", "\uE7F4"),
            ("advanced", "Advanced", "\uE712"),
        };
        foreach (var item in items)
        {
            var section = item.Id switch
            {
                "general" => T("SETTINGS"),
                "advanced" => T("SYSTEM"),
                _ => null,
            };
            if (section is not null)
            {
                var label = new TextBlock
                {
                    Text = section,
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = _mutedBrush,
                    Margin = new Thickness(8, 12, 0, 6),
                };
                System.Windows.Automation.AutomationProperties.SetHeadingLevel(label,
                    System.Windows.Automation.AutomationHeadingLevel.Level2);
                _navigationSectionLabels.Add(label);
                nav.Children.Add(label);
            }
            _navigationItems[item.Id] = (item.Name, item.Glyph);
            var button = new Button
            {
                Content = NavigationContent(item.Glyph, T(item.Name)),
                Height = 38,
                HorizontalContentAlignment = System.Windows.HorizontalAlignment.Stretch,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 0, 4, 1),
                Padding = new Thickness(8, 0, 6, 0),
                Foreground = _mutedBrush,
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand,
                Tag = item.Id,
                ToolTip = T(item.Name),
            };
            button.Template = RoundedButtonTemplate(8);
            System.Windows.Automation.AutomationProperties.SetName(button, T(item.Name));
            button.Click += (_, _) => NavigateTo(item.Id);
            _navigation[item.Id] = button;
            nav.Children.Add(button);
        }
        var divider = new Border { Height = 1, Background = _lineBrush, Margin = new Thickness(0, 8, 6, 8) };
        nav.Children.Add(divider);
        var brand = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 0) };
        _navigationBrand = brand;
        brand.Children.Add(new Image { Source = LoadGhostImage(), Width = 19, Height = 19, Stretch = System.Windows.Media.Stretch.Uniform, Margin = new Thickness(0, 0, 6, 0) });
        _navigationBrandLabel = new TextBlock { Text = "GhostEdit · Windows", FontSize = 12, Foreground = _mutedBrush, VerticalAlignment = System.Windows.VerticalAlignment.Center };
        brand.Children.Add(_navigationBrandLabel);
        nav.Children.Insert(0, brand);
        brand.Margin = new Thickness(4, 0, 0, 14);
        return nav;
    }

    private void SetNavigationCollapsed(bool collapsed)
    {
        _navigationCollapsed = collapsed;
        var animationVersion = ++_navigationAnimationVersion;
        if (_navigationColumn is not null)
        {
            var target = collapsed ? 56d : 208d;
            if (SystemParameters.ClientAreaAnimation)
            {
                var animation = new GridLengthAnimation
                {
                    From = new GridLength(Math.Max(1, _navigationColumn.ActualWidth)),
                    To = new GridLength(target),
                    Duration = TimeSpan.FromMilliseconds(190),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                };
                var clock = animation.CreateClock();
                clock.Completed += (_, _) =>
                {
                    if (animationVersion != _navigationAnimationVersion || _navigationColumn is null) return;
                    _navigationColumn.BeginAnimation(ColumnDefinition.WidthProperty, null);
                    _navigationColumn.Width = new GridLength(target);
                };
                _navigationColumn.ApplyAnimationClock(ColumnDefinition.WidthProperty, clock, HandoffBehavior.SnapshotAndReplace);
            }
            else
            {
                _navigationColumn.BeginAnimation(ColumnDefinition.WidthProperty, null);
                _navigationColumn.Width = new GridLength(target);
            }
        }
        _pageHost.Margin = new Thickness(collapsed ? 6 : 8, 0, 0, 0);
        if (_navigationToggle is not null)
        {
            _navigationToggle.Content = collapsed ? "›" : $"‹ {T("Collapse")}";
            _navigationToggle.ToolTip = T(collapsed ? "Expand navigation" : "Collapse navigation");
            System.Windows.Automation.AutomationProperties.SetName(_navigationToggle, T(collapsed ? "Expand navigation" : "Collapse navigation"));
            _navigationToggle.Padding = collapsed ? new Thickness(2, 0, 2, 0) : new Thickness(6, 0, 6, 0);
            _navigationToggle.HorizontalContentAlignment = collapsed
                ? System.Windows.HorizontalAlignment.Center
                : System.Windows.HorizontalAlignment.Left;
        }
        foreach (var pair in _navigation)
        {
            var details = _navigationItems[pair.Key];
            pair.Value.Content = NavigationContent(details.Glyph, T(details.Name), collapsed);
            pair.Value.HorizontalContentAlignment = collapsed
                ? System.Windows.HorizontalAlignment.Center
                : System.Windows.HorizontalAlignment.Stretch;
            pair.Value.Padding = collapsed ? new Thickness(0) : new Thickness(8, 0, 6, 0);
            pair.Value.ToolTip = collapsed ? T(details.Name) : null;
        }
        if (_navigationBrand is not null)
        {
            _navigationBrand.Margin = new Thickness(collapsed ? 0 : 4, 0, 0, 0);
            if (_navigationBrand.Children.OfType<Image>().FirstOrDefault() is { } icon)
                icon.Margin = new Thickness(0, 0, collapsed ? 0 : 6, 0);
        }
        if (_navigationBrandLabel is not null)
            _navigationBrandLabel.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
        foreach (var label in _navigationSectionLabels)
            label.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
        if (_navigationPanel is not null)
            foreach (var child in _navigationPanel.Children.OfType<FrameworkElement>()) child.UpdateLayout();
    }

    private UIElement NavigationContent(string glyph, string title, bool collapsed = false)
    {
        var row = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = System.Windows.VerticalAlignment.Center, HorizontalAlignment = System.Windows.HorizontalAlignment.Left };
        row.Children.Add(new TextBlock
        {
            Text = glyph,
            FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"),
            FontSize = 14,
            Width = 16,
            Margin = new Thickness(0, 0, 9, 0),
            VerticalAlignment = System.Windows.VerticalAlignment.Center,
        });
        if (!collapsed) row.Children.Add(new TextBlock { Text = title, FontSize = 13, VerticalAlignment = System.Windows.VerticalAlignment.Center });
        return row;
    }

    private void BuildPages()
    {
        _pages["general"] = BuildPage("General", "Set your shortcut, writing preferences, and application options.",
            MakeCard("Correction shortcut", "Select text in another app, then use this global shortcut. A shortcut conflict leaves the previous binding active.",
                SettingRow("Global shortcut", "Click the field and press a key combination with at least one modifier.", StyleInput(_hotkeyField))),
            MakeCard("Writing preferences", "These options are included in the correction request.",
                SettingRow("Target language", "Auto keeps the language you wrote in. Choose another language to translate and correct.", _targetLanguage),
                SettingRow("Tone", "Keep your voice, or choose a writing style.", _tonePreset),
                CustomPromptExpander()),
            MakeCard("Application", "Choose how GhostEdit appears and starts.",
                SettingRow("Interface language", "Choose System, 简体中文, or English. Applies when Settings is reopened.", _interfaceLanguagePicker),
                SettingRow("Launch at sign-in", "Start GhostEdit in the tray when you sign in to Windows.", _launchAtStartup)));

        var servicePicker = new StackPanel();
        servicePicker.Children.Add(StyleCombo(_providerPicker));
        _addProfileButton = MakeButton("Add profile", primary: false);
        _addProfileButton.Margin = new Thickness(0, 6, 0, 0);
        _addProfileButton.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
        _addProfileButton.Click += (_, _) => AddServiceProfile();
        servicePicker.Children.Add(_addProfileButton);
        var profilePicker = SettingRow("Configured profiles", "Select a service from the supported list. Profile edits stay as drafts until Save; only the marked default is used by the shortcut.", _serviceSelector);
        _refreshModels.Content = T("Refresh models");
        _refreshModels.Padding = new Thickness(10, 6, 10, 6);
        StyleButton(_refreshModels, primary: false);
        _refreshModels.Click += async (_, _) => await RefreshModelsAsync();
        var modelEditor = new StackPanel();
        modelEditor.Children.Add(StyleCombo(_model));
        _modelHint.Foreground = _mutedBrush;
        _modelHint.FontSize = 12;
        _modelHint.Margin = new Thickness(0, 5, 0, 0);
        modelEditor.Children.Add(_modelHint);
        _refreshModels.Margin = new Thickness(0, 6, 0, 0);
        modelEditor.Children.Add(_refreshModels);
        var connectionEditor = new WrapPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        _probeMagpie.Content = T("Connect to Magpie");
        _probeMagpie.Padding = new Thickness(10, 6, 10, 6);
        _probeMagpie.Margin = new Thickness(0, 0, 8, 0);
        _probeMagpie.Visibility = Visibility.Collapsed;
        StyleButton(_probeMagpie, primary: false);
        System.Windows.Automation.AutomationProperties.SetName(_probeMagpie, T("Connect to Magpie"));
        System.Windows.Automation.AutomationProperties.SetAutomationId(_probeMagpie, "ConnectMagpieButton");
        _probeMagpie.Click += async (_, _) => await ProbeMagpieAsync();
        connectionEditor.Children.Add(_probeMagpie);
        _testConnection.Content = T("Test connection");
        _testConnection.Padding = new Thickness(10, 6, 10, 6);
        StyleButton(_testConnection, primary: false);
        _testConnection.Click += async (_, _) => await TestConnectionAsync();
        connectionEditor.Children.Add(_testConnection);
        _connectionStatus.Text = T("Not tested");
        _connectionStatus.Foreground = _mutedBrush;
        _connectionStatus.VerticalAlignment = System.Windows.VerticalAlignment.Center;
        _connectionStatus.Margin = new Thickness(12, 0, 0, 0);
        connectionEditor.Children.Add(_connectionStatus);
        _endpointSettingRow = SettingRow("Endpoint", "Shown for services that accept a custom endpoint.", StyleInput(_endpoint));
        _keySettingRow = SettingRow("API key", "Required only by services that use an API key.", StylePassword(_apiKey));
        _executableSettingRow = SettingRow("Executable path", "Optional explicit CLI executable path; blank uses PATH discovery.", StyleInput(_executablePath));
        System.Windows.Automation.AutomationProperties.SetAutomationId(_endpointSettingRow, "AiProviderEndpointRow");
        System.Windows.Automation.AutomationProperties.SetAutomationId(_keySettingRow, "AiProviderApiKeyRow");
        System.Windows.Automation.AutomationProperties.SetAutomationId(_executableSettingRow, "AiProviderExecutableRow");
        _keyStatusSettingRow = SettingRow("Key status", "Saved keys are never displayed again.", _keyStatus);
        _advancedServiceOptions = new Expander
        {
            Header = T("Advanced service options"),
            IsExpanded = false,
            Margin = new Thickness(0, 6, 0, 0),
            Foreground = _textBrush,
        };
        System.Windows.Automation.AutomationProperties.SetAutomationId(_advancedServiceOptions, "AiAdvancedServiceExpander");
        var advancedServiceContent = new StackPanel();
        advancedServiceContent.Children.Add(_executableSettingRow);
        _advancedServiceOptions.Content = advancedServiceContent;
        _savedDefaultService.TextWrapping = TextWrapping.Wrap;
        _savedDefaultService.Foreground = _mutedBrush;
        _savedDefaultService.Margin = new Thickness(0, 0, 0, 8);
        UpdateSavedDefaultServiceLabel();
        _profileManagement = new Expander
        {
            Header = T("Profile management"),
            IsExpanded = false,
            Margin = new Thickness(0, 4, 0, 0),
            Foreground = _textBrush,
        };
        System.Windows.Automation.AutomationProperties.SetAutomationId(_profileManagement, "AiProfileManagementExpander");
        _profileManagement.Content = servicePicker;
        _pages["service"] = BuildPage("AI service", "Choose a supported service and configure its profile. Changes take effect after saving.",
            MakeCard("Provider profiles", "API keys are protected for this Windows account and never read back into the UI.",
                profilePicker,
                _savedDefaultService,
                SettingRow("Use as default service", "This is the service used by the global correction shortcut.", _useAsDefault),
                SettingRow("Connection", "Sends a short synthetic correction only when you click Test connection.", connectionEditor),
                SettingRow("Name", "A label shown in the service list.", StyleInput(_serviceName)),
                _endpointSettingRow,
                SettingRow("Model", "Select a suggestion or enter a model identifier. Codex can be blank to use its CLI default.", modelEditor),
                _keySettingRow,
                _keyStatusSettingRow,
                _advancedServiceOptions,
                _profileManagement));

        _pages["behavior"] = BuildPage("Appearance & feedback", "Choose how GhostEdit looks and how it reports completed corrections.",
            MakeCard("Feedback", "These options take effect after saving.",
                CompletionSoundRow(),
                SettingRow("Completion notification", "Show a Windows tray notification when a result is ready.", _notifyOnSuccess)),
            MakeCard("Floater background", "This changes only the card background. Text and icons stay fully opaque.",
                OpacityRow(),
                PreviewRow()));

        _pages["advanced"] = BuildPage("Advanced", "Adjust request limits and optional diagnostics.",
            MakeCard("Request", "A timed-out request is discarded and shown as a failure.",
                SettingRow("Request timeout", "Maximum time to wait for the configured service.", _timeout)),
            MakeCard("Diagnostics", "Logs contain event codes and timestamps only—never selected text, keys, or model responses.",
                SettingRow("Enable diagnostic log", $"Writes safe event codes to %LOCALAPPDATA%\\GhostEdit\\logs.", _diagnosticLogging)));
    }

    private FrameworkElement BuildPage(string title, string description, params FrameworkElement[] cards)
    {
        var header = new StackPanel { Margin = new Thickness(24, 18, 24, 14) };
        header.Children.Add(new TextBlock { Text = T(title), FontSize = 24, FontWeight = FontWeights.SemiBold, Foreground = _textBrush });
        header.Children.Add(new TextBlock { Text = T(description), Foreground = _mutedBrush, FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 0) });
        var page = new StackPanel { Margin = new Thickness(24, 14, 24, 4) };
        foreach (var card in cards)
        {
            card.Margin = new Thickness(0, 0, 0, 16);
            page.Children.Add(card);
        }
        var scrollViewer = new ScrollViewer
        {
            Content = page,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            CanContentScroll = false,
        };
        System.Windows.Automation.AutomationProperties.SetAutomationId(scrollViewer, "SettingsPageScrollViewer");
        var layout = new DockPanel();
        var headerSurface = new Border
        {
            BorderBrush = _lineBrush,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = header,
        };
        DockPanel.SetDock(headerSurface, Dock.Top);
        layout.Children.Add(headerSurface);
        layout.Children.Add(scrollViewer);
        return layout;
    }

    private FrameworkElement StyleCombo(ComboBox combo)
    {
        combo.Height = 28;
        combo.Padding = new Thickness(8, 0, 28, 0);
        combo.MinWidth = 160;
        combo.Background = _cardBrush;
        combo.Foreground = _textBrush;
        combo.BorderBrush = _lineBrush;
        combo.BorderThickness = new Thickness(1);
        combo.FontSize = 13;
        combo.FontFamily = FontFamily;
        combo.VerticalContentAlignment = System.Windows.VerticalAlignment.Center;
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
        if (e.OriginalSource is System.Windows.DependencyObject source &&
            ItemsControl.ContainerFromElement(combo, source) is ComboBoxItem)
            return;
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
        selected.SetBinding(System.Windows.Documents.TextElement.FontFamilyProperty, new System.Windows.Data.Binding("FontFamily") { RelativeSource = RelativeSource.TemplatedParent });
        selected.SetBinding(System.Windows.Documents.TextElement.FontSizeProperty, new System.Windows.Data.Binding("FontSize") { RelativeSource = RelativeSource.TemplatedParent });
        selected.SetBinding(System.Windows.Documents.TextElement.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { RelativeSource = RelativeSource.TemplatedParent });
        selected.SetValue(ContentPresenter.MarginProperty, new Thickness(8, 0, 30, 0));
        contents.AppendChild(selected);

        var editable = new FrameworkElementFactory(typeof(TextBox), "PART_EditableTextBox");
        editable.SetValue(TextBox.VisibilityProperty, Visibility.Collapsed);
        editable.SetValue(TextBox.BorderThicknessProperty, new Thickness(0));
        editable.SetValue(TextBox.BackgroundProperty, System.Windows.Media.Brushes.Transparent);
        editable.SetValue(TextBox.PaddingProperty, new Thickness(8, 0, 28, 0));
        editable.SetValue(TextBox.VerticalContentAlignmentProperty, System.Windows.VerticalAlignment.Center);
        editable.SetValue(TextBox.FocusableProperty, true);
        editable.SetValue(TextBox.IsTabStopProperty, false);
        editable.SetBinding(TextBox.FontFamilyProperty, new System.Windows.Data.Binding("FontFamily") { RelativeSource = RelativeSource.TemplatedParent });
        editable.SetBinding(TextBox.FontSizeProperty, new System.Windows.Data.Binding("FontSize") { RelativeSource = RelativeSource.TemplatedParent });
        editable.SetBinding(TextBox.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { RelativeSource = RelativeSource.TemplatedParent });
        editable.SetBinding(TextBox.TextProperty, new System.Windows.Data.Binding("Text") { RelativeSource = RelativeSource.TemplatedParent, Mode = System.Windows.Data.BindingMode.TwoWay, UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged });
        editable.SetBinding(TextBox.IsReadOnlyProperty, new System.Windows.Data.Binding("IsReadOnly") { RelativeSource = RelativeSource.TemplatedParent });
        contents.AppendChild(editable);

        var toggle = new FrameworkElementFactory(typeof(System.Windows.Controls.Primitives.ToggleButton), "DropDownToggle");
        toggle.SetValue(Grid.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Right);
        toggle.SetValue(FrameworkElement.WidthProperty, 26d);
        toggle.SetValue(FrameworkElement.HeightProperty, 26d);
        toggle.SetValue(FrameworkElement.VerticalAlignmentProperty, System.Windows.VerticalAlignment.Center);
        toggle.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 1, 0));
        toggle.SetValue(Control.FocusableProperty, false);
        toggle.SetValue(ContentControl.ContentProperty, true);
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
        var arrow = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path), "Arrow");
        arrow.SetValue(System.Windows.Shapes.Path.DataProperty, Geometry.Parse("M 1,1 L 5,5 L 9,1"));
        arrow.SetValue(System.Windows.Shapes.Path.StrokeProperty, _mutedBrush);
        arrow.SetValue(System.Windows.Shapes.Path.StrokeThicknessProperty, 1.8d);
        arrow.SetValue(System.Windows.Shapes.Path.StrokeStartLineCapProperty, PenLineCap.Round);
        arrow.SetValue(System.Windows.Shapes.Path.StrokeEndLineCapProperty, PenLineCap.Round);
        arrow.SetValue(System.Windows.Shapes.Path.StrokeLineJoinProperty, PenLineJoin.Round);
        arrow.SetValue(FrameworkElement.WidthProperty, 10d);
        arrow.SetValue(FrameworkElement.HeightProperty, 6d);
        arrow.SetValue(FrameworkElement.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Center);
        arrow.SetValue(FrameworkElement.VerticalAlignmentProperty, System.Windows.VerticalAlignment.Center);
        arrow.SetValue(FrameworkElement.RenderTransformOriginProperty, new System.Windows.Point(0.5, 0.5));
        arrow.SetValue(UIElement.RenderTransformProperty, new RotateTransform());
        border.AppendChild(arrow);
        var template = new ControlTemplate(typeof(System.Windows.Controls.Primitives.ToggleButton)) { VisualTree = border };
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, _hoverBrush, "ToggleChrome"));
        template.Triggers.Add(hover);
        var expanded = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
        if (SystemParameters.ClientAreaAnimation)
        {
            expanded.EnterActions.Add(new BeginStoryboard { Storyboard = RotationStoryboard(0, 180, 130) });
            expanded.ExitActions.Add(new BeginStoryboard { Storyboard = RotationStoryboard(180, 0, 130) });
        }
        else expanded.Setters.Add(new Setter(RotateTransform.AngleProperty, 180d, "Arrow"));
        template.Triggers.Add(expanded);
        return template;
    }

    private static Storyboard RotationStoryboard(double from, double to, int milliseconds)
    {
        var storyboard = new Storyboard();
        var animation = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(milliseconds))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
        };
        Storyboard.SetTargetName(animation, "Arrow");
        Storyboard.SetTargetProperty(animation, new PropertyPath("(UIElement.RenderTransform).(RotateTransform.Angle)"));
        storyboard.Children.Add(animation);
        return storyboard;
    }

    private Style MagpieComboItemStyle()
    {
        var style = new Style(typeof(ComboBoxItem));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(9, 4, 9, 4)));
        style.Setters.Add(new Setter(Control.ForegroundProperty, _textBrush));
        style.Setters.Add(new Setter(Control.BackgroundProperty, System.Windows.Media.Brushes.Transparent));
        style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, System.Windows.HorizontalAlignment.Stretch));
        style.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, System.Windows.VerticalAlignment.Center));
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
        presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, System.Windows.VerticalAlignment.Center);
        border.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = RelativeSource.TemplatedParent });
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
        var provider = SelectedComboTag(_providerPicker, "custom-openai");
        var definition = AiServiceCatalog.Get(provider);
        var sameProviderCount = _workingProfiles.Count(profile => profile.Provider == provider);
        var profile = new AiServiceProfile
        {
            Id = Guid.NewGuid().ToString("N"),
            Provider = provider,
            Name = sameProviderCount == 0 ? definition.Name : $"{definition.Name} {sameProviderCount + 1}",
            Endpoint = definition.DefaultEndpoint,
            Model = definition.DefaultModel,
        };
        _workingProfiles = AiServiceProfileOperations.AddIndependent(_workingProfiles, profile);
        RebuildServiceSelector(profile.Id);
        ShowServiceProfile(profile);
        SetOperationStatus(T("New {0} profile is a draft. Save changes to keep it; the marked default remains active until then.", definition.Name));
    }

    private void SelectProviderFromCatalog()
    {
        if (_loadingServiceControls || _serviceBusy) return;
        var provider = SelectedComboTag(_providerPicker, "custom-openai");
        if (string.Equals(provider, _editingProviderId, StringComparison.Ordinal)) return;

        _workingProfiles = FlushSelectedProfile(_workingProfiles);
        var existing = _workingProfiles.FirstOrDefault(profile =>
            profile.Provider == provider && profile.Id == _workingDefaultServiceId)
            ?? _workingProfiles.FirstOrDefault(profile => profile.Provider == provider);
        if (existing is not null)
        {
            SelectProfileInList(existing.Id);
            return;
        }

        var definition = AiServiceCatalog.Get(provider);
        var draft = new AiServiceProfile
        {
            Id = Guid.NewGuid().ToString("N"),
            Provider = provider,
            Name = definition.Name,
            Endpoint = definition.DefaultEndpoint,
            Model = definition.DefaultModel,
        };
        _workingProfiles = AiServiceProfileOperations.AddIndependent(_workingProfiles, draft);
        RebuildServiceSelector(draft.Id);
        ShowServiceProfile(draft);
        SetOperationStatus(T("New {0} profile is a draft. Save changes to keep it; the marked default remains active until then.", definition.Name));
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
            ? T("A key is saved for this Windows account. Leave blank to keep it.")
            : T("No key is saved for this profile.");
        _useAsDefault.IsChecked = profile is not null && profile.Id == _workingDefaultServiceId;
        var provider = profile?.Provider ?? "custom-openai";
        SelectComboValue(_providerPicker, provider);
        UpdateServiceCapabilities(provider);
        _connectionStatus.Text = T("Not tested");
        _connectionStatus.Foreground = _mutedBrush;
        _loadingServiceControls = false;
    }

    private string? _editingProviderId;

    private void UpdateServiceCapabilities(string provider)
    {
        var definition = AiServiceCatalog.Get(provider);
        _endpointSettingRow!.Visibility = definition.UsesEndpoint ? Visibility.Visible : Visibility.Collapsed;
        _keySettingRow!.Visibility = definition.SupportsApiKey ? Visibility.Visible : Visibility.Collapsed;
        _keyStatusSettingRow!.Visibility = definition.SupportsApiKey ? Visibility.Visible : Visibility.Collapsed;
        _executableSettingRow!.Visibility = definition.UsesExecutablePath ? Visibility.Visible : Visibility.Collapsed;
        _modelHint.Text = definition.ModelSource switch
        {
            "Live provider catalog" => T("Refresh loads this provider’s current catalog."),
            "Magpie gateway model catalog" => T("Refresh loads enabled Magpie models and route groups; keep the selected ID unchanged."),
            "Refresh from running server" => T("Refresh contacts the configured, already-running Ollama service; it does not start or download models."),
            "CLI discovery on explicit request" => provider == "codex"
                ? T("Blank uses the Codex CLI default.")
                : T("Refresh reads model suggestions from the installed CLI. It does not send a correction request."),
            _ => T("Model list: {0}. You can enter a model name manually.", definition.ModelSource.ToLowerInvariant()),
        };
        _refreshModels.IsEnabled = (!_previewOnly || _allowModelRefreshInPreview) && definition.ModelSource is "Live provider catalog" or "Refresh from running server" or "Static suggestions" or "CLI discovery on explicit request";
        _probeMagpie.Visibility = provider == "magpie" ? Visibility.Visible : Visibility.Collapsed;
        _probeMagpie.IsEnabled = !_previewOnly && !_serviceBusy;
    }

    private List<AiServiceProfile> FlushSelectedProfile(List<AiServiceProfile> profiles)
    {
        if (_editingProfileId is null) return profiles;
        var index = profiles.FindIndex(p => p.Id == _editingProfileId);
        if (index < 0) return profiles;
        var previous = profiles[index];
        var provider = previous.Provider;
        var updated = previous with
        {
            Provider = provider,
            Name = string.IsNullOrWhiteSpace(_serviceName.Text) ? AiServiceCatalog.Get(provider).Name : _serviceName.Text.Trim(),
            Endpoint = _endpoint.Text.Trim(),
            Model = _model.Text.Trim(),
            ExecutablePath = _executablePath.Text.Trim(),
            ProtectedApiKey = previous.ProtectedApiKey,
        };
        if (!string.IsNullOrWhiteSpace(_apiKey.Password)) updated = _store.WithServiceApiKey(updated, _apiKey.Password);
        profiles[index] = updated;
        return profiles;
    }

    private async Task RefreshModelsAsync()
    {
        if (_serviceBusy || _windowClosed) return;
        if (_previewOnly && !_allowModelRefreshInPreview) { SetOperationStatus(T("Model refresh is disabled in developer preview.")); return; }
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
            SetOperationStatus(T("Loading model names…"));
            using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            var names = await EasyDictModelCatalog.FetchAsync(http, profile, _store.ReadServiceApiKey(profile), operation.Token);
            if (_windowClosed) return;
            _model.Items.Clear();
            foreach (var name in names.Distinct(StringComparer.OrdinalIgnoreCase))
                _model.Items.Add(new ComboBoxItem { Content = name, Tag = name });
            _model.Text = profile.Model;
            SetOperationStatus(names.Count == 0 ? T("No models were returned. Enter a model name manually.") : T("Loaded {0} model names.", names.Count));
        }
        catch (OperationCanceledException)
        {
            if (!_windowClosed)
                SetOperationStatus(_windowLifetime.IsCancellationRequested ? "" : T("Model list request timed out."));
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidOperationException or Easydict.TranslationService.TranslationException)
        {
            if (!_windowClosed) SetOperationStatus(T("Model list could not be loaded. Check the service configuration and try again."));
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
        if (_previewOnly) { _connectionStatus.Text = T("Connection tests are disabled in developer preview."); return; }
        var profiles = FlushSelectedProfile(_workingProfiles);
        var profile = profiles.FirstOrDefault(p => p.Id == _editingProfileId);
        if (profile is null) { _connectionStatus.Text = T("Add this profile first."); return; }
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(_windowLifetime.Token);
        operation.CancelAfter(TimeSpan.FromSeconds(20));
        using var operationLease = _operationRegistry.Track(operation);
        _serviceOperationCancellation = operation;
        try
        {
            SetServiceBusy(true);
            _connectionStatus.Text = T("Testing…");
            using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            var prompt = new CorrectionPromptOptions(
                SelectedComboTag(_targetLanguage, "auto"), SelectedComboTag(_tonePreset, "default"), _customPrompt.Text);
            var provider = EasyDictProviderFactory.Create(http, profile, _store.ReadServiceApiKey(profile), prompt, TimeSpan.FromSeconds(20));
            await provider.CorrectAsync("This sentence are only a connection test.", operation.Token);
            if (!_windowClosed)
            {
                _connectionStatus.Text = T("Connected");
                _connectionStatus.Foreground = Brush("#3A9A61");
            }
        }
        catch (OperationCanceledException)
        {
            if (!_windowClosed)
            {
                _connectionStatus.Text = _windowLifetime.IsCancellationRequested ? "" : T("Timed out");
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
                _connectionStatus.Text = T("Could not connect; check the settings.");
                _connectionStatus.Foreground = Brush("#D24B4B");
            }
        }
        finally
        {
            if (ReferenceEquals(_serviceOperationCancellation, operation)) _serviceOperationCancellation = null;
            if (!_windowClosed) SetServiceBusy(false);
        }
    }

    private async Task ProbeMagpieAsync()
    {
        if (_serviceBusy || _windowClosed) return;
        if (_previewOnly) { _connectionStatus.Text = T("Magpie probing is disabled in developer preview."); return; }

        var profiles = FlushSelectedProfile(_workingProfiles);
        var profile = profiles.FirstOrDefault(p => p.Id == _editingProfileId);
        if (profile is null) { _connectionStatus.Text = T("Add this profile first."); return; }
        if (profile.Provider != "magpie") return;

        using var operation = CancellationTokenSource.CreateLinkedTokenSource(_windowLifetime.Token);
        operation.CancelAfter(TimeSpan.FromSeconds(20));
        using var operationLease = _operationRegistry.Track(operation);
        _serviceOperationCancellation = operation;
        try
        {
            SetServiceBusy(true);
            _connectionStatus.Text = T("Probing Magpie…");
            _connectionStatus.Foreground = _mutedBrush;

            using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            using var response = await http.GetAsync(EasyDictModelCatalog.GetMagpieProbeEndpoint(profile.Endpoint), operation.Token);
            response.EnsureSuccessStatusCode();
            await using var responseStream = await response.Content.ReadAsStreamAsync(operation.Token);
            using var document = await JsonDocument.ParseAsync(responseStream, cancellationToken: operation.Token);
            if (!document.RootElement.TryGetProperty("name", out var name) ||
                !string.Equals(name.GetString(), "magpie", StringComparison.OrdinalIgnoreCase))
            {
                _connectionStatus.Text = T("The endpoint did not identify as Magpie.");
                _connectionStatus.Foreground = Brush("#D24B4B");
                return;
            }

            var names = await EasyDictModelCatalog.FetchAsync(http, profile, _store.ReadServiceApiKey(profile), operation.Token);
            if (_windowClosed) return;
            _model.Items.Clear();
            foreach (var id in names.Distinct(StringComparer.OrdinalIgnoreCase))
                _model.Items.Add(new ComboBoxItem { Content = id, Tag = id });
            _model.Text = profile.Model;
            _connectionStatus.Text = names.Count == 0
                ? T("Connected to Magpie, but no models or route groups are enabled.")
                : T("Connected to Magpie; loaded {0} model and route group options.", names.Count);
            _connectionStatus.Foreground = Brush("#3A9A61");
        }
        catch (OperationCanceledException)
        {
            if (!_windowClosed)
            {
                _connectionStatus.Text = _windowLifetime.IsCancellationRequested ? "" : T("Timed out");
                _connectionStatus.Foreground = Brush("#CF8A27");
            }
        }
        catch
        {
            if (!_windowClosed)
            {
                _connectionStatus.Text = T("Could not connect to Magpie; check the endpoint and access key.");
                _connectionStatus.Foreground = Brush("#D24B4B");
            }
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

    private string ConnectionFailure(string provider, Easydict.TranslationService.TranslationException exception)
    {
        if (provider != "codex") return T("Request failed; check the endpoint, model, and credentials.");
        return exception.ErrorCode switch
        {
            Easydict.TranslationService.TranslationErrorCode.InvalidApiKey => T("Codex is not signed in or its credentials are missing. Run codex login, then test again."),
            Easydict.TranslationService.TranslationErrorCode.InvalidModel => T("This model is unavailable to Codex. Refresh the local model list or choose another model."),
            Easydict.TranslationService.TranslationErrorCode.RateLimited => T("Codex usage limit reached. Try again later."),
            Easydict.TranslationService.TranslationErrorCode.Timeout => T("Codex request timed out. Try again or increase the timeout."),
            Easydict.TranslationService.TranslationErrorCode.ServiceUnavailable when exception.Message.Contains("must be updated", StringComparison.OrdinalIgnoreCase)
                => T("This Codex CLI version is not compatible. Update Codex CLI and try again."),
            Easydict.TranslationService.TranslationErrorCode.ServiceUnavailable => T("Codex CLI could not start. Check the installation and executable path."),
            _ => T("Codex request failed. Check the selected model and local Codex login."),
        };
    }

    private void SetServiceBusy(bool busy)
    {
        _serviceBusy = busy;
        _serviceSelector.IsEnabled = !busy;
        _providerPicker.IsEnabled = !busy;
        _serviceName.IsEnabled = !busy;
        _endpoint.IsEnabled = !busy;
        _model.IsEnabled = !busy;
        _executablePath.IsEnabled = !busy;
        _apiKey.IsEnabled = !busy;
        _useAsDefault.IsEnabled = !busy;
        _addProfileButton?.SetCurrentValue(IsEnabledProperty, !busy);
        _probeMagpie.IsEnabled = !busy && !_previewOnly && SelectedComboTag(_providerPicker, "custom-openai") == "magpie";
        RefreshDraftActions();
        _refreshModels.IsEnabled = !busy && (!_previewOnly || _allowModelRefreshInPreview) && (AiServiceCatalog.Get(SelectedComboTag(_providerPicker, "custom-openai")).ModelSource is "Live provider catalog" or "Refresh from running server" or "Static suggestions" or "CLI discovery on explicit request");
        _testConnection.IsEnabled = !busy && !_previewOnly;
    }

    private Border MakeCard(string title, string description, params FrameworkElement[] rows)
    {
        var content = new StackPanel();
        foreach (var row in rows) content.Children.Add(row);
        var group = new StackPanel();
        group.Children.Add(new TextBlock { Text = T(title), FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = _textBrush });
        group.Children.Add(new TextBlock { Text = T(description), FontSize = 13, Foreground = _mutedBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 10) });
        group.Children.Add(new Border
        {
            Background = _cardBrush,
            BorderBrush = _lineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 4, 14, 4),
            Child = content,
        });
        return new Border { Child = group };
    }

    private FrameworkElement CompletionSoundRow()
    {
        var preview = MakeButton("Play sound", primary: false);
        preview.Margin = new Thickness(8, 0, 0, 0);
        preview.VerticalAlignment = System.Windows.VerticalAlignment.Center;
        preview.Click += (_, _) => TrayController.PlayGlassLikeSuccessSound();
        var row = new DockPanel();
        DockPanel.SetDock(preview, Dock.Right);
        row.Children.Add(preview);
        row.Children.Add(SettingRow("Completion sound", "Play a short system sound after a correction finishes.", _playSound));
        return row;
    }

    private FrameworkElement SettingRow(string title, string subtitle, UIElement control)
    {
        if (control is ComboBox comboBox) StyleCombo(comboBox);
        if (control is CheckBox checkBox) StyleCheckBox(checkBox);
        var grid = new Grid { Margin = new Thickness(0, 9, 0, 9) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var text = new StackPanel { Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = System.Windows.VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = T(title), Foreground = _textBrush, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        text.Children.Add(new TextBlock { Text = T(subtitle), Foreground = _mutedBrush, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        if (control is not CheckBox) grid.Children.Add(text);
        if (control is FrameworkElement frameworkElement)
        {
            frameworkElement.VerticalAlignment = System.Windows.VerticalAlignment.Center;
            frameworkElement.HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch;
        }
        var isLongEditor = control is TextBox textBox && textBox.AcceptsReturn;
        if (control is CheckBox toggle)
        {
            toggle.HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch;
            toggle.MinHeight = 36;
            toggle.Margin = new Thickness(0, 2, 0, 2);
            toggle.Content = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = T(title), Foreground = _textBrush },
                    new TextBlock { Text = T(subtitle), Foreground = _mutedBrush, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) },
                },
            };
            toggle.Padding = new Thickness(6, 3, 6, 3);
            toggle.HorizontalContentAlignment = System.Windows.HorizontalAlignment.Left;
            Grid.SetColumnSpan(toggle, 2);
            grid.Children.Add(toggle);
        }
        else
        {
            Grid.SetRow(control, 1);
            Grid.SetColumn(control, 1);
            Grid.SetColumnSpan(text, 1);
            Grid.SetRow(text, 0);
        }
        if (control is not CheckBox) grid.Children.Add(control);
        grid.SizeChanged += (_, _) =>
        {
            var narrow = grid.ActualWidth < 460;
            grid.ColumnDefinitions[0].Width = narrow ? new GridLength(1, GridUnitType.Star) : new GridLength(0.58, GridUnitType.Star);
            grid.ColumnDefinitions[1].Width = narrow ? new GridLength(0) : new GridLength(0.42, GridUnitType.Star);
            if (control is not CheckBox && !isLongEditor)
            {
                Grid.SetRow(control, narrow ? 1 : 0);
                Grid.SetColumn(control, narrow ? 0 : 1);
                Grid.SetColumnSpan(control, narrow ? 2 : 1);
                Grid.SetRow(text, 0);
                Grid.SetColumnSpan(text, narrow ? 2 : 1);
            }
            if (control is CheckBox)
                Grid.SetColumnSpan(control, 2);
        };
        var border = new Border { BorderBrush = _lineBrush, BorderThickness = new Thickness(0, 0, 0, 1), Child = grid };
        border.Margin = new Thickness(0, 0, 0, 1);
        return border;
    }

    private FrameworkElement CustomPromptExpander()
    {
        var promptHeader = new StackPanel();
        var promptHeaderTitle = new TextBlock { Text = T("Custom instructions"), Foreground = _textBrush };
        var promptHeaderStatus = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(_customPrompt.Text) ? T("No custom instructions") : T("Custom instructions are set"),
            Foreground = _mutedBrush,
            FontSize = 11,
            Margin = new Thickness(0, 2, 0, 0),
        };
        promptHeader.Children.Add(promptHeaderTitle);
        promptHeader.Children.Add(promptHeaderStatus);
        _customPrompt.TextChanged += (_, _) =>
            promptHeaderStatus.Text = string.IsNullOrWhiteSpace(_customPrompt.Text) ? T("No custom instructions") : T("Custom instructions are set");
        _customPromptOptions = new Expander
        {
            Header = promptHeader,
            IsExpanded = false,
            Foreground = _textBrush,
            Margin = new Thickness(0, 5, 0, 4),
        };
        var promptContent = new StackPanel();
        promptContent.Children.Add(PromptEditor());
        _customPromptOptions.Content = promptContent;
        return _customPromptOptions;
    }

    private void UpdateSavedDefaultServiceLabel()
    {
        var profile = _currentSettings.AiServices.FirstOrDefault(item => item.Id == _currentSettings.DefaultServiceId);
        _savedDefaultService.Text = profile is null
            ? T("Saved default service: none")
            : T("Saved default service: {0} · {1}", profile.Name, AiServiceCatalog.Get(profile.Provider).Name);
    }

    private FrameworkElement OpacityRow()
    {
        var grid = new Grid { Margin = new Thickness(0, 8, 0, 7) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = T("Background opacity"), Foreground = _textBrush });
        text.Children.Add(new TextBlock { Text = T("Lower values let more of the desktop show through."), Foreground = _mutedBrush, FontSize = 12, Margin = new Thickness(0, 3, 0, 0) });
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
        grid.SizeChanged += (_, _) =>
        {
            var narrow = grid.ActualWidth < 680;
            Grid.SetColumn(text, 0);
            Grid.SetColumnSpan(text, narrow ? 2 : 1);
            Grid.SetColumn(controls, narrow ? 0 : 1);
            Grid.SetRow(controls, narrow ? 1 : 0);
            Grid.SetColumnSpan(controls, narrow ? 2 : 1);
        };
        return new Border { BorderBrush = _lineBrush, BorderThickness = new Thickness(0, 0, 0, 1), Child = grid, Margin = new Thickness(0, 0, 0, 1) };
    }

    private FrameworkElement PreviewRow()
    {
        var grid = new Grid { Margin = new Thickness(0, 11, 0, 7) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var label = new TextBlock { Text = T("Preview"), Foreground = _mutedBrush, VerticalAlignment = System.Windows.VerticalAlignment.Center };
        grid.Children.Add(label);
        _opacityPreviewText.Text = T("GhostEdit correction preview");
        _opacityPreviewText.Foreground = _textBrush;
        _opacityPreviewText.Margin = new Thickness(12, 9, 12, 9);
        _opacityPreview.Child = _opacityPreviewText;
        _opacityPreview.BorderBrush = _lineBrush;
        _opacityPreview.BorderThickness = new Thickness(1);
        _opacityPreview.CornerRadius = new CornerRadius(7);
        Grid.SetColumn(_opacityPreview, 1);
        grid.Children.Add(_opacityPreview);
        grid.SizeChanged += (_, _) =>
        {
            var narrow = grid.ActualWidth < 680;
            Grid.SetRow(_opacityPreview, narrow ? 1 : 0);
            Grid.SetColumn(_opacityPreview, narrow ? 0 : 1);
            Grid.SetColumnSpan(_opacityPreview, narrow ? 2 : 1);
            Grid.SetRow(label, 0);
            Grid.SetColumn(label, 0);
            Grid.SetColumnSpan(label, narrow ? 2 : 1);
        };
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
        box.FontSize = 13;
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
        box.FontSize = 13;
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
        var root = new FrameworkElementFactory(typeof(Grid), "Layout");
        root.SetValue(Grid.BackgroundProperty, System.Windows.Media.Brushes.Transparent);
        root.SetValue(FrameworkElement.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Stretch);
        root.SetValue(FrameworkElement.VerticalAlignmentProperty, System.Windows.VerticalAlignment.Stretch);
        root.AddHandler(FrameworkElement.LoadedEvent, new RoutedEventHandler((sender, _) =>
        {
            if (sender is Grid layout && layout.ColumnDefinitions.Count == 0)
            {
                layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }
        }));
        var indicator = new FrameworkElementFactory(typeof(Border), "Indicator");
        indicator.SetValue(FrameworkElement.WidthProperty, 17d);
        indicator.SetValue(FrameworkElement.HeightProperty, 17d);
        indicator.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 8, 0));
        indicator.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
        indicator.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        indicator.SetValue(Border.BorderBrushProperty, _lineBrush);
        indicator.SetValue(Border.BackgroundProperty, _inputBrush);
        indicator.SetValue(FrameworkElement.RenderTransformOriginProperty, new System.Windows.Point(0.5, 0.5));
        indicator.SetValue(UIElement.RenderTransformProperty, new ScaleTransform());
        var mark = new FrameworkElementFactory(typeof(TextBlock), "Mark");
        mark.SetValue(TextBlock.TextProperty, "✓");
        mark.SetValue(TextBlock.FontSizeProperty, 11d);
        mark.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
        mark.SetValue(TextBlock.ForegroundProperty, _accentForegroundBrush);
        mark.SetValue(TextBlock.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Center);
        mark.SetValue(TextBlock.VerticalAlignmentProperty, System.Windows.VerticalAlignment.Center);
        mark.SetValue(FrameworkElement.RenderTransformOriginProperty, new System.Windows.Point(0.5, 0.5));
        mark.SetValue(UIElement.RenderTransformProperty, new ScaleTransform(0.75, 0.75));
        mark.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
        indicator.AppendChild(mark);
        indicator.SetValue(Grid.ColumnProperty, 0);
        root.AppendChild(indicator);
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetBinding(ContentPresenter.ContentProperty, new System.Windows.Data.Binding("Content") { RelativeSource = RelativeSource.TemplatedParent });
        presenter.SetBinding(ContentPresenter.ContentTemplateProperty, new System.Windows.Data.Binding("ContentTemplate") { RelativeSource = RelativeSource.TemplatedParent });
        presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, System.Windows.VerticalAlignment.Center);
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Stretch);
        presenter.SetValue(Grid.ColumnProperty, 1);
        root.AppendChild(presenter);
        var template = new ControlTemplate(typeof(CheckBox)) { VisualTree = root };
        var selected = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
        selected.Setters.Add(new Setter(Border.BackgroundProperty, _accentBrush, "Indicator"));
        selected.Setters.Add(new Setter(Border.BorderBrushProperty, _accentBrush, "Indicator"));
        selected.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "Mark"));
        if (SystemParameters.ClientAreaAnimation)
        {
            selected.EnterActions.Add(new BeginStoryboard { Storyboard = CheckboxCheckStoryboard() });
            selected.ExitActions.Add(new BeginStoryboard { Storyboard = CheckboxUncheckStoryboard() });
        }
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
            Content = T(title),
            Padding = new Thickness(13, 7, 13, 7),
            Foreground = primary ? System.Windows.Media.Brushes.White : _textBrush,
            Background = primary ? _accentBrush : _cardBrush,
            BorderBrush = primary ? _accentBrush : _lineBrush,
            BorderThickness = new Thickness(1),
            Cursor = System.Windows.Input.Cursors.Hand,
            FontWeight = FontWeights.Normal,
            FontSize = 13,
            MinHeight = 32,
        };
        button.Template = RoundedButtonTemplate(7, primary);
        return button;
    }

    private void StyleButton(Button button, bool primary)
    {
        if (button.Content is string title) button.Content = T(title);
        button.Padding = new Thickness(10, 5, 10, 5);
        button.MinHeight = 32;
        button.FontSize = 13;
        button.FontWeight = FontWeights.Normal;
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
        border.SetValue(UIElement.RenderTransformOriginProperty, new System.Windows.Point(0.5, 0.5));
        border.SetValue(UIElement.RenderTransformProperty, new ScaleTransform());
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = RelativeSource.TemplatedParent });
        border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = RelativeSource.TemplatedParent });
        border.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = RelativeSource.TemplatedParent });
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetBinding(FrameworkElement.HorizontalAlignmentProperty, new System.Windows.Data.Binding("HorizontalContentAlignment") { RelativeSource = RelativeSource.TemplatedParent });
        presenter.SetBinding(FrameworkElement.VerticalAlignmentProperty, new System.Windows.Data.Binding("VerticalContentAlignment") { RelativeSource = RelativeSource.TemplatedParent });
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
        if (SystemParameters.ClientAreaAnimation)
        {
            AddScaleEvent(template, UIElement.MouseEnterEvent, 1.015, 1.015, 100);
            AddScaleEvent(template, UIElement.MouseLeaveEvent, 1.0, 1.0, 120);
            AddScaleEvent(template, System.Windows.Input.Mouse.MouseDownEvent, 0.97, 0.97, 65);
            AddScaleEvent(template, System.Windows.Input.Mouse.MouseUpEvent, 1.0, 1.0, 110);
        }
        return template;
    }

    private static Storyboard CheckboxCheckStoryboard()
    {
        var storyboard = new Storyboard();
        var ease = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.15 };
        var opacity = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease };
        Storyboard.SetTargetName(opacity, "Mark");
        Storyboard.SetTargetProperty(opacity, new PropertyPath(UIElement.OpacityProperty));
        storyboard.Children.Add(opacity);
        foreach (var property in new[] { "(UIElement.RenderTransform).(ScaleTransform.ScaleX)", "(UIElement.RenderTransform).(ScaleTransform.ScaleY)" })
        {
            var scale = new DoubleAnimation(0.72, 1, TimeSpan.FromMilliseconds(170)) { EasingFunction = ease };
            Storyboard.SetTargetName(scale, "Mark");
            Storyboard.SetTargetProperty(scale, new PropertyPath(property));
            storyboard.Children.Add(scale);
        }
        return storyboard;
    }

    private static Storyboard CheckboxUncheckStoryboard()
    {
        var storyboard = new Storyboard();
        foreach (var property in new[] { "(UIElement.RenderTransform).(ScaleTransform.ScaleX)", "(UIElement.RenderTransform).(ScaleTransform.ScaleY)" })
        {
            var scale = new DoubleAnimation(1.05, 1, TimeSpan.FromMilliseconds(110))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            };
            Storyboard.SetTargetName(scale, "Indicator");
            Storyboard.SetTargetProperty(scale, new PropertyPath(property));
            storyboard.Children.Add(scale);
        }
        return storyboard;
    }

    private static void AddScaleEvent(ControlTemplate template, RoutedEvent routedEvent, double x, double y, int milliseconds)
    {
        var storyboard = new Storyboard();
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        foreach (var (property, value) in new[]
                 {
                     ("(UIElement.RenderTransform).(ScaleTransform.ScaleX)", x),
                     ("(UIElement.RenderTransform).(ScaleTransform.ScaleY)", y),
                 })
        {
            var animation = new DoubleAnimation(value, TimeSpan.FromMilliseconds(milliseconds)) { EasingFunction = ease };
            Storyboard.SetTargetName(animation, "Chrome");
            Storyboard.SetTargetProperty(animation, new PropertyPath(property));
            storyboard.Children.Add(animation);
        }
        var trigger = new EventTrigger(routedEvent);
        trigger.Actions.Add(new BeginStoryboard { Storyboard = storyboard });
        template.Triggers.Add(trigger);
    }

    private void UpdateOpacityPreview()
    {
        var alpha = (byte)Math.Round(Math.Clamp(_opacitySlider.Value, 0.10, 1) * 255);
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

    internal void ExpandPreviewProfileManagement()
    {
        if (_previewOnly && _profileManagement is not null)
        {
            _profileManagement.IsExpanded = true;
            if (_advancedServiceOptions is not null)
                _advancedServiceOptions.IsExpanded = true;
        }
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
            SetOperationStatus(T("Add Ctrl, Shift, Alt, or Win to the shortcut."));
            return;
        }
        _modifiers = 0;
        if ((modifiers & ModifierKeys.Control) != 0) _modifiers |= HotkeyDefaults.ModControl;
        if ((modifiers & ModifierKeys.Shift) != 0) _modifiers |= HotkeyDefaults.ModShift;
        if ((modifiers & ModifierKeys.Alt) != 0) _modifiers |= HotkeyDefaults.ModAlt;
        if ((modifiers & ModifierKeys.Windows) != 0) _modifiers |= HotkeyDefaults.ModWin;
        _virtualKey = (uint)KeyInterop.VirtualKeyFromKey(key);
        _hotkeyField.Text = GlobalHotkeyService.Format(_modifiers, _virtualKey);
        SetOperationStatus(T("Shortcut will be checked when you save."));
    }

    private void SaveSettings()
    {
        if (_previewOnly) return;
        if (_serviceBusy) { SetOperationStatus(T("Wait for the AI service check to finish.")); return; }
        _workingProfiles = FlushSelectedProfile(_workingProfiles);
        var defaultId = _workingDefaultServiceId;
        if (string.IsNullOrWhiteSpace(defaultId) || !_workingProfiles.Any(p => p.Id == defaultId))
            defaultId = _workingProfiles.FirstOrDefault()?.Id ?? "";
        var defaultProfile = _workingProfiles.FirstOrDefault(p => p.Id == defaultId);
        if (defaultProfile is null)
        {
            SelectPage("service", animate: true);
            SetOperationStatus(T("Add an AI service before saving settings."));
            return;
        }
        var defaultDefinition = AiServiceCatalog.Get(defaultProfile.Provider);
        if (defaultDefinition.UsesEndpoint && (!Uri.TryCreate(defaultProfile.Endpoint, UriKind.Absolute, out var endpoint) || endpoint.Scheme is not ("http" or "https")))
        {
            SelectPage("service", animate: true);
            SetOperationStatus(T("Enter a valid http or https endpoint for the default service."));
            return;
        }
        if (RequiresExplicitModel(defaultProfile) && string.IsNullOrWhiteSpace(defaultProfile.Model))
        {
            SelectPage("service", animate: true);
            SetOperationStatus(T("Enter a model name for the default service."));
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
            FloaterOpacity = Math.Clamp(_opacitySlider.Value, 0.10, 1.0),
            RequestTimeoutSeconds = SelectedComboInt(_timeout, 30),
            CustomPrompt = _customPrompt.Text.Trim(),
            DiagnosticLogging = _diagnosticLogging.IsChecked == true,
            InterfaceLanguage = SelectedComboTag(_interfaceLanguagePicker, AppText.SystemLanguage),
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
                SetOperationStatus(saveFailure is null ? T(error) : T("Settings could not be saved. Previous settings and shortcut remain active."));
                return;
            }

            var interfaceLanguageChanged = updated.InterfaceLanguage != _currentSettings.InterfaceLanguage;
            _currentSettings = updated;
            UpdateSavedDefaultServiceLabel();
            _workingDefaultServiceId = updated.DefaultServiceId;
            _workingProfiles = updated.AiServices.ToList();
            RebuildServiceSelector(_editingProfileId);
            _onSaved(updated);
            _apiKey.Clear();
            ShowServiceProfile(_workingProfiles.FirstOrDefault(p => p.Id == _editingProfileId));
            _savedDraft = CaptureDraft();
            SetOperationStatus(interfaceLanguageChanged
                ? T("Settings saved. Reopen Settings to apply the display language.")
                : T("Settings saved."));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or System.Security.Cryptography.CryptographicException)
        {
            SetOperationStatus(T("Settings could not be saved."));
        }
    }

    internal static bool RequiresExplicitModel(AiServiceProfile profile) =>
        !string.Equals(profile.Provider, "codex", StringComparison.Ordinal);

    private string T(string english, params object?[] args) => AppText.Get(english, _interfaceLanguage, args);

    private sealed class GridLengthAnimation : AnimationTimeline
    {
        public static readonly DependencyProperty FromProperty = DependencyProperty.Register(
            nameof(From), typeof(GridLength), typeof(GridLengthAnimation), new PropertyMetadata(new GridLength(0)));
        public static readonly DependencyProperty ToProperty = DependencyProperty.Register(
            nameof(To), typeof(GridLength), typeof(GridLengthAnimation), new PropertyMetadata(new GridLength(0)));
        public static readonly DependencyProperty EasingFunctionProperty = DependencyProperty.Register(
            nameof(EasingFunction), typeof(IEasingFunction), typeof(GridLengthAnimation));

        public GridLength From { get => (GridLength)GetValue(FromProperty); set => SetValue(FromProperty, value); }
        public GridLength To { get => (GridLength)GetValue(ToProperty); set => SetValue(ToProperty, value); }
        public IEasingFunction? EasingFunction { get => (IEasingFunction?)GetValue(EasingFunctionProperty); set => SetValue(EasingFunctionProperty, value); }
        public override Type TargetPropertyType => typeof(GridLength);
        protected override Freezable CreateInstanceCore() => new GridLengthAnimation();

        public override object GetCurrentValue(object defaultOriginValue, object defaultDestinationValue, AnimationClock animationClock)
        {
            var progress = animationClock.CurrentProgress ?? 1;
            if (EasingFunction is not null) progress = EasingFunction.Ease(progress);
            var start = From.IsAbsolute ? From.Value : ((GridLength)defaultOriginValue).Value;
            var end = To.IsAbsolute ? To.Value : ((GridLength)defaultDestinationValue).Value;
            return new GridLength(start + ((end - start) * progress));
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

    // Marks that are dark enough to disappear on the dark-theme card (#232327) ship a near-white
    // "<name>-dark.png" variant (see scripts/Generate-ProviderIcons.ps1). Others have only one icon.
    private static readonly HashSet<string> ProvidersWithDarkIcon = new(StringComparer.Ordinal) { "magpie" };

    private string ResolveProviderIcon(string iconName)
        => IsDarkMode() && ProvidersWithDarkIcon.Contains(iconName) ? iconName + "-dark" : iconName;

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

    private static System.Windows.Media.FontFamily WindowsUiFontFamily(string language)
    {
        var installed = System.Windows.Media.Fonts.SystemFontFamilies
            .ToDictionary(family => family.Source, StringComparer.OrdinalIgnoreCase);
        var preferredFamilies = string.Equals(language, AppText.SimplifiedChinese, StringComparison.OrdinalIgnoreCase)
            ? new[] { "Microsoft YaHei UI", "Microsoft YaHei", "Segoe UI" }
            : new[] { "Segoe UI", "Segoe UI Variable Text" };
        foreach (var preferred in preferredFamilies)
            if (installed.TryGetValue(preferred, out var family)) return family;
        return new System.Windows.Media.FontFamily(preferredFamilies[^1]);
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
            "magpie" => "magpie",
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
                Source = LoadProviderImage(ResolveProviderIcon(iconName)),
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

