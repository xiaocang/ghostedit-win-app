param(
    [string]$PreviewExe = (Join-Path $PSScriptRoot '..\tools\GhostEdit.UiPreview\bin\Release\net8.0-windows10.0.19041.0\win-x64\GhostEdit.UiPreview.exe'),
    [int]$TimeoutSeconds = 15
)

$ErrorActionPreference = 'Stop'
$resolvedPreview = (Resolve-Path -LiteralPath $PreviewExe).Path
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

if (-not ('GhostEditMouseInput' -as [type])) {
    Add-Type -TypeDefinition @'
using System.Runtime.InteropServices;
public static class GhostEditMouseInput {
    [DllImport("user32.dll", SetLastError = true)] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll", SetLastError = true)] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, System.UIntPtr extraInfo);
}
'@
}

$leftDown = 0x0002
$leftUp = 0x0004
$process = Start-Process -FilePath $resolvedPreview -ArgumentList '--test-provider-dropdown' -PassThru

function Wait-ForElement([System.Windows.Automation.AutomationElement]$Root, [string]$AutomationId, [int]$Seconds) {
    $condition = [System.Windows.Automation.PropertyCondition]::new(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $AutomationId)
    $until = [DateTime]::UtcNow.AddSeconds($Seconds)
    do {
        $element = $Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
        if ($null -ne $element) { return $element }
        Start-Sleep -Milliseconds 150
    } while ([DateTime]::UtcNow -lt $until)
    throw "Timed out waiting for UI element '$AutomationId'."
}

