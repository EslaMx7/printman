using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Printman.Core.Models;
using Printman.Desktop.Localization;
using Printman.Desktop.Resources;
using Printman.Desktop.Services;
using Printman.Desktop.Themes;
using Printman.Services;

namespace Printman.Desktop.Views;

public partial class SettingsWindow : Window
{
    private const int MinPort = 1;
    private const int MaxPort = 65535;

    private readonly DesktopServerManager _serverManager;
    private readonly SettingsService _settingsService;

    private bool _isSuppressingUiEvents;
    private bool _hasServerAffectingChange;
    private bool _closed;
    private bool _printersListBuilt;
    private IReadOnlyList<string> _lastPrinterNames = [];
    private readonly Dictionary<string, CheckBox> _printerCheckBoxes = new(StringComparer.OrdinalIgnoreCase);

    public SettingsWindow()
    {
        InitializeComponent();
        Loc.FollowFlowDirection(this);
        _serverManager = null!;
        _settingsService = new SettingsService(new Settings());
    }

    public SettingsWindow(DesktopServerManager serverManager, SettingsService settingsService)
    {
        InitializeComponent();
        Loc.FollowFlowDirection(this);
        _serverManager = serverManager;
        _settingsService = settingsService;

        _settingsService.Changed += OnSettingsChanged;
        _serverManager.StateChanged += OnServerStateChanged;
        Closed += (_, _) =>
        {
            _closed = true;
            _settingsService.Changed -= OnSettingsChanged;
            _serverManager.StateChanged -= OnServerStateChanged;
        };

        LoadSettingsIntoControls();
        RebuildPrintersList();
        UpdateRestartBar();
    }

    private void OnSettingsChanged(object? source) =>
        Dispatcher.UIThread.Post(() =>
        {
            if (_closed) return;
            ReloadSettingsFromExternal(source);
        });

    private void OnServerStateChanged() =>
        Dispatcher.UIThread.Post(() =>
        {
            if (_closed) return;
            if (_serverManager.State != DesktopServerState.Running)
            {
                _hasServerAffectingChange = false;
            }
            RebuildPrintersList();
            UpdateRestartBar();
        });

