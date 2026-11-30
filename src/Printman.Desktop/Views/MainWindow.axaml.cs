using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Printman.Core.Models;
using Printman.Desktop.Localization;
using Printman.Desktop.Resources;
using Printman.Desktop.Services;
using Printman.Desktop.Themes;
using Printman.Services;

namespace Printman.Desktop.Views;

public partial class MainWindow : Window
{
    private readonly DesktopServerManager _serverManager;
    private readonly WebUiPresenter _webUiPresenter;
    private readonly SettingsService _settingsService;
    private readonly UpdateChecker _updateChecker;

    private bool _isSuppressingUiEvents;
    private bool _hasPendingSettingsChanges;
    private bool _isQuitting;
    private string? _alertCopyCommand;
    private string? _activeWebUrl;
    private ServerRuntimeInfo? _activeRuntimeInfo;
    private AboutWindow? _aboutWindow;

    public MainWindow()
    {
        InitializeComponent();
        Loc.FollowFlowDirection(this);
        _serverManager = null!;
        _webUiPresenter = null!;
        _settingsService = new SettingsService(new Settings());
        _updateChecker = new UpdateChecker();
    }

    public MainWindow(
        DesktopServerManager serverManager,
        WebUiPresenter webUiPresenter,
        SettingsService settingsService,
        UpdateChecker? updateChecker = null)
    {
        InitializeComponent();
        Loc.FollowFlowDirection(this);
        _serverManager = serverManager;
        _webUiPresenter = webUiPresenter;
        _settingsService = settingsService;
        _updateChecker = updateChecker ?? new UpdateChecker();

        _settingsService.Changed += OnSettingsChangedFromService;

        LoadSettingsIntoControls();

        _serverManager.StateChanged += () => Dispatcher.UIThread.Post(RefreshView);
        _serverManager.EventReceived += evt => Dispatcher.UIThread.Post(() => AppendActivityEvent(evt));
        _updateChecker.Completed += OnUpdateCheckCompleted;

        Loc.CultureChanged += OnCultureChanged;
        Closed += (_, _) => Loc.CultureChanged -= OnCultureChanged;

        ApplyFooterUpdateState(_updateChecker.LastResult);
        RefreshView();
    }

    public void MarkQuitting() => _isQuitting = true;

    private void OnSettingsChangedFromService(object? source) =>
        Dispatcher.UIThread.Post(() => ReloadSettingsFromExternal(source));

    /// <summary>
    /// Reloads the controls after an external settings change. A change the window itself made
    /// is skipped, so keyboard focus survives the reload. An external (tray) change clears the
    /// pending-restart flag so the Apply and Restart bar hides.
    /// </summary>
    public void ReloadSettingsFromExternal(object? source = null)
    {
        if (ReferenceEquals(source, this))
        {
            return;
        }

        LoadSettingsIntoControls();
        RebuildPrintersList(_serverManager.InstalledPrinters);
        _hasPendingSettingsChanges = false;
        ApplyRestartButton.IsVisible = false;
    }

    public void ShowNotice(string message)
    {
        Dispatcher.UIThread.Post(() =>
        {
            AlertBanner.IsVisible = true;
            ApplyAlertStyle(ThemeKeys.AlertInfoBackground, ThemeKeys.AlertInfoBorder, ThemeKeys.AlertInfoForeground);
            AlertTitleText.Text = Strings.Alert_NoticeTitle;
            AlertBodyText.Text = message;
            AlertCopyButton.IsVisible = false;
            AlertRetryButton.IsVisible = false;
        });
    }

    public void PreviewConnectionInfo(ServerRuntimeInfo info)
    {
        _activeRuntimeInfo = info;
        UpdateConnectionPanels(DesktopServerState.Running, info);
        UpdateFooterStatus(DesktopServerState.Running, info);
    }

    public void ShowAboutWindow(bool checkForUpdates = false)
    {
        if (_aboutWindow != null)
        {
            _aboutWindow.Activate();
            return;
        }

        var about = new AboutWindow(_webUiPresenter, _updateChecker, checkForUpdates);
        about.Closed += (_, _) => _aboutWindow = null;
        _aboutWindow = about;

        if (IsVisible)
        {
            about.Show(this);
        }
        else
        {
            about.Show();
        }
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (!_isQuitting)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        _updateChecker.Completed -= OnUpdateCheckCompleted;
        _aboutWindow?.Close();
        base.OnClosing(e);
    }

