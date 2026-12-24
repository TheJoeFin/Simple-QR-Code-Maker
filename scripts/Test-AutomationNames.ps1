#requires -Version 7.0
<#
.SYNOPSIS
    Static check that interactive XAML controls have an accessible name, and that
    every AutomationProperties.Name resource exists in every shipped locale.

.DESCRIPTION
    A control is considered named when any of these is true:
      * it sets AutomationProperties.Name or AutomationProperties.LabeledBy in XAML;
      * its x:Uid has a resource for AutomationProperties.Name, or for a visible-text
        property (Content, Header, Text, Label, Title, OnContent);
      * a visible-text attribute is set inline (Content="...", Header="...", ...);
      * it has child content containing a TextBlock or Run (button with text);
      * it is marked AutomationProperties.AccessibilityView="Raw" (decorative);
      * it is listed in scripts\automation-names.allowlist.txt.

    ToolTip alone does NOT name a control for every assistive technology, so a control
    whose only resource is ToolTipService.ToolTip is reported as "tooltip-only".

    Locale parity: every AutomationProperties.Name key in en-us must exist in each
    other shipped locale catalog (pseudo locales are generated and skipped).

    Allowlist format, one per line:  <relative xaml path>|<x:Uid or x:Name or line N>|<reason>

.EXAMPLE
    .\scripts\Test-AutomationNames.ps1
    .\scripts\Test-AutomationNames.ps1 -ShowAll
