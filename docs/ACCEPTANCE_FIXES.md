# User acceptance follow-up

Status: UI fixes and preview additions are ready for z-master review. The production solution builds with 0 warnings and 0 errors. z-master manually confirmed the dropdown, provider list, loading-to-diff demo, and tray menu preview. No real user selection was sent.

## Windows UI feedback

- Floater diff text is 16 px, status text is 14 px, error text is 13 px, and the Copy hit target is 24 × 24 px. WPF measurement uses the same 16/13 px sizes so the larger text is included in window sizing.
- Each correction floater displays an immediate WPF ghost animation while WebView2 initializes. The overlay stays visible for at least 220 ms, then reveals the WebView state. Both WPF and CSS loading bob use visible 5 px motion. Subsequent states update the existing document through JavaScript instead of reloading HTML; WebView shutdown COM races are safely ignored.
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
- The float loading overlay's WPF bob clock is explicitly stopped on state reveal and window close. The final render/state transitions should still be observed on Windows.
