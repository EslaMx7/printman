using Avalonia.Automation;
using Avalonia.Controls;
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
    private readonly DesktopServerManager _serverManager;
    private readonly SettingsService _settingsService;

    private bool _isSuppressingUiEvents;
    private bool _hasServerAffectingChange;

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
            _settingsService.Changed -= OnSettingsChanged;
            _serverManager.StateChanged -= OnServerStateChanged;
        };

        LoadSettingsIntoControls();
        RebuildPrintersList();
        UpdateRestartBar();
    }

    private void OnSettingsChanged(object? source) =>
        Dispatcher.UIThread.Post(() => ReloadSettingsFromExternal(source));

    private void OnServerStateChanged() =>
        Dispatcher.UIThread.Post(() =>
        {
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
            AutoStartCheckBox.IsChecked = settings.General.AutoStartServer;
            UpdateControlEnabledStates();
        }
        finally
        {
            _isSuppressingUiEvents = false;
        }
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
        int? port = int.TryParse(WebPortTextBox.Text?.Trim(), out int parsed) && parsed is >= 1 and <= 65535
            ? parsed
            : null;

        _settingsService.Update(s =>
        {
            s.General.AutoStartServer = AutoStartCheckBox.IsChecked == true;
            s.Sharing.Enabled = EnableSharingCheckBox.IsChecked == true;
            s.Sharing.ShareAllPrinters = ShareAllCheckBox.IsChecked == true;
            s.WebUi.Enabled = EnableWebUiCheckBox.IsChecked == true;
            if (port is int p)
            {
                s.WebUi.Port = p;
            }
            s.WebUi.RequirePin = RequirePinCheckBox.IsChecked == true;
            s.WebUi.Pin = string.IsNullOrWhiteSpace(CustomPinTextBox.Text)
                ? null
                : CustomPinTextBox.Text.Trim();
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

        if (TryValidatePin(out _))
        {
            ValidationNoticeText.IsVisible = false;
        }
    }

    private void RebuildPrintersList()
    {
        var printers = _serverManager.InstalledPrinters;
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
        if (ReferenceEquals(sender, AutoStartCheckBox))
        {
            return; // Auto-start is not a server-affecting change.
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
        MarkServerAffectingChange(sender);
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
        MarkServerAffectingChange(sender);
    }

    private bool TryValidatePin([System.Diagnostics.CodeAnalysis.NotNullWhen(false)] out string? notice)
    {
        notice = null;
        var web = _settingsService.Current.WebUi;
        if (!web.RequirePin)
        {
            return true;
        }

        var raw = web.Pin;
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

    private async void OnApplyRestartClick(object? sender, RoutedEventArgs e)
    {
        ApplyRestartButton.IsEnabled = false;
        SaveControlsToSettings();

        if (!TryValidatePin(out _))
        {
            ValidationNoticeText.IsVisible = true;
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
