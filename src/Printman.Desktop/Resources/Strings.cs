using Printman.Desktop.Localization;

namespace Printman.Desktop.Resources;

/// <summary>
/// Strongly typed accessors for <c>Strings.resx</c>. One property per key, in the same order as the resx.
/// <c>LocalizationTests</c> fail when a key is missing on either side.
/// Use <c>Loc.Format</c> or <c>Loc.Plural</c> for keys with placeholders or plural forms.
/// </summary>
public static class Strings
{
    /// <summary>Printman - Wireless Printer Sharing &amp; Web Print Server</summary>
    public static string Main_WindowTitle => Loc.Get(nameof(Main_WindowTitle));

    /// <summary>About Printman</summary>
    public static string About_WindowTitle => Loc.Get(nameof(About_WindowTitle));

    /// <summary>Settings</summary>
    public static string Settings_SectionTitle => Loc.Get(nameof(Settings_SectionTitle));

    /// <summary>General</summary>
    public static string Settings_GroupGeneral => Loc.Get(nameof(Settings_GroupGeneral));

    /// <summary>Printing</summary>
    public static string Settings_GroupPrinting => Loc.Get(nameof(Settings_GroupPrinting));

    /// <summary>Sharing</summary>
    public static string Settings_GroupSharing => Loc.Get(nameof(Settings_GroupSharing));

    /// <summary>Web UI</summary>
    public static string Settings_GroupWebUi => Loc.Get(nameof(Settings_GroupWebUi));

    /// <summary>Restart sharing to apply</summary>
    public static string Settings_RestartBarText => Loc.Get(nameof(Settings_RestartBarText));

    /// <summary>Force black and white</summary>
    public static string Option_ForceMonochrome => Loc.Get(nameof(Option_ForceMonochrome));

    /// <summary>Print every job in black and white. This applies to the desktop, the web UI, IPP clients, and the CLI.</summary>
    public static string Help_ForceMonochrome => Loc.Get(nameof(Help_ForceMonochrome));

    /// <summary>Force black and white: print every job in black and white</summary>
    public static string A11y_ForceMonochrome => Loc.Get(nameof(A11y_ForceMonochrome));

    /// <summary>Stopped</summary>
    public static string Status_Stopped => Loc.Get(nameof(Status_Stopped));

    /// <summary>Running</summary>
    public static string Status_Running => Loc.Get(nameof(Status_Running));

    /// <summary>Starting...</summary>
    public static string Status_Starting => Loc.Get(nameof(Status_Starting));

    /// <summary>CUPS Unavailable</summary>
    public static string Status_CupsUnavailable => Loc.Get(nameof(Status_CupsUnavailable));

    /// <summary>Error</summary>
    public static string Status_Error => Loc.Get(nameof(Status_Error));

    /// <summary>Start Sharing</summary>
    public static string Action_StartSharing => Loc.Get(nameof(Action_StartSharing));

    /// <summary>Stop Sharing</summary>
    public static string Action_StopSharing => Loc.Get(nameof(Action_StopSharing));

    /// <summary>Retry Start</summary>
    public static string Action_RetryStart => Loc.Get(nameof(Action_RetryStart));

    /// <summary>Share local printers over AirPrint / Mopria and Web UI.</summary>
    public static string Subtitle_Stopped => Loc.Get(nameof(Subtitle_Stopped));

    /// <summary>Server is active on your local network.</summary>
    public static string Subtitle_RunningFallback => Loc.Get(nameof(Subtitle_RunningFallback));

    /// <summary>Local CUPS service is required on Linux and macOS.</summary>
    public static string Subtitle_CupsUnavailable => Loc.Get(nameof(Subtitle_CupsUnavailable));

    /// <summary>Failed to start. Check details below.</summary>
    public static string Subtitle_Error => Loc.Get(nameof(Subtitle_Error));

    /// <summary>Sharing {0} printer(s) on IPP :{1}</summary>
    public static string Subtitle_Sharing => Loc.Get(nameof(Subtitle_Sharing));

