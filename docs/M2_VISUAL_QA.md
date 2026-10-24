# M2 visual and interaction review

Status: z-master's Windows preview confirmed all five settings pages switch, the opacity value/swatch initialize and respond, the prompt count updates, and the long-text floater stays within the work area with a visible scroll region. **A CUA wheel gesture showed no confirmable change, so actual scrolling and Copy pointer clicks remain unverified.** Mac runtime visual comparison and the remaining state/close checks are pending. The screenshots linked below are from the isolated, read-only preview host; they show the current default appearance, not pointer hover/focus states or runtime parity.

## Acceptance feedback follow-up

The settings controls now use compact rounded fields, a custom dropdown/popup template, visible selected and keyboard-focus treatment, disabled-state opacity, rounded checked boxes, and hover/pressed button states inspired by Magpie's `app.css`. Non-editable dropdowns open from the whole field and their popup minimum width follows the field width. The editable model combo keeps a focusable `PART_EditableTextBox` and remains in the parent Tab sequence. Provider choices show rasterized Magpie marks; unsupported providers use a GhostEdit badge. The source SVGs and conversion are documented in `THIRD_PARTY_NOTICES.md`.

Static preview screenshots:

- [General page](evidence/m2-settings-general.png)
- [AI service page with Codex selected](evidence/m2-settings-service.png)
- [Behavior page and checkbox/opacity controls](evidence/m2-settings-behavior.png)

These images do not verify mouse hover/press, keyboard navigation through the editable combo, the open popup, or the actual tray popup. The previous UI automation stop remains in effect for mouse/keyboard interaction.

The Mac source locations below are the behavioral/visual reference. Windows locations show the current implementation to compare during manual review. Differences are listed explicitly; timing and rendering still need to be checked in both running apps.

| State / interaction | GhostEdit Mac reference | Windows implementation | Known difference or pending check |
|---|---|---|---|
| Loading | `GhostEdit/Sources/CorrectionFloaterController.swift`: `showLoading`; `FloaterGhostArt.draw(.loading)`, `drawEye`, `drawGlasses`, `drawMouth`, `point` | `src/GhostEdit.App/Views/CorrectionFloater.cs`: `ShowLoading`, `ghost("loading")` | SVG directly uses the normalized top-origin coordinates after accounting for Mac's AppKit y inversion: eye/glasses centers y=40; loading glasses are drawn between the eye highlights and small mouth. Eye highlight sizes/positions and stroke widths scale from the 20 px source art. Windows uses a 220 ms ease-in entrance; the pre-WebView WPF ghost bobs ±5 px over 520 ms per direction, then the CSS ghost bobs 5 px over 700 ms per direction. Actual sustained-load visibility still needs manual confirmation; Mac animation was not captured for timing comparison. |
| No changes | `CorrectionFloaterController.swift`: `showUnchanged`; 40×26 card, 16 px ghost, 11 px green check; 1.2 s dismissal | `CorrectionFloater.cs`: `ShowUnchanged`; 40×26 card; inline check SVG; 1.2 s dismissal | Dimensions and semantic icons match source values; Windows pixels and auto-dismiss timing need manual confirmation. |
| Corrected diff | `CorrectionFloaterController.swift`: `showCorrection`, `attributedPreview`; `DiffSupport.swift`; `FloaterGhostArt.draw(.edited)`, `drawPencil` | `CorrectionFloater.cs`: `ShowEdited`, HTML `.diff`, `ghost("edited")`; core diff in `src/GhostEdit.Core/Text` | Red strike-through deletions, green insertions, 16 px edited ghost, pencil endpoints mapped to y=68/90, and 14 px Copy icon are implemented. z-master confirmed a long diff stays within the work area and exposes its scroll region; actual wheel scrolling and Copy pointer click remain unverified. Mac uses AppKit attributed text; Windows uses WebView2 HTML spans. |
| Copy success | `CorrectionFloaterController.swift`: `copyClicked`; `doc.on.doc` changes to green `checkmark` | `CorrectionFloater.cs`: `OnWebMessage`, `window.ghostEditCopied` | Clipboard gets the complete corrected text; icon/title changes to green check/Copied. No automatic paste. Verify real pointer click while the window remains non-activating. |
| Failure | `CorrectionFloaterController.swift`: `showError`; `FloaterGhostArt.draw(.failed)`; 2.5 s dismissal | `CorrectionFloater.cs`: `ShowError`, `ghost("failed")`; 2.5 s dismissal | 14 px red ghost and red two-line message are implemented; face coordinates use top-origin y=40 eyes and y=66/54 frown. Verify clipping/wrapping and message readability with long errors. |
| Outside close / cancel | `CorrectionFloaterController.swift`: `present`, `FloatingPanelDismissMonitor`; callback invalidates pending work in the app delegate | `CorrectionFloater.cs`: low-level outside mouse hook and `Dismiss`; `TrayController.CancelRequest` invalidates request generation | Windows animates close for 140 ms unless system motion is reduced. Confirm click-through/non-activation behavior, immediate cancellation, and that a late response cannot reopen the floater. |
| Position / bounds | `CorrectionFloaterController.swift`: `present`, `visibleFrame`; `WidgetPositioningSupport.floaterOrigin` | `CorrectionFloater.cs`: `SetPlacement`, `SetEditedSize`; per-monitor DPI and work-area clamp | Windows chooses the selection anchor or mouse fallback and clamps to the monitor work area. Test all edges, taskbar, secondary monitors, 100% and 150% scaling. |
| Background opacity | `ConfigManager.swift`: `defaultFloaterOpacity` (0.42), `clampedFloaterOpacity`; `CorrectionFloaterController.swift`: `FloaterEditChromeView` | `SettingsWindow.cs`: Behavior page; `CorrectionFloater.cs`: `--card-alpha` | Only the correction card background is alpha-adjusted; text/icons remain opaque. Windows preview and actual card use an RGBA color. Compare perceived transparency against Mac. |
| Settings layout / motion | `SettingsWindowController.swift` for Mac settings content; `magpie/internal/gui/assets/app.css` for Magpie navigation/card motion and reduced-motion conventions | `src/GhostEdit.App/Views/SettingsWindow.cs` | Five WPF pages use a left navigation rail, rounded cards, easing, and `SystemParameters.ClientAreaAnimation`. The service page only exposes the configured OpenAI-compatible endpoint. Confirm light/dark contrast, page fit, hotkey recording, and reduced-motion behavior. |

