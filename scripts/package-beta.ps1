# Build the standalone beta Workshop item from a dual build of UNREP and Controls.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Packages,
    [Parameter(Mandatory)][string]$Destination,
    [string]$Thumbnail
)
$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $Packages).Path
$metadata = Join-Path $PSScriptRoot '../workshop/beta/_info.ini'
if (Test-Path -LiteralPath $Destination) { throw "Use a fresh destination. Existing path: $Destination" }
if (!$Thumbnail) { $Thumbnail = Join-Path $source 'UNREP/thumbnail.jpg' }
if (!(Test-Path -LiteralPath $Thumbnail -PathType Leaf)) {
    throw 'Generate the UNREP thumbnail with create-mod-icons.ps1 or pass -Thumbnail.'
}

function Get-BetaHash([string]$Folder, [string]$Dll) {
    $manifest = Get-Content -LiteralPath "$source/$Folder/keel.ini"
    $pattern = '^' + [regex]::Escape($Dll) + '\s*=\s*sha256:([a-f0-9]{64})\s*$'
    $entries = @($manifest | Where-Object { $_ -match $pattern })
    if ($entries.Count -ne 1 -or $entries[0] -notmatch $pattern) { throw "Expected one build rule for $Dll" }
    return $Matches[1].ToLowerInvariant()
}

$hash = Get-BetaHash 'UNREP' 'UNREP.Beta.dll'
if ($hash -ne (Get-BetaHash 'ControlsAndSettings' 'beta/Controls.dll')) {
    throw 'UNREP and Controls must target the same beta.'
}
$beta = @(Get-Content -LiteralPath "$source/../inputs.json" -Raw | ConvertFrom-Json | Where-Object Branch -eq 'beta')
if ($beta.Count -ne 1 -or $beta[0].Hash -ne $hash -or
    !(Get-Content -LiteralPath $metadata).Contains("ExactVersion=$($beta[0].Version)")) {
    throw 'Review the beta listing for the selected Sea Power version.'
}

New-Item -ItemType Directory -Path $Destination | Out-Null
foreach ($item in 'unit_extensions','missions','supplies.ini','supplies.yml','VERTREP-LICENSE.txt','MNO-LICENSE.txt','YamlDotNet.dll') {
    Copy-Item -LiteralPath "$source/UNREP/$item" -Destination $Destination -Recurse
}
Copy-Item -LiteralPath "$PSScriptRoot/../docs/unrep/changelog.md" -Destination "$Destination/CHANGELOG.md"
Copy-Item -LiteralPath "$source/UNREP/UNREP.Beta.dll" -Destination "$Destination/UNREP.dll"
Copy-Item -LiteralPath "$source/ControlsAndSettings/beta/Controls.dll" -Destination $Destination
Copy-Item -LiteralPath "$source/ControlsAndSettings/README.md" -Destination "$Destination/CONTROLS-README.md"
Copy-Item -LiteralPath $metadata -Destination "$Destination/_info.ini"
Copy-Item -LiteralPath $Thumbnail -Destination "$Destination/thumbnail.jpg"
"[GameVersions]`nUNREP.dll = sha256:$hash`nControls.dll = sha256:$hash" |
    Set-Content -LiteralPath "$Destination/keel.ini" -Encoding utf8NoBOM