    /// <summary>Web UI on :{0}</summary>
    public static string Subtitle_WebUi => Loc.Get(nameof(Subtitle_WebUi));

    /// <summary>Starting HTTP, IPP, and mDNS services...</summary>
    public static string Starting_Services => Loc.Get(nameof(Starting_Services));

    /// <summary>Stopped. Closing this window keeps Printman in the system tray.</summary>
    public static string Footer_Stopped => Loc.Get(nameof(Footer_Stopped));

    /// <summary>Running: {0}. Minimizes to system tray on close.</summary>
    public static string Footer_Running => Loc.Get(nameof(Footer_Running));

    /// <summary>Running. Minimizes to system tray on close.</summary>
    public static string Footer_RunningBare => Loc.Get(nameof(Footer_RunningBare));

    /// <summary>CUPS service unavailable. Check diagnostics banner above.</summary>
    public static string Footer_CupsUnavailable => Loc.Get(nameof(Footer_CupsUnavailable));

    /// <summary>Error: server stopped.</summary>
    public static string Footer_Error => Loc.Get(nameof(Footer_Error));

    /// <summary>Sharing 1 printer</summary>
    public static string Footer_Sharing_One => Loc.Get(nameof(Footer_Sharing_One));

    /// <summary>Sharing {0} printers</summary>
    public static string Footer_Sharing_Other => Loc.Get(nameof(Footer_Sharing_Other));

    /// <summary>IPP :{0}</summary>
    public static string Footer_Ipp => Loc.Get(nameof(Footer_Ipp));

    /// <summary>Web UI :{0}</summary>
    public static string Footer_WebUi => Loc.Get(nameof(Footer_WebUi));

    /// <summary>Active</summary>
    public static string Footer_Active => Loc.Get(nameof(Footer_Active));

    /// <summary>Update available: v{0}</summary>
    public static string Footer_UpdateAvailable => Loc.Get(nameof(Footer_UpdateAvailable));

    /// <summary>, </summary>
    public static string List_Separator => Loc.Get(nameof(List_Separator));

    /// <summary>Notice</summary>
    public static string Alert_NoticeTitle => Loc.Get(nameof(Alert_NoticeTitle));

    /// <summary>CUPS Print Service Required</summary>
    public static string Alert_CupsTitle => Loc.Get(nameof(Alert_CupsTitle));

    /// <summary>Startup Error</summary>
    public static string Alert_StartupErrorTitle => Loc.Get(nameof(Alert_StartupErrorTitle));

    /// <summary>Network &amp; Firewall Notes</summary>
    public static string Alert_NetworkTitle => Loc.Get(nameof(Alert_NetworkTitle));

    /// <summary>Custom PIN must be 4-8 characters. Use 4-8 characters, or clear the field to auto-generate a 6-digit PIN.</summary>
    public static string Alert_CustomPinInvalid => Loc.Get(nameof(Alert_CustomPinInvalid));

    /// <summary>Port must be a number from 1 to 65535.</summary>
    public static string Alert_PortInvalid => Loc.Get(nameof(Alert_PortInvalid));

    /// <summary>Could not open system browser for {0}.</summary>
    public static string Alert_OpenBrowserFailed => Loc.Get(nameof(Alert_OpenBrowserFailed));

    /// <summary>Apply</summary>
    public static string Action_ApplyRestart => Loc.Get(nameof(Action_ApplyRestart));

    /// <summary>Settings</summary>
    public static string Action_OpenSettings => Loc.Get(nameof(Action_OpenSettings));

    /// <summary>Back to dashboard</summary>
    public static string Action_CloseSettings => Loc.Get(nameof(Action_CloseSettings));

    /// <summary>Open Web UI</summary>
    public static string Action_OpenWebUi => Loc.Get(nameof(Action_OpenWebUi));

    /// <summary>Copy Fix</summary>
    public static string Action_CopyFix => Loc.Get(nameof(Action_CopyFix));

    /// <summary>Retry</summary>
    public static string Action_Retry => Loc.Get(nameof(Action_Retry));

