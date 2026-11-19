# M3 AI service and verification matrix

## Status

The integration is implemented against the vendored EasyDict snapshot and has passed offline build/protocol tests. No provider was tested with real credentials or a live service in this environment. The Settings page offers an explicit connection test; it sends a short synthetic correction request only after the user clicks it. A provider showing “Connected” means that request completed, not that every model or account entitlement was verified.

## Provider capabilities

| Provider | EasyDict class | Request protocol and endpoint | Authentication | Model selection | Offline verification / limits |
|---|---|---|---|---|---|
| OpenAI | `OpenAIService` | Responses API by default; configured URL is sent as given | Required bearer key | Static suggestions; editable model field | Shared OpenAI-compatible adapter path/header test; no online account verification |
| DeepSeek | `DeepSeekService` | Chat Completions; full URL, default `/v1/chat/completions` | Required bearer key | Live `/models` catalog | Shared protocol path/auth/cancel/error coverage; catalog not queried online |
| Groq | `GroqService` | Chat Completions; full URL | Required bearer key | Static EasyDict suggestions; editable model field | Shared protocol path/auth coverage; no online account verification |
| Zhipu AI | `ZhipuService` | Chat Completions; full URL | Required bearer key | Live provider catalog | Shared protocol path/auth coverage; catalog not queried online |
| Kimi | `KimiService` | Chat Completions; full URL | Required bearer key | Live provider catalog | Shared protocol path/auth coverage; catalog not queried online |
| GitHub Models | `GitHubModelsService` | Chat Completions; full URL | Required bearer key | Static EasyDict suggestions; editable model field | Shared protocol path/auth coverage; account entitlement not verified |
| Gemini | `GeminiService` | Native Generative Language `streamGenerateContent` SSE | Required key in query string (EasyDict protocol) | Static suggestions; editable model field | Native request, prompt fields and response parsing tested with offline handler; no online verification |
| OpenRouter | `OpenRouterService` | Chat Completions; full URL | Required bearer key | Live `/models` catalog | Shared protocol path/auth coverage; catalog not queried online |
| OrcaRouter | `OrcaRouterService` | Chat Completions; full URL | Required bearer key | Live authenticated `/models` catalog | Shared protocol path/auth coverage; catalog not queried online |
| Custom OpenAI-compatible | GhostEdit adapter over `BaseOpenAIService` | Chat Completions or Responses according to configured full endpoint | Optional bearer key; no host-name heuristic | Manual model identifier | Offline request and no-key route covered; gateways vary in protocol support |
| Claude Code CLI | `ClaudeCodeService` | Local CLI process, streaming JSON events | Uses the user's existing CLI sign-in; never auto-runs during install/start | Static aliases; optional executable path; no background discovery | Prompt overrides wired; live CLI account/process not available for verification |
| Codex CLI | `CodexCliService` | Local `codex exec --json` process | Uses the user's existing CLI sign-in; never auto-runs during install/start | Static aliases; optional executable path | Explicit path is forwarded to CLI locator; live CLI account/process not available for verification |
| External Ollama | `OllamaService` | OpenAI-compatible Chat Completions to an already-running server | No key required | Explicit refresh combines the configured server's `/api/tags` with Ollama's public cloud model catalog; cloud entries are shown with `:cloud` for the local Ollama connector | Cloud catalog is names only; no model is pulled or started by GhostEdit. Local and cloud catalogs were exercised with offline handlers; no cloud inference was requested |

Model names are suggestions unless refreshed from a provider. The editable model field accepts provider-specific names. Live catalog refresh is available only for services with an EasyDict catalog implementation and the external Ollama connector. A refresh or connection test is always user initiated; GhostEdit does not scan accounts or start CLI/model processes in the background.

## Prompt and response behavior

All providers receive GhostEdit's shared language, tone, custom-instruction and protected-token policy. The vendored request contract adds `SystemPromptOverride` and `UserPromptOverride`; the OpenAI-compatible base class, native Gemini implementation and both CLI implementations consume those fields. The response validator shared by every GhostEdit adapter rejects empty output, separator-only output and empty `[CORRECTED]` blocks before parsing. The final parsed correction is what enters the existing token restoration and diff workflow.

## Offline evidence

- `dotnet build GhostEdit.sln -c Debug --no-restore`: 0 warnings, 0 errors.
- `dotnet test tests/GhostEdit.Core.Tests/GhostEdit.Core.Tests.csproj -c Debug --no-restore`: 48 passed.
- Both vendored EasyDict projects pin direct package versions and include `packages.lock.json`; `dotnet restore GhostEdit.sln --locked-mode` succeeded with SDK 8.0.416 selected by `global.json`. Application project references use repository-relative paths.
- Offline handlers check the full configured request URI for each OpenAI-compatible vendor, bearer key presence, optional no-key custom gateway, Gemini's native route and prompt fields, a successful OpenAI Responses stream and prompt payload, external cancellation, required-key rejection before network access, and malformed/empty correction bodies.
- Profile-state tests cover adding a provider without changing an existing profile/key and retaining the chosen default when another profile is selected.
- A simulated CLI executable with a path containing spaces exercises Claude Code and Codex end to end. It checks UTF-8 Chinese/emoji/diacritics on stdin and system prompt delivery, CLI error exit and malformed output handling, cancellation and timeout, and that the subprocess is gone afterward. Cancellation waits for a dedicated hang-ready handshake before triggering; the runner timeout test uses the same signal.
- No live network calls were made during offline tests. Authenticated model discovery and provider billing/account constraints remain unverified until a user runs the explicit Settings action with their own account.