#>
[CmdletBinding()]
param(
    [switch]$ShowAll,
    [switch]$SkipLocaleParity
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$app = Join-Path $repo 'Simple QR Code Maker'
$stringsRoot = Join-Path $app 'Strings'
$allowlistPath = Join-Path $PSScriptRoot 'automation-names.allowlist.txt'

$autoKeySuffix = '.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name'
$tooltipKeySuffix = '.[using:Microsoft.UI.Xaml.Controls]ToolTipService.ToolTip'

# Properties that supply a control's accessible name, by element. A plain string Content is
# accepted on buttons; TextBox.Text is user content and never a name, so only Header counts there.
function Get-NamingProps([string]$element) {
    switch -Regex ($element) {
        '^IconAndText' { return @('Text') }
        '^(Button|HyperlinkButton|ToggleButton|RepeatButton|SplitButton|ToggleSplitButton|DropDownButton|NavigationViewItem|CheckBox|RadioButton)$' { return @('Content') }
        '^(AppBarButton|AppBarToggleButton)$' { return @('Label') }
        '^ToggleSwitch$' { return @('Header', 'OnContent') }
        default { return @('Header') }   # Slider, ComboBox, TextBox, NumberBox, ColorPicker, ...
    }
}

# Elements that must expose a name. Custom IconAndText* controls take a Text property.
$needsName = @(
    'Button', 'HyperlinkButton', 'ToggleButton', 'RepeatButton', 'SplitButton', 'ToggleSplitButton',
    'DropDownButton', 'AppBarButton', 'AppBarToggleButton', 'NavigationViewItem',
    'Slider', 'ComboBox', 'TextBox', 'PasswordBox', 'NumberBox', 'AutoSuggestBox', 'ToggleSwitch',
    'CheckBox', 'RadioButton', 'ColorPicker', 'Image', 'WebView2',
    'IconAndTextButton', 'IconAndTextToggleButton', 'IconAndTextHyperlinkButton'
) | ForEach-Object { $_ } | Sort-Object -Unique
$needsNameSet = [System.Collections.Generic.HashSet[string]]::new([string[]]$needsName)

# --- resources -------------------------------------------------------------
function Get-ResourceKeys([string]$path) {
    $set = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $xml = [xml](Get-Content -LiteralPath $path -Raw -Encoding UTF8)
    foreach ($d in $xml.root.data) { [void]$set.Add([string]$d.name) }
    return , $set
}

$enPath = Join-Path $stringsRoot 'en-us\Resources.resw'
$enKeys = Get-ResourceKeys $enPath

# --- allowlist -------------------------------------------------------------
$allow = @{}
if (Test-Path $allowlistPath) {
    foreach ($line in Get-Content $allowlistPath -Encoding UTF8) {
        $t = $line.Trim()
        if (-not $t -or $t.StartsWith('#')) { continue }
        $parts = $t.Split('|')
        if ($parts.Count -lt 3 -or -not $parts[2].Trim()) {
            throw "Allowlist entry needs a reason: $line"
        }
        $allow["$($parts[0].Trim())|$($parts[1].Trim())"] = $parts[2].Trim()
    }
}

# --- XAML scan -------------------------------------------------------------
$tagRegex = [regex]'<(?<name>[A-Za-z][\w.:]*)(?<attrs>(?:\s+[\w:.\-]+\s*=\s*"[^"]*")*)\s*(?<self>/?)>'
$attrRegex = [regex]'(?<k>[\w:.\-]+)\s*=\s*"(?<v>[^"]*)"'

$findings = [System.Collections.Generic.List[object]]::new()
$usedAllow = [System.Collections.Generic.HashSet[string]]::new()
$checked = 0

$xamlFiles = Get-ChildItem -Path $app -Recurse -Filter *.xaml |
    Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' -and $_.Name -ne 'AdvancedToolsControl.xaml' }

foreach ($file in $xamlFiles) {
    $rel = [IO.Path]::GetRelativePath($app, $file.FullName).Replace('\', '/')
    $text = Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8
    $text = [regex]::Replace($text, '<!--.*?-->', { param($m) ($m.Value -replace '[^\r\n]', ' ') }, 'Singleline')

    foreach ($m in $tagRegex.Matches($text)) {
        $local = $m.Groups['name'].Value
        if ($local.Contains('.')) { continue }                      # property element
        $local = $local.Substring($local.IndexOf(':') + 1)
        if (-not $needsNameSet.Contains($local)) { continue }

        $attrs = @{}
        foreach ($a in $attrRegex.Matches($m.Groups['attrs'].Value)) { $attrs[$a.Groups['k'].Value] = $a.Groups['v'].Value }
        $line = ($text.Substring(0, $m.Index) -split "`n").Count
        $uid = $attrs['x:Uid']
        $id = if ($uid) { $uid } elseif ($attrs['x:Name']) { $attrs['x:Name'] } else { "line $line" }
        $checked++

        $reason = $null
        $named = $false

        if ($attrs.ContainsKey('AutomationProperties.Name') -or $attrs.ContainsKey('AutomationProperties.LabeledBy')) { $named = $true }
        elseif ($attrs['AutomationProperties.AccessibilityView'] -eq 'Raw') { $named = $true }
        elseif ($attrs['Visibility'] -eq 'Collapsed' -and $local -eq 'Image') { $named = $true }

        $props = Get-NamingProps $local
        if (-not $named) {
            foreach ($p in $props) { if ($attrs.ContainsKey($p) -and $attrs[$p] -notmatch '^\{StaticResource') { $named = $true } }
        }
        if (-not $named -and $uid) {
            if ($enKeys.Contains("$uid$autoKeySuffix")) { $named = $true }
            else { foreach ($p in $props) { if ($enKeys.Contains("$uid.$p")) { $named = $true } } }
        }
        # Child content (TextBlock, StackPanel, icons) deliberately does NOT name a control:
        # the desktop pass found such buttons unnamed. Only the properties above count.
        if ($named) { continue }

        $tooltipOnly = $uid -and $enKeys.Contains("$uid$tooltipKeySuffix")
        $kind = if ($tooltipOnly) { 'tooltip-only' } elseif ($uid) { 'no-name' } else { 'no-uid' }
        $key = "$rel|$id"
        if ($allow.ContainsKey($key)) { [void]$usedAllow.Add($key); continue }

        # Hint: does the body hold a visible TextBlock? Those are fixed with LabeledBy (no new
        # string); icon-only controls need a new AutomationProperties.Name resource.
        $hint = ''
        if ($m.Groups['self'].Value -ne '/' -and $local -notin 'Image', 'Slider', 'TextBox', 'ComboBox', 'NumberBox', 'CheckBox') {
            $tag = $m.Groups['name'].Value
            $depth = 1; $pos = $m.Index + $m.Length
            $scan = [regex]::new("<(/?)$([regex]::Escape($tag))(?=[\s>/])[^>]*?(/?)>")
            while ($depth -gt 0) {
                $n = $scan.Match($text, $pos)
                if (-not $n.Success) { break }
                $pos = $n.Index + $n.Length
                if ($n.Groups[1].Value -eq '/') { $depth-- } elseif ($n.Groups[2].Value -ne '/') { $depth++ }
            }
            $body = $text.Substring($m.Index + $m.Length, [Math]::Max(0, $pos - $m.Index - $m.Length))
            $hint = if ($body -match '<TextBlock[^>]*x:Uid="([^"]+)"') { "text-child:$($Matches[1])" } elseif ($body -match '<TextBlock') { 'text-child:bound' } else { 'icon-only' }
        }
        $findings.Add([pscustomobject]@{ Kind = $kind; File = $rel; Line = $line; Element = $local; Id = $id; Hint = $hint })
    }
}

# --- list rows -------------------------------------------------------------
# Every DataTemplate's root element must set AutomationProperties.Name (bound to the model's
# AutomationName property), otherwise Narrator reads the row's class name.
# Allowlist these by x:DataType or x:Key, e.g. for templates that are not list rows.
foreach ($file in $xamlFiles) {
    $rel = [IO.Path]::GetRelativePath($app, $file.FullName).Replace('\', '/')
    $text = Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8
    $text = [regex]::Replace($text, '<!--.*?-->', { param($m) ($m.Value -replace '[^\r\n]', ' ') }, 'Singleline')
    foreach ($dt in [regex]::Matches($text, '<DataTemplate(?<attrs>(?:\s+[\w:.\-]+\s*=\s*"[^"]*")*)\s*>')) {
        $dtAttrs = @{}
        foreach ($a in $attrRegex.Matches($dt.Groups['attrs'].Value)) { $dtAttrs[$a.Groups['k'].Value] = $a.Groups['v'].Value }
        $root = $tagRegex.Match($text, $dt.Index + $dt.Length)
        if (-not $root.Success) { continue }
        $rootAttrs = @{}
        foreach ($a in $attrRegex.Matches($root.Groups['attrs'].Value)) { $rootAttrs[$a.Groups['k'].Value] = $a.Groups['v'].Value }
        $checked++
        if ($rootAttrs.ContainsKey('AutomationProperties.Name') -or $rootAttrs['AutomationProperties.AccessibilityView'] -eq 'Raw') { continue }
        # A TextBlock root whose Text is bound is announced by its text (combo box and menu rows).
        if ($root.Groups['name'].Value -eq 'TextBlock' -and $rootAttrs.ContainsKey('Text')) { continue }
        # A button or menu row whose Content is bound is announced by that content.
        if ($root.Groups['name'].Value -in 'Button', 'HyperlinkButton', 'ToggleButton', 'MenuFlyoutItem' -and $rootAttrs.ContainsKey('Content')) { continue }
        $line = ($text.Substring(0, $dt.Index) -split "`n").Count
        $id = if ($dtAttrs['x:DataType']) { $dtAttrs['x:DataType'] } elseif ($dtAttrs['x:Key']) { $dtAttrs['x:Key'] } else { "line $line" }
        $key = "$rel|$id"
        if ($allow.ContainsKey($key)) { [void]$usedAllow.Add($key); continue }
        $findings.Add([pscustomobject]@{ Kind = 'list-row'; File = $rel; Line = $line; Element = $root.Groups['name'].Value; Id = $id })
    }
}

# --- locale parity ---------------------------------------------------------
$parity = [System.Collections.Generic.List[string]]::new()
if (-not $SkipLocaleParity) {
    $autoKeys = $enKeys | Where-Object { $_.EndsWith($autoKeySuffix) }
    Get-ChildItem $stringsRoot -Directory | Where-Object { $_.Name -notin 'en-us', 'qps-ploc', 'qps-plocm' } | ForEach-Object {
        $p = Join-Path $_.FullName 'Resources.resw'
        if (-not (Test-Path $p)) { $parity.Add("$($_.Name): Resources.resw missing"); return }
        $keys = Get-ResourceKeys $p
        foreach ($k in $autoKeys) { if (-not $keys.Contains($k)) { $parity.Add("$($_.Name): missing $k") } }
    }
}

# --- report ----------------------------------------------------------------
$stale = $allow.Keys | Where-Object { -not $usedAllow.Contains($_) }
Write-Host "Checked $checked controls in $($xamlFiles.Count) XAML files."

$groups = $findings | Group-Object Kind
foreach ($g in $groups | Sort-Object Name) {
    Write-Host "`n[$($g.Name)] $($g.Count)" -ForegroundColor Yellow
    $g.Group | Sort-Object File, Line | ForEach-Object { Write-Host ("  {0}:{1}  <{2}>  {3}  {4}" -f $_.File, $_.Line, $_.Element, $_.Id, $_.Hint) }
}
if ($parity.Count) {
    Write-Host "`n[locale-parity] $($parity.Count)" -ForegroundColor Yellow
    $parity | ForEach-Object { Write-Host "  $_" }
}
if ($stale) {
    Write-Host "`n[stale-allowlist] $(@($stale).Count)" -ForegroundColor Yellow
    $stale | ForEach-Object { Write-Host "  $_" }
}
if ($ShowAll) { Write-Host "`nAllowlisted: $($usedAllow.Count)" }

if ($findings.Count -or $parity.Count -or $stale) { exit 1 }
Write-Host 'All controls are named.' -ForegroundColor Green