    /// <summary>Refresh</summary>
    public static string Action_Refresh => Loc.Get(nameof(Action_Refresh));

    /// <summary>Copy URL</summary>
    public static string Action_CopyUrl => Loc.Get(nameof(Action_CopyUrl));

    /// <summary>Copy PIN</summary>
    public static string Action_CopyPin => Loc.Get(nameof(Action_CopyPin));

    /// <summary>Copy</summary>
    public static string Action_Copy => Loc.Get(nameof(Action_Copy));

    /// <summary>Copied</summary>
    public static string Action_Copied => Loc.Get(nameof(Action_Copied));

    /// <summary>About</summary>
    public static string Action_About => Loc.Get(nameof(Action_About));

    /// <summary>Close</summary>
    public static string Action_Close => Loc.Get(nameof(Action_Close));

    /// <summary>Download Update</summary>
    public static string Action_DownloadUpdate => Loc.Get(nameof(Action_DownloadUpdate));

    /// <summary>Download v{0}</summary>
    public static string Action_DownloadVersion => Loc.Get(nameof(Action_DownloadVersion));

    /// <summary>Check for Updates</summary>
    public static string Action_CheckUpdates => Loc.Get(nameof(Action_CheckUpdates));

    /// <summary>Guides</summary>
    public static string Action_Guides => Loc.Get(nameof(Action_Guides));

    /// <summary>Releases</summary>
    public static string Action_Releases => Loc.Get(nameof(Action_Releases));

    /// <summary>Enable sharing</summary>
    public static string Option_ShareAirPrint => Loc.Get(nameof(Option_ShareAirPrint));

    /// <summary>Share all printers</summary>
    public static string Option_ShareAll => Loc.Get(nameof(Option_ShareAll));

    /// <summary>Enable web UI</summary>
    public static string Option_WebUiDashboard => Loc.Get(nameof(Option_WebUiDashboard));

    /// <summary>Require PIN</summary>
    public static string Option_RequirePin => Loc.Get(nameof(Option_RequirePin));

    /// <summary>Auto-start sharing</summary>
    public static string Option_AutoStart => Loc.Get(nameof(Option_AutoStart));

    /// <summary>Start minimized to the tray</summary>
    public static string Option_StartMinimized => Loc.Get(nameof(Option_StartMinimized));

    /// <summary>Port:</summary>
    public static string Label_Port => Loc.Get(nameof(Label_Port));

    /// <summary>PIN:</summary>
    public static string Label_Pin => Loc.Get(nameof(Label_Pin));

    /// <summary>Host:</summary>
    public static string Label_Host => Loc.Get(nameof(Label_Host));

    /// <summary>Auto 6-digit</summary>
    public static string Placeholder_AutoPin => Loc.Get(nameof(Placeholder_AutoPin));

    /// <summary>Ready to Share</summary>
    public static string Idle_Title => Loc.Get(nameof(Idle_Title));

    /// <summary>1. Select the printers to share in the printer list (or enable Web UI).</summary>
    public static string Idle_Step1 => Loc.Get(nameof(Idle_Step1));

    /// <summary>2. Click Start Sharing to publish AirPrint / Mopria printers and the phone QR code.</summary>
    public static string Idle_Step2 => Loc.Get(nameof(Idle_Step2));

    /// <summary>Mobile &amp; Browser Web UI</summary>
    public static string Web_Title => Loc.Get(nameof(Web_Title));

    /// <summary>PIN:</summary>
    public static string Pin_Label => Loc.Get(nameof(Pin_Label));

    /// <summary>Open Access</summary>
    public static string Pin_OpenAccess => Loc.Get(nameof(Pin_OpenAccess));

    /// <summary>Shared Printers</summary>
    public static string Shared_Title => Loc.Get(nameof(Shared_Title));

    /// <summary>1 printer</summary>
    public static string Shared_Count_One => Loc.Get(nameof(Shared_Count_One));