## Windows manual review checklist

1. Open each tray state and settings page in light and dark Windows themes. Confirm all five pages fit and remain readable.
2. Configure a provider you are authorized to use. Select text and trigger loading, corrected, unchanged, and failed responses. Confirm Notepad/source text does not change and the window does not take focus.
3. Click Copy with the pointer, paste manually, and compare the pasted text to the full corrected text. Check the icon's success feedback.
4. Close during loading and confirm the request is canceled; arrange a slow response if available and verify it cannot show afterward. Click outside a completed floater and verify dismissal.
5. Use long multi-line text, then test near all screen edges at 100% and 150% scaling. Confirm readable scrolling, full Copy, and no work-area overflow.
6. Change opacity from its minimum to maximum and confirm only the card background changes. Save, restart, and confirm it persists.
7. Check language, tone, custom prompt and timeout in the captured provider request only where a safe test endpoint is available. Verify launch-at-sign-in, sound, notification, and diagnostics individually; diagnostics must contain event codes only.
8. With Windows animation effects disabled, confirm page/floater movement is removed and Copy/cancel still respond immediately.

## Magpie motion references

`magpie/internal/gui/assets/app.css` defines easing curves and disables selected transitions under `prefers-reduced-motion`. GhostEdit uses the same general approach—short ease-out page transitions and a subdued floater entrance/exit—while honoring Windows' client-area animation setting. These are inspiration, not a claim of identical timing or the same animation engine.

## Developer preview safety

`dotnet run --project tools/GhostEdit.UiPreview/GhostEdit.UiPreview.csproj` launches a separate WPF preview host. It instantiates the production `SettingsWindow` with a temporary `SettingsStore` and a disabled Save button, and it calls the production floater state methods with synthetic examples. The buttons demonstrate sustained loading, a 750 ms synthetic quick response, unchanged/corrected/error states, and the production tray menu rendered without creating a `NotifyIcon`. The menu's Settings action opens the preview-only settings window; Exit closes the preview host. The preview host does not instantiate a `TrayController`, `HttpClient`, or provider classes, and does not change tray or startup settings. Its `GlobalHotkeyService` is constructed only to satisfy the production Settings window dependency; no shortcut is registered because preview mode cannot save. The separate host does not call startup-registration APIs or load the production settings path.
