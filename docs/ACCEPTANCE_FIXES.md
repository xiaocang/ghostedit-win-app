# User acceptance follow-up

Status: UI fixes and preview additions are ready for z-master review. The production solution builds with 0 warnings and 0 errors. z-master manually confirmed the dropdown, provider list, loading-to-diff demo, and tray menu preview. No real user selection was sent.

## Windows UI feedback

- Floater diff text is 16 px, status text is 14 px, error text is 13 px, and the Copy hit target is 24 × 24 px. WPF measurement uses the same 16/13 px sizes so the larger text is included in window sizing.
- Loading, unchanged, corrected, and error states use the same WebView document and update through JavaScript instead of reloading HTML. The loading ghost is rendered only by the WebView SVG; the native PNG overlay and delayed handoff are removed to prevent two icons or position/size jumps. WebView initialization can leave a brief blank interval on first display and needs actual visual confirmation.
- The generated GhostEdit ICO is embedded as the executable icon. The same PNG is used in the Settings title/header and the tray Settings menu. The tray menu now has a compact rounded surface and Magpie-like hover treatment in light and dark mode.
- Settings layout is denser. Buttons, text/password boxes, checkboxes and all combo boxes use consistent colors and rounded geometry with hover, focus, selected, pressed and disabled feedback. Non-editable dropdowns open from the full field and their popup minimum width follows the field width. The editable model combo retains a focusable text part and remains keyboard reachable through its parent control.
- Provider selectors show the matching Magpie icon for the eleven providers with an available source mark. Custom OpenAI-compatible and OrcaRouter use GhostEdit monogram badges. Icon source and license are recorded in `THIRD_PARTY_NOTICES.md`.
- Read-only preview screenshots are in `docs/evidence/m2-settings-general.png`, `docs/evidence/m2-settings-service.png`, and `docs/evidence/m2-settings-behavior.png`.

## Codex CLI investigation

Local metadata showed Codex CLI `0.164.0`, `codex login status` reported an authenticated session, and the installed `exec --help` supports every option still used by GhostEdit. `codex debug models` returned 9 local model choices; examples included `gpt-6.1-sol` and `gpt-6-astra`, while GhostEdit had been forcing `gpt-5.6-luna`. That model mismatch is a concrete reason the selected Codex service could fail.

GhostEdit now leaves the Codex model blank by default so the CLI's configured model is used. The Model refresh action reads the installed CLI's model list without making a correction request, and connection errors distinguish missing login, unavailable model, usage limit, timeout and incompatible CLI. The invocation now honors the user's Codex provider/model configuration, while keeping per-request rules ignored, project-doc loading disabled, a read-only sandbox, ephemeral execution, and agent features disabled.

A single controlled connection request was made through the production `EasyDictProviderFactory` using an ephemeral Codex profile with blank model and executable path, the same fixed synthetic sentence used by the Settings Test connection flow, and a 20-second cancellation limit. It returned a non-empty result in 14.8 seconds; response text and credentials were not logged. The current GhostEdit settings contain one enabled `custom-openai` default profile and no saved Codex profile, so there is no `gpt-5.6-luna` Codex override to clear in this settings file. A newly added Codex profile should leave Model blank to use the local Codex CLI default; an already saved explicit model remains until the user clears and saves it. The user's actual correction selection was not sent.

## Review limitations

- Screenshots are static renders of the production Settings window in the isolated preview host. No mouse or keyboard automation was used.
- Actual hover/focus/pressed behavior, open dropdown contents, tray menu appearance, floater animation timing on the user's machine, cross-app selection/Copy, display scaling, and a real Codex request still need review.
- The final loading render and WebView initialization delay should still be observed on Windows.

## Follow-up: loading ghost transparency and Codex model refresh

The loading state is rendered only in the WebView and its card surface is fully
transparent, without border or shadow; it does not use the configured result
opacity. The single SVG loading ghost retains its animation. The unchanged state
uses the same configured card background opacity as other result states. Copy
shows a green check briefly only after clipboard writing succeeds; failures keep
the error path.

Codex model refresh remains explicitly enabled for the Codex CLI provider. CLI
launch/timeout/compatibility failures now surface their specific message in the
settings status instead of the generic provider error. On this machine,
`codex debug models` returned nine entries including `gpt-6-luna`. Release
build passed with 0 warnings and 0 errors. The actual Settings button click was
not exercised in this update, so that UI path remains to be observed. The new
loading handoff, no-change opacity, and Copy feedback still need actual pointer
and visual confirmation using the Developer UI preview described in README.

## O16: non-activating floater input (reviewed 2026-10-26)

This review supersedes earlier entries in this file that said the floater input path still needed pointer confirmation.

The final implementation suppresses WebView composition mouse-down/up forwarding to prevent the floater from taking foreground. Copy is handled by a transparent, non-focusable WPF hit target. The diff's vertical scrollbar uses a transparent WPF track/thumb driven by DOM scroll metrics; dragging updates the WebView diff scroll position. Wheel input remains handled by WebView2.

@z-master manually verified in the isolated synthetic UI preview:
- ordinary diff click, Copy down/up, and scrollbar track/thumb down/up kept the main preview foreground (`0x11F130A`);
- Copy wrote text and showed the green check;
- wheel scrolling moved `scrollTop` from 0 to 500;
- track drag reached `scrollTop=1238` / Line 48, and a track click returned to the top;
- outside click dismissed the floater, with foreground unchanged after 350 ms.

Evidence: `artifacts/o16-body-copy-nonactivation.png`, `artifacts/o16-scrollbar-nonactivation.png`, and `artifacts/o16-outside-closed.png`. The reviewer independently ran the Release offline suite: 71/71 passed; `git diff --check` passed. The implementation build was Release with 0 warnings and 0 errors. The tested preview is synthetic and isolated: this does not validate correction from an installed build, a real cross-application selection/clipboard, provider requests from the installer, every DPI scale, or multi-display behavior. The older Inno Setup installer was not rebuilt and does not contain this fix. For source testing, open the repository and use `dotnet run --project tools\GhostEdit.UiPreview\GhostEdit.UiPreview.csproj`; choose **Corrected text and diff** or **Long multi-line diff**.