    /// <summary>{0} printers</summary>
    public static string Shared_Count_Other => Loc.Get(nameof(Shared_Count_Other));

    /// <summary>AirPrint and Mopria discovery active on IPP :{0}</summary>
    public static string Shared_HeaderMdns => Loc.Get(nameof(Shared_HeaderMdns));

    /// <summary>Manual setup (mDNS off) on IPP :{0}</summary>
    public static string Shared_HeaderManual => Loc.Get(nameof(Shared_HeaderManual));

    /// <summary>{0} (mDNS)</summary>
    public static string Shared_HostMdns => Loc.Get(nameof(Shared_HostMdns));

    /// <summary>No installed printers detected. Connect your printer and click Refresh.</summary>
    public static string Printers_None => Loc.Get(nameof(Printers_None));

    /// <summary>{0} (Default)</summary>
    public static string Printer_Default => Loc.Get(nameof(Printer_Default));

    /// <summary>Live Activity</summary>
    public static string Activity_Title => Loc.Get(nameof(Activity_Title));

    /// <summary>No print activity yet.</summary>
    public static string Activity_Empty => Loc.Get(nameof(Activity_Empty));

    /// <summary>Copy</summary>
    public static string Activity_Copy => Loc.Get(nameof(Activity_Copy));

    /// <summary>Clear</summary>
    public static string Activity_Clear => Loc.Get(nameof(Activity_Clear));

    /// <summary>Copied</summary>
    public static string Activity_Copied => Loc.Get(nameof(Activity_Copied));

    /// <summary>Turn any USB printer into a native AirPrint, Mopria, and Web printer. 100% local, zero cloud.</summary>
    public static string About_Tagline => Loc.Get(nameof(About_Tagline));

    /// <summary>Created by</summary>
    public static string About_CreatedBy => Loc.Get(nameof(About_CreatedBy));

    /// <summary>Official Website</summary>
    public static string About_OfficialWebsite => Loc.Get(nameof(About_OfficialWebsite));

    /// <summary>Source Code</summary>
    public static string About_SourceCode => Loc.Get(nameof(About_SourceCode));

    /// <summary>Support Project</summary>
    public static string About_SupportProject => Loc.Get(nameof(About_SupportProject));

    /// <summary>Support Email</summary>
    public static string About_SupportEmail => Loc.Get(nameof(About_SupportEmail));

    /// <summary>© 2026 Eslam Hamouda. Released under the MIT License.</summary>
    public static string About_CopyrightLicense => Loc.Get(nameof(About_CopyrightLicense));

    /// <summary>Current version: v{0}</summary>
    public static string About_CurrentVersion => Loc.Get(nameof(About_CurrentVersion));

    /// <summary>Checking GitHub Releases for updates...</summary>
    public static string About_Checking => Loc.Get(nameof(About_Checking));

    /// <summary>Could not check updates right now (GitHub API rate limit).</summary>
    public static string Update_RateLimit => Loc.Get(nameof(Update_RateLimit));

    /// <summary>Could not check updates (HTTP {0}).</summary>
    public static string Update_HttpError => Loc.Get(nameof(Update_HttpError));

    /// <summary>Could not read release information from GitHub.</summary>
    public static string Update_ReleaseUnreadable => Loc.Get(nameof(Update_ReleaseUnreadable));

    /// <summary>Could not compare version v{0} with v{1}.</summary>
    public static string Update_CompareFailed => Loc.Get(nameof(Update_CompareFailed));

    /// <summary>Update available: v{0} (installed: v{1}).</summary>
    public static string Update_Available => Loc.Get(nameof(Update_Available));

    /// <summary>You are up to date (v{0}).</summary>
    public static string Update_UpToDate => Loc.Get(nameof(Update_UpToDate));

    /// <summary>Update check timed out.</summary>
    public static string Update_Timeout => Loc.Get(nameof(Update_Timeout));

    /// <summary>Could not check updates: {0}</summary>
    public static string Update_Failed => Loc.Get(nameof(Update_Failed));

