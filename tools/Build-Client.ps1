# Windows x64, .NET Framework 4.8. Compile the same files/resources as the recovered WPF project.
param([string]$Csc = "$PSScriptRoot/../tools-local/roslyn-4.12.0/csc.exe")
$ErrorActionPreference = 'Stop'
$compiler = Get-Item -LiteralPath $Csc
if ($compiler.VersionInfo.ProductVersion -notlike '4.12.0-*') { throw 'Roslyn 4.12.0 required.' }
Push-Location "$PSScriptRoot/.."
try {
    [xml]$project = Get-Content local/IcebearLauncher.csproj -Raw -Encoding UTF8
    $name = $project.Project.PropertyGroup[0].AssemblyName
    if ($name -notmatch '^IcebearSetup-(\d+\.\d+\.\d+)-x64$') { throw 'Check the project version.' }
    $version = $Matches[1]
    $tag = "launcher-$version"
    $dir = "out/$tag"
    if (Test-Path -LiteralPath $dir) { throw "Keep existing candidate intact: $dir" }
    $fx = "$env:windir/Microsoft.NET/Framework64/v4.0.30319"
    $refs = @('System','System.Core','System.Xml','System.Web','System.Web.Extensions',
        'System.IO.Compression','System.IO.Compression.FileSystem','System.Xaml','Microsoft.CSharp',
        'System.Drawing','System.Windows.Forms','System.Data','WPF/PresentationCore','WPF/PresentationFramework',
        'WPF/WindowsBase') | ForEach-Object { "/reference:$fx/$_.dll" }
    $resources = $project.SelectNodes('//EmbeddedResource') | ForEach-Object {
        $path = (Resolve-Path -LiteralPath ("local/" + $_.Include)).Path
        "/resource:$path,$($_.LogicalName)"
    }
    $null = New-Item -ItemType Directory -Path $dir
    $exe = "$dir/$name.exe"
    $options = @('/nologo','/noconfig','/target:winexe','/platform:x64','/codepage:65001',
        '/optimize+','/deterministic','/langversion:12','/win32icon:local/app.ico',"/out:$exe")
    & $compiler.FullName @options @refs @resources 'local/Ice/*.cs' 'client/*.cs' 'local/Properties/AssemblyInfo.cs'
    if ($LASTEXITCODE) { throw 'Build failed.' }
    $file = Get-Item -LiteralPath $exe
    if ($file.VersionInfo.ProductVersion -ne $version -or $file.VersionInfo.ProductName -ne 'Icebear Launcher') {
        throw 'Installer is not eligible for automatic updates.'
    }
    $digest = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash.ToLowerInvariant()
    $update = [ordered]@{
        tag_name = $tag; draft = $false; prerelease = $false
        assets = @([ordered]@{
            name = $file.Name; state = 'uploaded'; size = $file.Length; digest = "sha256:$digest"
            browser_download_url = "https://github.com/IcebearHound/icebear-launcher/releases/download/$tag/$($file.Name)"
        })
    }
    $json = $update | ConvertTo-Json -Depth 5
    [IO.File]::WriteAllText((Join-Path $file.DirectoryName 'icebear-update.json'), $json, [Text.UTF8Encoding]::new($false))
    $json
} finally {
    Pop-Location
}
