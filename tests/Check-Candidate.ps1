# Exercise the compiled installer, not a second compilation of the launcher.
param([Parameter(Mandatory)][string]$Previous,
    [string]$Csc = "$PSScriptRoot/../tools-local/roslyn-4.12.0/csc.exe",
    [string]$Candidate,
    [ValidateSet('all','upgrade','setup','library','floor')][string]$Mode = 'all')
$ErrorActionPreference = 'Stop'
$old = (Resolve-Path -LiteralPath $Previous).Path
if (!$Candidate -and (Test-Path -LiteralPath "$PSScriptRoot/../local/IcebearLauncher.csproj")) {
    [xml]$project = Get-Content -LiteralPath "$PSScriptRoot/../local/IcebearLauncher.csproj" -Raw -Encoding utf8
    if ($project.Project.PropertyGroup[0].AssemblyName -notmatch '^IcebearSetup-(\d+\.\d+\.\d+)-x64$') {
        throw 'Check the project version or specify -Candidate.'
    }
    $Candidate = "$PSScriptRoot/../out/launcher-$($Matches[1])"
}
if (!$Candidate) { $Candidate = "$PSScriptRoot/../out/launcher-1.3.3" }
$folder = (Resolve-Path -LiteralPath $Candidate).Path
$compiler = (Resolve-Path -LiteralPath $Csc).Path
$update = Get-Content -LiteralPath "$folder/icebear-update.json" -Raw -Encoding utf8 | ConvertFrom-Json
$setup = Join-Path $folder $update.assets[0].name
$fx = "$env:windir/Microsoft.NET/Framework64/v4.0.30319"
$refs = @('System','System.Core','System.Xaml','WPF/PresentationCore','WPF/PresentationFramework',
          'WPF/WindowsBase') | ForEach-Object { "/reference:$fx/$_.dll" }
$tmp = New-Item -Type Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ("ib-" + [guid]::NewGuid().ToString('N')))
Push-Location "$PSScriptRoot/.."
try {
    $exe = Join-Path $tmp.FullName 'Probe.exe'
    & $compiler /nologo /noconfig /target:exe /platform:x64 /langversion:12 /out:$exe @refs 'tests/Candidate.cs'
    if ($LASTEXITCODE) { throw 'Probe compilation failed' }
    $info = (Resolve-Path 'out/UpdateInfo.json').Path
    $inputData = (Get-Content -LiteralPath $info -Raw -Encoding utf8 | ConvertFrom-Json).payload | ConvertFrom-Json
    if ($Mode -notin @('setup','upgrade') -and $inputData.launcher.tag_name -ne $update.tag_name) {
        # Before publication only: use the signed game inputs and proposed public launcher record.
        $inputData.launcher = $update
        $payload = $inputData | ConvertTo-Json -Compress -Depth 12
        $info = Join-Path $tmp.FullName 'preview.json'
        $utf = [Text.UTF8Encoding]::new($false)
        [IO.File]::WriteAllText($info, $payload, $utf)
        $sig = & powershell.exe -NoProfile -NonInteractive -File ./tools/Sign-Update.ps1 -InputFile $info
        if ($LASTEXITCODE) { throw 'Could not sign the preview' }
        $doc = @{payload=$payload;signature=$sig} | ConvertTo-Json -Compress
        [IO.File]::WriteAllText($info, $doc, $utf)
    }
    foreach ($case in 'upgrade','setup','library','floor') {
        if ($Mode -ne 'all' -and $case -ne $Mode) { continue }
        $inputPath = if ($case -eq 'upgrade') { $old } else { $info }
        & $exe $setup (Join-Path $tmp.FullName $case) $case $inputPath "out/preview-$case.png"
        if ($LASTEXITCODE) { throw "Candidate check failed: $case" }
    }
} finally {
    Pop-Location
    if ($tmp.Parent.FullName -eq [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\') -and
        $tmp.Name -match '^ib-[a-f0-9]{32}$') {
        Remove-Item -LiteralPath $tmp.FullName -Recurse -Force
    }
}