    /// <summary>No printers are installed and the Web UI is disabled.</summary>
    public static string Error_NothingToShare => Loc.Get(nameof(Error_NothingToShare));

    /// <summary>Failed to start server.</summary>
    public static string Error_StartFailed => Loc.Get(nameof(Error_StartFailed));

    /// <summary>{0} (On macOS, port 5000 belongs to Control Center's AirPlay Receiver by default - use port 5050 or another port, or turn off AirPlay Receiver.)</summary>
    public static string Error_MacPort5000 => Loc.Get(nameof(Error_MacPort5000));

    /// <summary>Printman - Ready</summary>
    public static string Tray_ToolTipReady => Loc.Get(nameof(Tray_ToolTipReady));

    /// <summary>Printman - {0}</summary>
    public static string Tray_ToolTip => Loc.Get(nameof(Tray_ToolTip));

    /// <summary>Status: {0}</summary>
    public static string Tray_StatusFormat => Loc.Get(nameof(Tray_StatusFormat));

    /// <summary>Starting...</summary>
    public static string Tray_Starting => Loc.Get(nameof(Tray_Starting));

    /// <summary>Running</summary>
    public static string Tray_Running => Loc.Get(nameof(Tray_Running));

    /// <summary>CUPS Not Running</summary>
    public static string Tray_CupsNotRunning => Loc.Get(nameof(Tray_CupsNotRunning));

    /// <summary>Error</summary>
    public static string Tray_Error => Loc.Get(nameof(Tray_Error));

    /// <summary>Stopped</summary>
    public static string Tray_Stopped => Loc.Get(nameof(Tray_Stopped));

    /// <summary>1 printer shared</summary>
    public static string Tray_Shared_One => Loc.Get(nameof(Tray_Shared_One));

    /// <summary>{0} printers shared</summary>
    public static string Tray_Shared_Other => Loc.Get(nameof(Tray_Shared_Other));

    /// <summary>Web :{0}</summary>
    public static string Tray_Web => Loc.Get(nameof(Tray_Web));

    /// <summary>Open Printman</summary>
    public static string Tray_Open => Loc.Get(nameof(Tray_Open));

    /// <summary>Settings...</summary>
    public static string Tray_Settings => Loc.Get(nameof(Tray_Settings));

    /// <summary>Printers</summary>
    public static string Tray_Printers => Loc.Get(nameof(Tray_Printers));

    /// <summary>No printers detected</summary>
    public static string Tray_NoPrinters => Loc.Get(nameof(Tray_NoPrinters));

    /// <summary>Share All Printers</summary>
    public static string Tray_ShareAll => Loc.Get(nameof(Tray_ShareAll));

    /// <summary>Refresh Printers</summary>
    public static string Tray_RefreshPrinters => Loc.Get(nameof(Tray_RefreshPrinters));

    /// <summary>Copy Network URL</summary>
    public static string Tray_CopyNetworkUrl => Loc.Get(nameof(Tray_CopyNetworkUrl));

    /// <summary>Update Available (v{0})</summary>
    public static string Tray_UpdateAvailable => Loc.Get(nameof(Tray_UpdateAvailable));

    /// <summary>About Printman</summary>
    public static string Tray_About => Loc.Get(nameof(Tray_About));

    /// <summary>Quit Printman</summary>
    public static string Tray_Quit => Loc.Get(nameof(Tray_Quit));

    /// <summary>Apply changes and restart sharing</summary>
    public static string A11y_ApplyRestart => Loc.Get(nameof(A11y_ApplyRestart));

    /// <summary>Open Printman settings</summary>
    public static string A11y_OpenSettings => Loc.Get(nameof(A11y_OpenSettings));

    /// <summary>Close settings and show the dashboard</summary>
    public static string A11y_CloseSettings => Loc.Get(nameof(A11y_CloseSettings));

    /// <summary>Open Web UI in browser</summary>
    public static string A11y_OpenWebUi => Loc.Get(nameof(A11y_OpenWebUi));