function Click-Element([System.Windows.Automation.AutomationElement]$Element) {
    Bring-IntoView $Element $script:pageScrollViewer
    $point = $Element.GetClickablePoint()
    [void][GhostEditMouseInput]::SetCursorPos([int]$point.X, [int]$point.Y)
    [GhostEditMouseInput]::mouse_event($leftDown, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 40
    [GhostEditMouseInput]::mouse_event($leftUp, 0, 0, 0, [UIntPtr]::Zero)
}

function Bring-IntoView([System.Windows.Automation.AutomationElement]$Element,
    [System.Windows.Automation.AutomationElement]$PageScrollViewer) {
    if (-not $Element.Current.IsOffscreen) { return }
    $scroll = [System.Windows.Automation.ScrollPattern]$PageScrollViewer.GetCurrentPattern(
        [System.Windows.Automation.ScrollPattern]::Pattern)
    $viewport = $PageScrollViewer.Current.BoundingRectangle
    $target = $Element.Current.BoundingRectangle
    $currentPercent = $scroll.Current.VerticalScrollPercent
    $preferDown = $target.Top -ge $viewport.Bottom -or
        ($target.Top -ge $viewport.Top -and $currentPercent -lt 50)
    $preferred = [System.Collections.Generic.List[double]]::new()
    $opposite = [System.Collections.Generic.List[double]]::new()
    if ($preferDown) {
        for ($percent = [Math]::Min(100, $currentPercent + 15); $percent -le 100; $percent += 15) {
            $preferred.Add([Math]::Min(100, $percent))
        }
        for ($percent = [Math]::Max(0, $currentPercent - 15); $percent -ge 0; $percent -= 15) {
            $opposite.Add([Math]::Max(0, $percent))
        }
    } else {
        for ($percent = [Math]::Max(0, $currentPercent - 15); $percent -ge 0; $percent -= 15) {
            $preferred.Add([Math]::Max(0, $percent))
        }
        for ($percent = [Math]::Min(100, $currentPercent + 15); $percent -le 100; $percent += 15) {
            $opposite.Add([Math]::Min(100, $percent))
        }
    }
    foreach ($percent in @($preferred) + @($opposite)) {
        $scroll.SetScrollPercent([System.Windows.Automation.ScrollPattern]::NoScroll, $percent)
        Start-Sleep -Milliseconds 120
        if (-not $Element.Current.IsOffscreen) { return }
    }
    throw "Element '$($Element.Current.AutomationId)' remains offscreen after directional scrolling."
}

function Find-ProviderItem([string]$Name, [int]$Seconds) {
    $condition = [System.Windows.Automation.PropertyCondition]::new(
        [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
        [System.Windows.Automation.ControlType]::ComboBoxItem)
    $until = [DateTime]::UtcNow.AddSeconds($Seconds)
    do {
        $items = [System.Windows.Automation.AutomationElement]::RootElement.FindAll(
            [System.Windows.Automation.TreeScope]::Descendants, $condition)
        foreach ($item in $items) {
            if (-not $item.Current.IsOffscreen -and $item.Current.Name -like "*$Name*") { return $item }
        }
        Start-Sleep -Milliseconds 150
    } while ([DateTime]::UtcNow -lt $until)
    throw "Provider option '$Name' did not appear in the open dropdown."
}

function Assert-SelectedProvider([System.Windows.Automation.AutomationElement]$Combo, [string]$Expected) {
    $pattern = [System.Windows.Automation.SelectionPattern]$Combo.GetCurrentPattern(
        [System.Windows.Automation.SelectionPattern]::Pattern)
    $selected = $pattern.Current.GetSelection()
    if ($selected.Count -ne 1 -or $selected[0].Current.Name -notlike "*$Expected*") {
        $actual = ($selected | ForEach-Object { $_.Current.Name }) -join ', '
        throw "Expected provider '$Expected' to be selected; actual selection: '$actual'."
    }
}

try {
    $root = [System.Windows.Automation.AutomationElement]::RootElement
    $settings = Wait-ForElement $root 'GhostEditSettingsWindow' $TimeoutSeconds
    $script:pageScrollViewer = Wait-ForElement $settings 'SettingsPageScrollViewer' $TimeoutSeconds
    $profileManagement = Wait-ForElement $settings 'AiProfileManagementExpander' $TimeoutSeconds
    $expandPattern = [System.Windows.Automation.ExpandCollapsePattern]$profileManagement.GetCurrentPattern(
        [System.Windows.Automation.ExpandCollapsePattern]::Pattern)
    if ($expandPattern.Current.ExpandCollapseState -ne [System.Windows.Automation.ExpandCollapseState]::Expanded) {
        $expandPattern.Expand()
    }
    $provider = Wait-ForElement $settings 'AiProviderPicker' $TimeoutSeconds
    Bring-IntoView $provider $script:pageScrollViewer

    # OpenAI is different from the seeded Codex profile; a real pointer click on its
    # popup item must switch the profile and expose API endpoint/key fields.
    Click-Element $provider
    $openAiItem = Find-ProviderItem 'OpenAI' $TimeoutSeconds
    Click-Element $openAiItem
    Start-Sleep -Milliseconds 300
    Assert-SelectedProvider $provider 'OpenAI'
    $endpoint = Wait-ForElement $settings 'AiProviderEndpointRow' $TimeoutSeconds
    $apiKey = Wait-ForElement $settings 'AiProviderApiKeyRow' $TimeoutSeconds
    Bring-IntoView $endpoint $script:pageScrollViewer
    if ($endpoint.Current.IsOffscreen) {
        throw 'OpenAI selection did not reveal the endpoint setting.'
    }
    Bring-IntoView $apiKey $script:pageScrollViewer
    if ($apiKey.Current.IsOffscreen) {
        throw 'OpenAI selection did not reveal endpoint and API key settings.'
    }

    # Switch back to the already configured CLI profile with another real pointer
    # click and verify provider-specific fields change instead of only the label.
    Click-Element $provider
    $codexItem = Find-ProviderItem 'Codex CLI' $TimeoutSeconds
    Click-Element $codexItem
    Start-Sleep -Milliseconds 300
    Assert-SelectedProvider $provider 'Codex CLI'
    $advancedOptions = Wait-ForElement $settings 'AiAdvancedServiceExpander' $TimeoutSeconds
    Bring-IntoView $advancedOptions $script:pageScrollViewer
    $advancedPattern = [System.Windows.Automation.ExpandCollapsePattern]$advancedOptions.GetCurrentPattern(
        [System.Windows.Automation.ExpandCollapsePattern]::Pattern)
    if ($advancedPattern.Current.ExpandCollapseState -ne [System.Windows.Automation.ExpandCollapseState]::Expanded) {
        $advancedPattern.Expand()
    }
    $executable = Wait-ForElement $settings 'AiProviderExecutableRow' $TimeoutSeconds
    Bring-IntoView $executable $script:pageScrollViewer
    if ($executable.Current.IsOffscreen -or -not $endpoint.Current.IsOffscreen) {
        throw 'Codex CLI selection did not switch to its executable-path settings.'
    }

    Write-Output 'PASS: pointer clicks changed OpenAI and Codex CLI selections and switched provider-specific fields.'
}
finally {
    if (-not $process.HasExited) {
        Stop-Process -Id $process.Id -Force
        Wait-Process -Id $process.Id -Timeout 5 -ErrorAction SilentlyContinue
    }
}
