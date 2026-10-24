# M1 Host Spike

Date: 2026-10-24

## WinUI 3 + WebView2

The initial WinUI 3 + WebView2 host built with the pinned .NET 8 SDK and
Windows App SDK. A separate borderless WebView2 floater used
`AppWindow.Show(false)`, `WS_EX_NOACTIVATE`, and transparent WebView2/HTML/CSS
backgrounds. It did not become the foreground window, and bounds matched at
192 DPI. The rendered WebView2 surface nevertheless remained opaque off-white,
so the yellow WinUI content behind it was invisible.

This matches [Microsoft's WinUI 3 WebView2 transparency documentation](https://learn.microsoft.com/en-us/microsoft-edge/webview2/platforms/winui3-windows-app-sdk#transparency),
which states that WinUI 3 does not support transparent backgrounds.

## WPF + standard WebView2

After z-master reviewed the evidence and approved WPF for M1, a separate WPF
probe was built with WebView2 `1.0.3967.48`. It uses `AllowsTransparency`, a
transparent WPF background, `ShowActivated=false`, and transparent WebView2,
HTML, and CSS backgrounds around a translucent card.

Observed result on the current 192-DPI display:

- The screenshot shows a solid yellow test surface behind the translucent
  card, confirming that the surface behind it shows through.
- The foreground handle/title before showing and immediately after showing the
  floater were identical: `0xDB0DBA` (foreground application title redacted).
  Showing the floater did not change foreground activation.
- WPF-reported floater bounds were `460,316`, size `450 x 124` DIP. The monitor
  scale reported by WPF was `2 x 2`; the captured floater bounds were
  `900 x 248` physical pixels.
- Computer-use `sky.click` on the probe's Copy button did not update the host
  callback record; the main probe window appeared in the foreground. A second
  run with `WM_MOUSEACTIVATE → MA_NOACTIVATE` produced the same observation.
  The computer-use skill says its input methods activate the target window, so
  this does not establish the behavior of a physical user click. Actual Copy
  activation, click-time focus, and outside-close behavior remain unverified
  and are listed for manual M1 acceptance.

Evidence:

- `docs/evidence/wpf-webview2-probe.png` — crop contains only the floater; the
  known yellow test surface behind it makes transparency visible.
- `docs/evidence/wpf-webview2-probe.txt` — foreground handle/title and DPI/
  bounds recorded by the app.

No `WebView2CompositionControl` experiment was needed to show transparency.
z-master approved continuing M1 with standard WPF WebView2 despite the
unverified click test. The probe does not constitute M1 acceptance; its source
has been removed after integrating a separate WPF app host.