    /// <summary>
    /// Reloads controls after an external settings change. A change this window made is skipped so
    /// keyboard focus survives. An external change clears the pending restart flag and hides the bar.
    /// </summary>
    public void ReloadSettingsFromExternal(object? source = null)
    {
        if (ReferenceEquals(source, this))
        {
            return;
        }

        LoadSettingsIntoControls();
        RebuildPrintersList();
        _hasServerAffectingChange = false;
        UpdateRestartBar();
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
            StartMinimizedCheckBox.IsChecked = settings.General.StartMinimized;
            AutoStartCheckBox.IsChecked = settings.General.AutoStartServer;
            ForceMonochromeCheckBox.IsChecked = settings.Printing.ForceMonochrome;
            UpdateControlEnabledStates();
        }
        finally
        {
            _isSuppressingUiEvents = false;
        }
        UpdatePortValidation();
        UpdatePinValidation();
    }

    private void UpdateControlEnabledStates()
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
        _settingsService.Update(s =>
        {
            s.General.StartMinimized = StartMinimizedCheckBox.IsChecked == true;
            s.General.AutoStartServer = AutoStartCheckBox.IsChecked == true;
            s.Printing.ForceMonochrome = ForceMonochromeCheckBox.IsChecked == true;
            s.Sharing.Enabled = EnableSharingCheckBox.IsChecked == true;
            s.Sharing.ShareAllPrinters = ShareAllCheckBox.IsChecked == true;
            s.WebUi.Enabled = EnableWebUiCheckBox.IsChecked == true;
            s.WebUi.RequirePin = RequirePinCheckBox.IsChecked == true;
        }, this);
    }

    private void RebuildPrintersList()
    {
        var printers = _serverManager.InstalledPrinters;
        var names = printers.Select(p => p.Name).ToList();

        if (_printersListBuilt && names.SequenceEqual(_lastPrinterNames, StringComparer.OrdinalIgnoreCase))
        {
            UpdatePrinterCheckStates();
            return;
        }

        _printersListBuilt = true;
        _lastPrinterNames = names;
        _printerCheckBoxes.Clear();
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
            AutomationProperties.SetAutomationId(cb, UniqueId(AutomationIds.SettingsPrinter(name), usedIds));
            AutomationProperties.SetName(cb, Loc.Format(nameof(Strings.A11y_SharePrinter), name));

            cb.IsCheckedChanged += (_, _) => OnPrinterCheckChanged(cb);
            PrintersListPanel.Children.Add(cb);
            _printerCheckBoxes[name] = cb;
        }
    }

    /// <summary>Refreshes only check states so focus stays on the current control.</summary>
    private void UpdatePrinterCheckStates()
    {
        var selectedSet = new HashSet<string>(_settingsService.Current.Sharing.SelectedPrinters, StringComparer.OrdinalIgnoreCase);
        if (selectedSet.Count == 0)
        {
            var defaultPrinter = _serverManager.InstalledPrinters.FirstOrDefault(p => p.IsDefault);
            if (defaultPrinter != null)
            {
                selectedSet.Add(defaultPrinter.Name);
            }
        }

        bool shareAll = _settingsService.Current.Sharing.ShareAllPrinters;
        _isSuppressingUiEvents = true;
        try
        {
            foreach (var (name, cb) in _printerCheckBoxes)
            {
                cb.IsChecked = shareAll || selectedSet.Contains(name);
                cb.IsEnabled = !shareAll;
            }
        }
        finally
        {
            _isSuppressingUiEvents = false;
        }
    }

    private void OnPrinterCheckChanged(CheckBox cb)
    {
        if (_isSuppressingUiEvents) return;

        var selected = PrintersListPanel.Children
            .OfType<CheckBox>()
            .Where(box => box.IsChecked == true && box.Tag is string)
            .Select(box => (string)box.Tag!)
            .ToList();

        _settingsService.Update(s => s.Sharing.SelectedPrinters = selected, this);
        MarkServerAffectingChange(cb);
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

    private void UpdateRestartBar()
    {
        RestartBar.IsVisible = _hasServerAffectingChange && _serverManager.State == DesktopServerState.Running;
    }

    private void MarkServerAffectingChange(object? sender)
    {
        if (ReferenceEquals(sender, AutoStartCheckBox) || ReferenceEquals(sender, StartMinimizedCheckBox))
        {
            return; // Auto-start and start minimized are not server-affecting changes.
        }

        if (ReferenceEquals(sender, ForceMonochromeCheckBox) && !_settingsService.Current.Sharing.Enabled)
        {
            return; // The policy is read per job. Only the DNS-SD TXT record, built when sharing starts, needs a restart.
        }

        if (_serverManager.State == DesktopServerState.Running)
        {
            _hasServerAffectingChange = true;
            UpdateRestartBar();
        }
    }

    private void OnSettingChanged(object? sender, RoutedEventArgs e)
    {
        if (_isSuppressingUiEvents) return;
        UpdateControlEnabledStates();
        SaveControlsToSettings();
        if (ReferenceEquals(sender, ShareAllCheckBox))
        {
            RebuildPrintersList();
        }
        UpdatePortValidation();
        UpdatePinValidation();
        MarkServerAffectingChange(sender);
    }

    private void OnPortTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_isSuppressingUiEvents) return;
        UpdatePortValidation();
    }

    private void OnPinTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_isSuppressingUiEvents) return;
        UpdatePinValidation();
    }

    private void OnPortLostFocus(object? sender, RoutedEventArgs e)
    {
        if (!_isSuppressingUiEvents) CommitPort();
    }

    private void OnPinLostFocus(object? sender, RoutedEventArgs e)
    {
        if (!_isSuppressingUiEvents) CommitPin();
    }

    private void OnTextKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || _isSuppressingUiEvents) return;
        if (ReferenceEquals(sender, WebPortTextBox))
        {
            CommitPort();
        }
        else if (ReferenceEquals(sender, CustomPinTextBox))
        {
            CommitPin();
        }
    }

    private bool TryParsePort(out int port) =>
        int.TryParse(WebPortTextBox.Text?.Trim(), out port) && port is >= MinPort and <= MaxPort;

    private void UpdatePortValidation() =>
        PortValidationText.IsVisible = !TryParsePort(out _);

    private bool CommitPort()
    {
        if (!TryParsePort(out int port))
        {
            UpdatePortValidation();
            return false;
        }

        PortValidationText.IsVisible = false;
        if (port == _settingsService.Current.WebUi.Port)
        {
            return true; // Same value, so no second save (for example LostFocus after OnClosing).
        }

        _settingsService.Update(s => s.WebUi.Port = port, this);
        MarkServerAffectingChange(WebPortTextBox);
        return true;
    }

    private string? NormalizePinText() =>
        string.IsNullOrWhiteSpace(CustomPinTextBox.Text) ? null : CustomPinTextBox.Text.Trim();

    private bool TryValidatePinText([System.Diagnostics.CodeAnalysis.NotNullWhen(false)] out string? notice)
    {
        notice = null;
        if (RequirePinCheckBox.IsChecked != true)
        {
            return true;
        }

        var raw = NormalizePinText();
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

    private void UpdatePinValidation() =>
        ValidationNoticeText.IsVisible = !TryValidatePinText(out _);

    private bool CommitPin()
    {
        if (!TryValidatePinText(out _))
        {
            UpdatePinValidation();
            return false;
        }

        ValidationNoticeText.IsVisible = false;
        var pin = NormalizePinText();
        if (pin == _settingsService.Current.WebUi.Pin)
        {
            return true; // Same value, so no second save.
        }

        _settingsService.Update(s => s.WebUi.Pin = pin, this);
        MarkServerAffectingChange(CustomPinTextBox);
        return true;
    }

    /// <summary>
    /// Saves a valid port or PIN that the user typed but never committed with Enter or a focus
    /// change. Without this, closing the window right after typing loses the value.
    /// </summary>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        CommitPendingText();
        base.OnClosing(e);
    }

    private void CommitPendingText()
    {
        if (_serverManager is null)
        {
            return; // The designer constructor has no live settings to commit to.
        }

        var current = _settingsService.Current;
        if (WebPortTextBox.IsEnabled && TryParsePort(out int port) && port != current.WebUi.Port)
        {
            CommitPort();
        }

        if (CustomPinTextBox.IsEnabled && TryValidatePinText(out _) && NormalizePinText() != current.WebUi.Pin)
        {
            CommitPin();
        }
    }

    private async void OnRefreshPrintersClick(object? sender, RoutedEventArgs e)
    {
        RefreshPrintersButton.IsEnabled = false;
        try
        {
            await _serverManager.RefreshEnvironmentAsync();
        }
        finally
        {
            RefreshPrintersButton.IsEnabled = true;
        }
    }

    private async void OnApplyRestartClick(object? sender, RoutedEventArgs e)
    {
        ApplyRestartButton.IsEnabled = false;
        SaveControlsToSettings();

        bool portOk = CommitPort();
        bool pinOk = CommitPin();
        if (!portOk || !pinOk)
        {
            ApplyRestartButton.IsEnabled = true;
            return;
        }

        _hasServerAffectingChange = false;
        UpdateRestartBar();
        try
        {
            await _serverManager.RestartAsync(_settingsService.Current);
        }
        finally
        {
            ApplyRestartButton.IsEnabled = true;
        }
    }
}