    /// <summary>Re-renders every string that code sets (XAML text follows the culture through bindings).</summary>
    private void OnCultureChanged() =>
        Dispatcher.UIThread.Post(() =>
        {
            ApplyFooterUpdateState(_updateChecker.LastResult);
            RefreshView();
        });

    private void OnUpdateCheckCompleted(UpdateCheckResult result) =>
        Dispatcher.UIThread.Post(() => ApplyFooterUpdateState(result));

    private void ApplyFooterUpdateState(UpdateCheckResult? result)
    {
        if (result?.Status == UpdateCheckStatus.UpdateAvailable &&
            !string.IsNullOrEmpty(result.LatestVersion))
        {
            var updateLabel = Loc.Format(nameof(Strings.Footer_UpdateAvailable), result.LatestVersion);
            FooterUpdateButton.Content = updateLabel;
            AutomationProperties.SetName(FooterUpdateButton, updateLabel);
            FooterUpdateButton.IsVisible = true;
        }
        else
        {
            FooterUpdateButton.IsVisible = false;
        }
    }

    private void LoadSettingsIntoControls()
    {
        var settings = _settingsService.Current;
        _isSuppressingUiEvents = true;
        try
        {
            ShareAllCheckBox.IsChecked = settings.Sharing.ShareAllPrinters;
            EnableSharingCheckBox.IsChecked = settings.Sharing.Enabled;
            EnableWebUiCheckBox.IsChecked = settings.WebUi.Enabled;
            WebPortTextBox.Text = (settings.WebUi.Port > 0 ? settings.WebUi.Port : ServerDefaults.WebPort).ToString();
            RequirePinCheckBox.IsChecked = settings.WebUi.RequirePin;
            CustomPinTextBox.Text = settings.WebUi.Pin ?? "";
            AutoStartCheckBox.IsChecked = settings.General.AutoStartServer;
            UpdateOptionControlEnabledStates();
        }
        finally
        {
            _isSuppressingUiEvents = false;
        }
    }

    private void UpdateOptionControlEnabledStates()
    {
        bool sharingEnabled = EnableSharingCheckBox.IsChecked == true;
        ShareAllCheckBox.IsEnabled = sharingEnabled;
        PrintersListPanel.IsEnabled = sharingEnabled;
        PrintersListPanel.Opacity = sharingEnabled ? 1.0 : 0.55;

        bool webEnabled = EnableWebUiCheckBox.IsChecked == true;
        WebPortTextBox.IsEnabled = webEnabled;
        RequirePinCheckBox.IsEnabled = webEnabled;
        CustomPinTextBox.IsEnabled = webEnabled && RequirePinCheckBox.IsChecked == true;
    }

    private void SaveControlsToSettings()
    {
        int? port = int.TryParse(WebPortTextBox.Text?.Trim(), out int parsed) && parsed is >= 1 and <= 65535
            ? parsed
            : null;

        _settingsService.Update(s =>
        {
            s.Sharing.ShareAllPrinters = ShareAllCheckBox.IsChecked == true;
            s.Sharing.Enabled = EnableSharingCheckBox.IsChecked == true;
            s.WebUi.Enabled = EnableWebUiCheckBox.IsChecked == true;
            if (port is int p)
            {
                s.WebUi.Port = p;
            }
            s.WebUi.RequirePin = RequirePinCheckBox.IsChecked == true;
            s.WebUi.Pin = string.IsNullOrWhiteSpace(CustomPinTextBox.Text)
                ? null
                : CustomPinTextBox.Text.Trim();
            s.General.AutoStartServer = AutoStartCheckBox.IsChecked == true;
        }, this);

        if (port is null)
        {
            _isSuppressingUiEvents = true;
            try
            {
                WebPortTextBox.Text = _settingsService.Current.WebUi.Port.ToString();
            }
            finally
            {
                _isSuppressingUiEvents = false;
            }
        }
    }

    private bool TryValidatePin([System.Diagnostics.CodeAnalysis.NotNullWhen(false)] out string? notice)
    {
        notice = null;
        if (RequirePinCheckBox.IsChecked != true)
        {
            return true;
        }

        var raw = CustomPinTextBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return true; // auto-generated 6-digit PIN
        }

        if (raw.Length is >= 4 and <= 8)
        {
            return true;
        }

