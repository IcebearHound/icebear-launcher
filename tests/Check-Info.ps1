param(
    [Parameter(Mandatory)][string]$Csc,
    [ValidateSet('local','cloud','package')][string]$Mode = 'local'
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/..").Path
$compiler = (Resolve-Path -LiteralPath $Csc).Path
$fx = "$env:windir/Microsoft.NET/Framework64/v4.0.30319"
$refs = @('System','System.Core','System.Xml','System.Web','System.Web.Extensions',
    'System.IO.Compression','System.IO.Compression.FileSystem','System.Xaml','Microsoft.CSharp',
    'System.Drawing','System.Windows.Forms','System.Data','WPF/PresentationCore','WPF/PresentationFramework',
    'WPF/WindowsBase') | ForEach-Object { "/reference:$fx/$_.dll" }
$tmp = New-Item -Type Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ("icebear-info-" + [guid]::NewGuid().ToString('N')))
Push-Location $root
try {
    $exe = Join-Path $tmp.FullName 'Check.exe'
    $resources = @('/resource:client/publisher.xml,publisher.xml', '/resource:GamePublish.txt,GamePublish.txt',
                   '/resource:local/ferry.json,ferry.json',
                   '/resource:local/floor.json,floor.json')
    & $compiler /nologo /noconfig /target:exe /main:Ice.InfoChecks /platform:x64 /langversion:12 /out:$exe @refs @resources `
        'local/Ice/*.cs' 'client/*.cs' 'local/Properties/AssemblyInfo.cs' 'tests/InfoChecks.cs'
    if ($LASTEXITCODE) { throw 'Compilation failed' }
    & $exe 'out/UpdateInfo.json' $tmp.FullName $Mode
    if ($LASTEXITCODE) { throw "Check failed: $Mode" }
} finally {
    Pop-Location
    if ($tmp.Parent.FullName -eq [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\') -and
        $tmp.Name -match '^icebear-info-[a-f0-9]{32}$') {
        Remove-Item -LiteralPath $tmp.FullName -Recurse -Force
    }
}