    /// <summary>Copy fix command</summary>
    public static string A11y_CopyFix => Loc.Get(nameof(A11y_CopyFix));

    /// <summary>Share printers over AirPrint and Mopria</summary>
    public static string A11y_EnableSharing => Loc.Get(nameof(A11y_EnableSharing));

    /// <summary>Share all printers</summary>
    public static string A11y_ShareAll => Loc.Get(nameof(A11y_ShareAll));

    /// <summary>Refresh printer list</summary>
    public static string A11y_RefreshPrinters => Loc.Get(nameof(A11y_RefreshPrinters));

    /// <summary>Enable Web UI dashboard</summary>
    public static string A11y_EnableWebUi => Loc.Get(nameof(A11y_EnableWebUi));

    /// <summary>Web UI port</summary>
    public static string A11y_WebPort => Loc.Get(nameof(A11y_WebPort));

    /// <summary>Custom PIN</summary>
    public static string A11y_CustomPin => Loc.Get(nameof(A11y_CustomPin));

    /// <summary>Start Printman hidden in the tray</summary>
    public static string A11y_StartMinimized => Loc.Get(nameof(A11y_StartMinimized));

    /// <summary>Start sharing automatically when Printman opens</summary>
    public static string A11y_AutoStart => Loc.Get(nameof(A11y_AutoStart));

    /// <summary>Network address</summary>
    public static string A11y_NetworkAddress => Loc.Get(nameof(A11y_NetworkAddress));

    /// <summary>Copy network address</summary>
    public static string A11y_CopyNetworkAddress => Loc.Get(nameof(A11y_CopyNetworkAddress));

    /// <summary>Printer host address</summary>
    public static string A11y_HostAddress => Loc.Get(nameof(A11y_HostAddress));

    /// <summary>Open Printman website</summary>
    public static string A11y_OpenWebsite => Loc.Get(nameof(A11y_OpenWebsite));

    /// <summary>Download update</summary>
    public static string A11y_DownloadUpdate => Loc.Get(nameof(A11y_DownloadUpdate));

    /// <summary>Check for updates</summary>
    public static string A11y_CheckUpdates => Loc.Get(nameof(A11y_CheckUpdates));

    /// <summary>Open author website</summary>
    public static string A11y_OpenAuthor => Loc.Get(nameof(A11y_OpenAuthor));

    /// <summary>Open guides</summary>
    public static string A11y_OpenGuides => Loc.Get(nameof(A11y_OpenGuides));

    /// <summary>Open source code on GitHub</summary>
    public static string A11y_OpenGitHub => Loc.Get(nameof(A11y_OpenGitHub));

    /// <summary>Open releases page</summary>
    public static string A11y_OpenReleases => Loc.Get(nameof(A11y_OpenReleases));

    /// <summary>Support the project</summary>
    public static string A11y_Sponsor => Loc.Get(nameof(A11y_Sponsor));

    /// <summary>Email support</summary>
    public static string A11y_EmailSupport => Loc.Get(nameof(A11y_EmailSupport));

    /// <summary>Copy support email address</summary>
    public static string A11y_CopySupportEmail => Loc.Get(nameof(A11y_CopySupportEmail));

    /// <summary>Update available</summary>
    public static string A11y_UpdateAvailable => Loc.Get(nameof(A11y_UpdateAvailable));

    /// <summary>Share printer {0}</summary>
    public static string A11y_SharePrinter => Loc.Get(nameof(A11y_SharePrinter));

    /// <summary>Copy network address for {0}</summary>
    public static string A11y_CopyAddressFor => Loc.Get(nameof(A11y_CopyAddressFor));

    /// <summary>Network address of {0}</summary>
    public static string A11y_AddressOf => Loc.Get(nameof(A11y_AddressOf));

    /// <summary>Copy activity log</summary>
    public static string A11y_ActivityCopy => Loc.Get(nameof(A11y_ActivityCopy));

    /// <summary>Clear activity log</summary>
    public static string A11y_ActivityClear => Loc.Get(nameof(A11y_ActivityClear));
}
