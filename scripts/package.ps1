param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+(-[0-9A-Za-z]+([.-][0-9A-Za-z]+)*)?$')]
    [string] $Version,
    [string] $Compiler
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$repo = Split-Path -Parent $PSScriptRoot
if (-not $Compiler) {
    $Compiler = (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
    if (-not $Compiler) {
        $Compiler = Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6/ISCC.exe'
    }
}
if (-not (Test-Path -LiteralPath $Compiler -PathType Leaf)) {
    throw 'Inno Setup 6.3 or later is required. Pass its ISCC.exe path with -Compiler.'
}

$output = Join-Path $repo "artifacts/release/$Version"
$publish = Join-Path $output 'publish'
if (Test-Path -LiteralPath $output) {
    throw "Output already exists. Move it before rebuilding: $output"
}
New-Item -ItemType Directory -Path $output | Out-Null

dotnet publish (Join-Path $repo 'src/DesktopCards/DesktopCards.csproj') -c Release -r win-x64 `
    --self-contained true -p:Version=$Version -p:DebugType=None -o $publish --nologo
Copy-Item -LiteralPath (Join-Path $repo 'LICENSE') -Destination $publish
Compress-Archive -Path (Join-Path $publish '*') -DestinationPath (Join-Path $output 'DesktopCards-portable.zip')

& $Compiler "/DAppVersion=$Version" "/DPublishDir=$publish" "/O$output" (Join-Path $repo 'installer/DesktopCards.iss')
Write-Output "Packages built in $output"