        notice = Strings.Alert_CustomPinInvalid;
        return false;
    }

    private void RefreshView()
    {
        var state = _serverManager.State;
        var info = _serverManager.RuntimeInfo;
        var printers = _serverManager.InstalledPrinters;

        _activeRuntimeInfo = state == DesktopServerState.Running ? info : null;

        RebuildPrintersList(printers);
        UpdateStatusHeader(state, info);
        UpdateAlertBanner(state, info);
        UpdateConnectionPanels(state, info);
        UpdateFooterStatus(state, info);
        ApplyRestartButton.IsVisible = _hasPendingSettingsChanges && state == DesktopServerState.Running;
    }

    private void UpdateFooterStatus(DesktopServerState state, ServerRuntimeInfo? info)
    {
        switch (state)
        {
            case DesktopServerState.Running:
                if (info != null)
                {
                    var parts = new List<string>();
                    if (info.SharingEnabled)
                    {
                        parts.Add(Loc.Plural("Footer_Sharing", info.SharedPrinters.Count));
                        parts.Add(Loc.Format(nameof(Strings.Footer_Ipp), info.IppPort));
                    }
                    if (info.WebUiEnabled)
                    {
                        parts.Add(Loc.Format(nameof(Strings.Footer_WebUi), info.WebPort));
                    }
                    var summary = parts.Count > 0 ? string.Join(Strings.List_Separator, parts) : Strings.Footer_Active;
                    FooterStatusText.Text = Loc.Format(nameof(Strings.Footer_Running), summary);
                }
                else
                {
                    FooterStatusText.Text = Strings.Footer_RunningBare;
                }
                break;

            case DesktopServerState.Starting:
                FooterStatusText.Text = Strings.Starting_Services;
                break;

            case DesktopServerState.CupsUnavailable:
                FooterStatusText.Text = Strings.Footer_CupsUnavailable;
                break;

            case DesktopServerState.Error:
                FooterStatusText.Text = Strings.Footer_Error;
                break;

            default:
                FooterStatusText.Text = Strings.Footer_Stopped;
                break;
        }
    }

    private void UpdateStatusHeader(DesktopServerState state, ServerRuntimeInfo? info)
    {
        switch (state)
        {
            case DesktopServerState.Running:
                ApplyStatusBadge(ThemeKeys.StatusSuccess, ThemeKeys.StatusSuccessForeground);
                StatusBadgeText.Text = Strings.Status_Running;
                SetPrimaryAction(Strings.Action_StopSharing);
                PrimaryActionButton.IsEnabled = true;
                SubtitleText.Text = info != null
                    ? BuildRunningSubtitle(info)
                    : Strings.Subtitle_RunningFallback;
                break;

            case DesktopServerState.Starting:
                ApplyStatusBadge(ThemeKeys.StatusWarning, ThemeKeys.StatusWarningForeground);
                StatusBadgeText.Text = Strings.Status_Starting;
                SetPrimaryAction(Strings.Status_Starting);
                PrimaryActionButton.IsEnabled = false;
                SubtitleText.Text = Strings.Starting_Services;
                break;

            case DesktopServerState.CupsUnavailable:
                ApplyStatusBadge(ThemeKeys.StatusError, ThemeKeys.StatusErrorForeground);
                StatusBadgeText.Text = Strings.Status_CupsUnavailable;
                SetPrimaryAction(Strings.Action_RetryStart);
                PrimaryActionButton.IsEnabled = true;
                SubtitleText.Text = Strings.Subtitle_CupsUnavailable;
                break;

            case DesktopServerState.Error:
                ApplyStatusBadge(ThemeKeys.StatusError, ThemeKeys.StatusErrorForeground);
                StatusBadgeText.Text = Strings.Status_Error;
                SetPrimaryAction(Strings.Action_StartSharing);
                PrimaryActionButton.IsEnabled = true;
                SubtitleText.Text = Strings.Subtitle_Error;
                break;

            default:
                ApplyStatusBadge(ThemeKeys.StatusNeutral, ThemeKeys.StatusNeutralForeground);
                StatusBadgeText.Text = Strings.Status_Stopped;
                SetPrimaryAction(Strings.Action_StartSharing);
                PrimaryActionButton.IsEnabled = true;
                SubtitleText.Text = Strings.Subtitle_Stopped;
                break;
        }

        OpenWebUiButton.IsEnabled = state == DesktopServerState.Running &&
                                    info?.WebUiEnabled == true &&
                                    !string.IsNullOrEmpty(info.LocalUrl);
    }

    /// <summary>Binds the status badge to theme resources so it follows Light and Dark changes.</summary>
    private void ApplyStatusBadge(string backgroundKey, string foregroundKey)
    {
        StatusBadge.Bind(Border.BackgroundProperty, this.GetResourceObservable(backgroundKey));
        StatusBadgeText.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable(foregroundKey));
    }

    /// <summary>Binds the alert banner and its texts to theme resources.</summary>
    private void ApplyAlertStyle(string backgroundKey, string borderKey, string foregroundKey)
    {
        AlertBanner.Bind(Border.BackgroundProperty, this.GetResourceObservable(backgroundKey));
        AlertBanner.Bind(Border.BorderBrushProperty, this.GetResourceObservable(borderKey));
        AlertTitleText.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable(foregroundKey));
        AlertBodyText.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable(foregroundKey));
    }

    private void SetPrimaryAction(string text)
    {
        PrimaryActionButton.Content = text;
        AutomationProperties.SetName(PrimaryActionButton, text);
    }

    private static string BuildRunningSubtitle(ServerRuntimeInfo info)
    {
        var parts = new List<string>();
        if (info.SharingEnabled)
        {
            parts.Add(Loc.Format(nameof(Strings.Subtitle_Sharing), info.SharedPrinters.Count, info.IppPort));
        }
        if (info.WebUiEnabled)
        {
            parts.Add(Loc.Format(nameof(Strings.Subtitle_WebUi), info.WebPort));
        }
        return string.Join(Strings.List_Separator, parts);
    }

    private void UpdateAlertBanner(DesktopServerState state, ServerRuntimeInfo? info)
    {
        _alertCopyCommand = null;

        if (state == DesktopServerState.CupsUnavailable && _serverManager.CupsDiagnosticLines.Count > 0)
        {
            AlertBanner.IsVisible = true;
            ApplyAlertStyle(ThemeKeys.AlertErrorBackground, ThemeKeys.AlertErrorBorder, ThemeKeys.AlertErrorForeground);
            AlertTitleText.Text = Strings.Alert_CupsTitle;
            AlertBodyText.Text = string.Join(Environment.NewLine, _serverManager.CupsDiagnosticLines.Where(l => !string.IsNullOrWhiteSpace(l)));

            var cmdLine = _serverManager.CupsDiagnosticLines.FirstOrDefault(l => l.TrimStart().StartsWith("sudo ", StringComparison.Ordinal));
            if (cmdLine != null)
            {
                _alertCopyCommand = cmdLine.Trim();
                AlertCopyButton.IsVisible = true;
            }
            else
            {
                AlertCopyButton.IsVisible = false;
            }
            AlertRetryButton.IsVisible = true;
            return;
        }

        if (state == DesktopServerState.Error && !string.IsNullOrWhiteSpace(_serverManager.ErrorMessage))
        {
            AlertBanner.IsVisible = true;
            ApplyAlertStyle(ThemeKeys.AlertErrorBackground, ThemeKeys.AlertErrorBorder, ThemeKeys.AlertErrorForeground);
            AlertTitleText.Text = Strings.Alert_StartupErrorTitle;
            AlertBodyText.Text = _serverManager.ErrorMessage;
            AlertCopyButton.IsVisible = false;
            AlertRetryButton.IsVisible = true;
            return;
        }

        if (state == DesktopServerState.Running && info != null && info.Warnings.Count > 0)
        {
            AlertBanner.IsVisible = true;
            ApplyAlertStyle(ThemeKeys.AlertWarningBackground, ThemeKeys.AlertWarningBorder, ThemeKeys.AlertWarningForeground);
            AlertTitleText.Text = Strings.Alert_NetworkTitle;
            AlertBodyText.Text = string.Join(Environment.NewLine, info.Warnings);
            AlertCopyButton.IsVisible = false;
            AlertRetryButton.IsVisible = false;
            return;
        }

        AlertBanner.IsVisible = false;
    }

    private void RebuildPrintersList(IReadOnlyList<PrinterInfo> printers)
    {
        PrintersListPanel.Children.Clear();
        if (printers.Count == 0)
        {
            var emptyText = new TextBlock
            {
                Text = Strings.Printers_None,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap
            };
            emptyText.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable(ThemeKeys.TextMuted));
            PrintersListPanel.Children.Add(emptyText);
            return;
        }

        var selectedSet = new HashSet<string>(_settingsService.Current.Sharing.SelectedPrinters, StringComparer.OrdinalIgnoreCase);
        if (selectedSet.Count == 0 && printers.FirstOrDefault(p => p.IsDefault) is { } defaultPrinter)
        {
            selectedSet.Add(defaultPrinter.Name);
        }

        bool shareAll = _settingsService.Current.Sharing.ShareAllPrinters;
        var usedIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var printer in printers)
        {
            var name = printer.Name;
            var label = printer.IsDefault ? Loc.Format(nameof(Strings.Printer_Default), name) : name;
            var cb = new CheckBox
            {
                Content = label,
                Tag = name,
                IsChecked = shareAll || selectedSet.Contains(name),
                IsEnabled = !shareAll
            };
            AutomationProperties.SetAutomationId(cb, UniqueId(AutomationIds.PrinterCheckBox(name), usedIds));
            AutomationProperties.SetName(cb, Loc.Format(nameof(Strings.A11y_SharePrinter), name));

            cb.IsCheckedChanged += (_, _) =>
            {
                if (_isSuppressingUiEvents) return;

                var selected = PrintersListPanel.Children
                    .OfType<CheckBox>()
                    .Where(box => box.IsChecked == true && box.Tag is string)
                    .Select(box => (string)box.Tag!)
                    .ToList();

                _settingsService.Update(s => s.Sharing.SelectedPrinters = selected, this);

                if (_serverManager.State == DesktopServerState.Running)
                {
                    _hasPendingSettingsChanges = true;
                    ApplyRestartButton.IsVisible = true;
                }
            };

            PrintersListPanel.Children.Add(cb);
        }
    }

    /// <summary>Returns <paramref name="id"/>, or the id with a numeric suffix when it was already used.</summary>
    private static string UniqueId(string id, HashSet<string> used)
    {
        var candidate = id;
        for (int n = 2; !used.Add(candidate); n++)
        {
            candidate = $"{id}-{n}";
        }
        return candidate;
    }

    private void UpdateConnectionPanels(DesktopServerState state, ServerRuntimeInfo? info)
    {
        if (state != DesktopServerState.Running || info == null)
        {
            IdleInfoPanel.IsVisible = true;
            RunningContentGrid.IsVisible = false;
            WebConnectionPanel.IsVisible = false;
            SharedPrintersPanel.IsVisible = false;
            _activeWebUrl = null;
            return;
        }

        IdleInfoPanel.IsVisible = false;
        RunningContentGrid.IsVisible = true;

        // Web UI + QR code
        if (info.WebUiEnabled)
        {
            WebConnectionPanel.IsVisible = true;
            var urls = info.LanUrls.Count > 0
                ? info.LanUrls
                : (info.LocalUrl != null ? [info.LocalUrl] : Array.Empty<string>());

            _isSuppressingUiEvents = true;
            try
            {
                if (urls.Count > 1)
                {
                    LanUrlSelector.IsVisible = true;
                    SingleLanUrlBorder.IsVisible = false;
                    LanUrlSelector.ItemsSource = urls;
                    LanUrlSelector.SelectedIndex = 0;
                    _activeWebUrl = urls[0];
                }
                else if (urls.Count == 1)
                {
                    LanUrlSelector.IsVisible = false;
                    LanUrlSelector.ItemsSource = null;
                    SingleLanUrlBorder.IsVisible = true;
                    SingleLanUrlText.Text = urls[0];
                    _activeWebUrl = urls[0];
                }
                else
                {
                    LanUrlSelector.IsVisible = false;
                    SingleLanUrlBorder.IsVisible = false;
                    _activeWebUrl = null;
                }

                LanQrCode.Value = _activeWebUrl;
            }
            finally
            {
                _isSuppressingUiEvents = false;
            }

            if (info.RequireAuth && !string.IsNullOrEmpty(info.Pin))
            {
                PinDisplayBadge.IsVisible = true;
                PinLabelText.Text = Strings.Pin_Label;
                PinDisplayText.Text = info.Pin;
                PinDisplayText.IsVisible = true;
                CopyPinButton.IsVisible = true;
            }
            else
            {
                PinDisplayBadge.IsVisible = true;
                PinLabelText.Text = Strings.Pin_OpenAccess;
                PinDisplayText.Text = string.Empty;
                PinDisplayText.IsVisible = false;
                CopyPinButton.IsVisible = false;
            }
        }
        else
        {
            WebConnectionPanel.IsVisible = false;
            _activeWebUrl = null;
        }

        // Shared IPP endpoints
        if (info.SharingEnabled && info.SharedPrinters.Count > 0)
        {
            SharedPrintersPanel.IsVisible = true;
            RebuildSharedPrintersList(info);
        }
        else
        {
            SharedPrintersPanel.IsVisible = false;
            SharedPrintersLinksPanel.Children.Clear();
        }
    }

    private void RebuildSharedPrintersList(ServerRuntimeInfo info)
    {
        int count = info.SharedPrinters.Count;
        SharedPrintersCountText.Text = Loc.Plural("Shared_Count", count);
        SharedPrintersHeaderText.Text = info.MdnsActive
            ? Loc.Format(nameof(Strings.Shared_HeaderMdns), info.IppPort)
            : Loc.Format(nameof(Strings.Shared_HeaderManual), info.IppPort);

        var hostLabels = ExtractIppHostLabels(info);
        _isSuppressingUiEvents = true;
        try
        {
            if (hostLabels.Count > 1)
            {
                IppHostSelectorPanel.IsVisible = true;
                int prevIndex = IppHostSelector.SelectedIndex;
                IppHostSelector.ItemsSource = hostLabels;
                IppHostSelector.SelectedIndex = prevIndex >= 0 && prevIndex < hostLabels.Count ? prevIndex : 0;
            }
            else
            {
                IppHostSelectorPanel.IsVisible = false;
                IppHostSelector.ItemsSource = null;
            }
        }
        finally
        {
            _isSuppressingUiEvents = false;
        }

        RenderSharedPrinterCards(info);
    }

    private void RenderSharedPrinterCards(ServerRuntimeInfo info)
    {
        SharedPrintersLinksPanel.Children.Clear();

        int hostIndex = IppHostSelectorPanel.IsVisible && IppHostSelector.SelectedIndex >= 0
            ? IppHostSelector.SelectedIndex
            : 0;

        var usedIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var sp in info.SharedPrinters)
        {
            var ippUrl = sp.IppUrls.Count > 0
                ? sp.IppUrls[Math.Clamp(hostIndex, 0, sp.IppUrls.Count - 1)]
                : $"ipp://localhost:{info.IppPort}/{sp.ResourcePath}";

            var topRow = new Grid
            {
                ColumnDefinitions = ColumnDefinitions.Parse("*,Auto"),
                ColumnSpacing = 8
            };

            var nameBlock = new TextBlock
            {
                Text = sp.SystemName,
                FontWeight = FontWeight.SemiBold,
                FontSize = 12.5,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            ToolTip.SetTip(nameBlock, $"{sp.DisplayName} ({sp.SystemName})");
            topRow.Children.Add(nameBlock);

            var copyBtn = new Button
            {
                Content = Strings.Action_CopyUrl,
                Padding = new Thickness(8, 2),
                FontSize = 11
            };
            var cardId = UniqueId(AutomationIds.Slug(sp.SystemName), usedIds);
            AutomationProperties.SetAutomationId(copyBtn, AutomationIds.SharedPrinterCopy(cardId));
            AutomationProperties.SetName(copyBtn, Loc.Format(nameof(Strings.A11y_CopyAddressFor), sp.SystemName));
            var urlCopy = ippUrl;
            copyBtn.Click += async (_, _) => await CopyWithFeedbackAsync(copyBtn, urlCopy);
            Grid.SetColumn(copyBtn, 1);
            topRow.Children.Add(copyBtn);

            var urlBlock = new SelectableTextBlock
            {
                Text = ippUrl,
                FontFamily = new FontFamily("Consolas,Menlo,monospace"),
                FontSize = 11,
                FlowDirection = FlowDirection.LeftToRight,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Opacity = 0.82
            };
            ToolTip.SetTip(urlBlock, ippUrl);
            AutomationProperties.SetAutomationId(urlBlock, AutomationIds.SharedPrinterUrl(cardId));
            AutomationProperties.SetName(urlBlock, Loc.Format(nameof(Strings.A11y_AddressOf), sp.SystemName));

            var cardContent = new StackPanel { Spacing = 3 };
            cardContent.Children.Add(topRow);
            cardContent.Children.Add(urlBlock);

            var card = new Border
            {
                Padding = new Thickness(10, 7),
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                Child = cardContent
            };
            // Bind (not copy) so the card follows Light and Dark changes like the status badge does.
            card.Bind(Border.BackgroundProperty, this.GetResourceObservable(ThemeKeys.CardBackground));
            card.Bind(Border.BorderBrushProperty, this.GetResourceObservable(ThemeKeys.CardBorder));

            SharedPrintersLinksPanel.Children.Add(card);
        }
    }

    private static List<string> ExtractIppHostLabels(ServerRuntimeInfo info)
    {
        var firstUrls = info.SharedPrinters.FirstOrDefault()?.IppUrls;
        if (firstUrls == null || firstUrls.Count == 0)
        {
            return [];
        }

        var labels = new List<string>(firstUrls.Count);
        foreach (var rawUrl in firstUrls)
        {
            if (Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Authority))
            {
                bool isMdns = uri.Host.EndsWith(".local", StringComparison.OrdinalIgnoreCase);
                labels.Add(isMdns && info.MdnsActive ? Loc.Format(nameof(Strings.Shared_HostMdns), uri.Authority) : uri.Authority);
            }
            else
            {
                labels.Add(rawUrl);
            }
        }
        return labels;
    }

    private async Task CopyWithFeedbackAsync(Button button, string text)
    {
        await CopyTextAsync(text);
        var copied = Strings.Action_Copied;
        button.Content = copied;
        await Task.Delay(1200);
        if (ReferenceEquals(button.Content, copied))
        {
            button.Content = Strings.Action_CopyUrl;
        }
    }

    private void AppendActivityEvent(PrintEvent evt)
    {
        ActivityEmptyText.IsVisible = false;
        var line = new SelectableTextBlock
        {
            Text = $"[{evt.Timestamp.ToLocalTime():HH:mm:ss}] {evt.Message}",
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap
        };
        ActivityLogPanel.Children.Add(line);
        while (ActivityLogPanel.Children.Count > 40)
        {
            ActivityLogPanel.Children.RemoveAt(0);
        }
        ActivityScrollViewer.ScrollToEnd();
        UpdateActivityActions();
    }

    private void UpdateActivityActions()
    {
        var hasLines = ActivityLogPanel.Children.Count > 0;
        ActivityCopyButton.IsEnabled = hasLines;
        ActivityClearButton.IsEnabled = hasLines;
        ActivityEmptyText.IsVisible = !hasLines;
    }

    private async void OnActivityCopyClick(object? sender, RoutedEventArgs e)
    {
        var lines = ActivityLogPanel.Children
            .OfType<SelectableTextBlock>()
            .Select(block => block.Text ?? string.Empty)
            .ToList();
        if (lines.Count == 0)
        {
            return;
        }

        await CopyTextAsync(string.Join(Environment.NewLine, lines));

        if (sender is not Button button)
        {
            return;
        }
        var copied = Strings.Activity_Copied;
        button.Content = copied;
        await Task.Delay(1200);
        if (ReferenceEquals(button.Content, copied))
        {
            button.Content = Strings.Activity_Copy;
        }
    }

    private void OnActivityClearClick(object? sender, RoutedEventArgs e)
    {
        ActivityLogPanel.Children.Clear();
        UpdateActivityActions();
    }

    private void OnSettingChanged(object? sender, RoutedEventArgs e)
    {
        if (_isSuppressingUiEvents) return;
        UpdateOptionControlEnabledStates();
        SaveControlsToSettings();
        if (ReferenceEquals(sender, ShareAllCheckBox))
        {
            RebuildPrintersList(_serverManager.InstalledPrinters);
        }

        if (_serverManager.State == DesktopServerState.Running &&
            !ReferenceEquals(sender, AutoStartCheckBox))
        {
            _hasPendingSettingsChanges = true;
            ApplyRestartButton.IsVisible = true;
        }
    }

    private void OnTextSettingChanged(object? sender, TextChangedEventArgs e)
    {
        if (_isSuppressingUiEvents) return;
        if (ReferenceEquals(sender, WebPortTextBox) &&
            !(int.TryParse(WebPortTextBox.Text?.Trim(), out int port) && port is >= 1 and <= 65535))
        {
            return;
        }
        SaveControlsToSettings();
        if (_serverManager.State == DesktopServerState.Running)
        {
            _hasPendingSettingsChanges = true;
            ApplyRestartButton.IsVisible = true;
        }
    }

    private async void OnPrimaryActionClick(object? sender, RoutedEventArgs e)
    {
        PrimaryActionButton.IsEnabled = false;
        SaveControlsToSettings();

        if (_serverManager.State != DesktopServerState.Running && !TryValidatePin(out var pinNotice))
        {
            ShowNotice(pinNotice);
            PrimaryActionButton.IsEnabled = true;
            return;
        }

        _hasPendingSettingsChanges = false;
        if (_serverManager.State == DesktopServerState.Running)
        {
            await _serverManager.StopAsync();
        }
        else
        {
            await _serverManager.StartAsync(_settingsService.Current);
        }
    }

    private async void OnApplyRestartClick(object? sender, RoutedEventArgs e)
    {
        ApplyRestartButton.IsEnabled = false;
        SaveControlsToSettings();

        if (!TryValidatePin(out var pinNotice))
        {
            ShowNotice(pinNotice);
            ApplyRestartButton.IsEnabled = true;
            return;
        }

        _hasPendingSettingsChanges = false;
        ApplyRestartButton.IsVisible = false;
        try
        {
            await _serverManager.RestartAsync(_settingsService.Current);
        }
        finally
        {
            ApplyRestartButton.IsEnabled = true;
        }
    }

    private async void OnRefreshPrintersClick(object? sender, RoutedEventArgs e)
    {
        await _serverManager.RefreshEnvironmentAsync();
    }

    private void OnOpenWebUiClick(object? sender, RoutedEventArgs e)
    {
        var url = _serverManager.RuntimeInfo?.LocalUrl;
        if (string.IsNullOrEmpty(url)) return;

        if (!_webUiPresenter.Open(url))
        {
            ShowNotice(Loc.Format(nameof(Strings.Alert_OpenBrowserFailed), url));
        }
    }

    private void OnLanUrlSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_isSuppressingUiEvents) return;
        if (LanUrlSelector.SelectedItem is string url)
        {
            _activeWebUrl = url;
            LanQrCode.Value = url;
        }
    }

    private void OnIppHostSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_isSuppressingUiEvents || _activeRuntimeInfo == null) return;
        RenderSharedPrinterCards(_activeRuntimeInfo);
    }

    private async void OnCopyLanUrlClick(object? sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(_activeWebUrl))
        {
            await CopyTextAsync(_activeWebUrl);
        }
    }

    private async void OnCopyPinClick(object? sender, RoutedEventArgs e)
    {
        var pin = _serverManager.RuntimeInfo?.Pin;
        if (!string.IsNullOrEmpty(pin))
        {
            await CopyTextAsync(pin);
        }
    }

    private async void OnAlertCopyClick(object? sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(_alertCopyCommand))
        {
            await CopyTextAsync(_alertCopyCommand);
        }
    }

    private async void OnAlertRetryClick(object? sender, RoutedEventArgs e)
    {
        SaveControlsToSettings();
        if (_serverManager.State == DesktopServerState.CupsUnavailable)
        {
            await _serverManager.RefreshEnvironmentAsync();
        }
        else
        {
            if (!TryValidatePin(out var pinNotice))
            {
                ShowNotice(pinNotice);
                return;
            }
            await _serverManager.StartAsync(_settingsService.Current);
        }
    }

    private void OnFooterUpdateClick(object? sender, RoutedEventArgs e)
    {
        var url = _updateChecker.LastResult?.DownloadUrl
            ?? _updateChecker.LastResult?.ReleaseUrl
            ?? AppMetadata.ReleasesUrl;
        _webUiPresenter.Open(url);
    }

    private void OnFooterDomainClick(object? sender, RoutedEventArgs e) =>
        _webUiPresenter.Open(AppMetadata.WebsiteUrl);

    private void OnAboutClick(object? sender, RoutedEventArgs e) =>
        ShowAboutWindow();

    private async Task CopyTextAsync(string text)
    {
        if (Clipboard != null)
        {
            await Clipboard.SetTextAsync(text);
        }
    }
}
