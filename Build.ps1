[CmdletBinding()]
param()
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    dotnet restore Ritmo.csproj --locked-mode
    if ($LASTEXITCODE) { throw 'NuGet restore failed' }
    dotnet build Ritmo.csproj --no-restore --configuration Release
    if ($LASTEXITCODE) { throw 'Build failed' }
    $bin = Join-Path $PSScriptRoot 'bin\Release\net48'
    $target = Join-Path $PSScriptRoot 'dist\Ritmo'
    [void][IO.Directory]::CreateDirectory($target)
    $paths = @('Ritmo.exe','Ritmo.exe.config','WebView2Loader.dll','LibGit2Sharp.dll','LibGit2Sharp.dll.config',
        'Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','git2-5853918.dll')
    foreach($path in $paths) {
        Copy-Item -LiteralPath (Join-Path $bin $path) -Destination $target -Force
    }
    Copy-Item -LiteralPath '.\README.md' -Destination $target -Force
    [void][IO.Directory]::CreateDirectory("$target\licenses")
    Get-ChildItem -LiteralPath '.\licenses' -File | Copy-Item -Destination "$target\licenses" -Force
    [void][IO.Directory]::CreateDirectory("$target\docs")
    foreach ($image in 'ritmo-dark.png','randomize.png') {
        Copy-Item -LiteralPath ".\docs\$image" -Destination "$target\docs" -Force
    }
    $archiveFiles = $paths + @('README.md','licenses','docs')
    $unexpected = Get-ChildItem -LiteralPath $target -Force | Where-Object { $_.Name -notin $archiveFiles }
    if ($unexpected) { throw 'Unexpected files in dist/Ritmo. Inspect this folder before packaging.' }
    Compress-Archive -LiteralPath $target -DestinationPath '.\dist\Ritmo-Windows-x64.zip' -Force
}
finally { Pop-Location }
