# printman — Shift-Work Progress Log

- 2026-11-29T09:02:31.382Z: Component repo adopted via `factory adopt` (custom).

- 2026-11-29 F-002: test project is portable. Local verify.sh green (1074 pass, 4 Windows-only skips). Waiting for first green CI run on ubuntu and macos before status verified.
- 2026-11-29 F-002 verified: PR #13 green on windows, linux, macos. Coverage 99.73% lines.

- 2026-11-29 F-003 audit (desktop): i18n FAIL (54 axaml and about 40 C# strings, no FlowDirection), automation IDs FAIL (0 of 33 controls), theme PARTIAL (10 hardcoded colors), dashes FIXED in README (58 removed). No dead controls. Follow-up slices F-004, F-005, F-006.
- 2026-11-29 F-004 verified: AutomationId and Name on every interactive control in MainWindow and AboutWindow (static and dynamic printer checkboxes and shared-printer cards). IDs live in Views/AutomationIds.cs. Tray NativeMenuItem has no AutomationProperties (Avalonia 12.1.6 API docs: AutomationProperties targets StyledElement only), so each tray item carries a stable ID through the TrayMenuIds attached property and the OS reads the Header as its name. verify.sh green (1074 unit, 14 UI).
- 2026-11-29 F-005 verified: all color literals moved to Themes/AppTheme.axaml (Light and Dark ThemeDictionaries). C# binds by key through Themes/ThemeKeys.cs, so the status badge and alert banner follow theme changes. Status badges use white text on dark fills in Light and dark text on light fills in Dark. Alerts use pale tints in Light and deep tints in Dark. QR stays black on white in both variants for scanners. ThemeTests compute WCAG contrast for every text pair in both variants (all at least 4.5:1) and scan sources for literals outside Themes/. verify.sh green (1074 unit, 21 UI).
