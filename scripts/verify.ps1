$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$repoPrefix = $repo + [IO.Path]::DirectorySeparatorChar
$docs = @(Get-ChildItem -LiteralPath $repo -File -Filter '*.md')
$docs += @(Get-ChildItem -LiteralPath (Join-Path $repo 'docs') -File -Filter '*.md' -Recurse)

foreach ($doc in $docs) {
    $contents = Get-Content -LiteralPath $doc.FullName -Raw -Encoding UTF8
    foreach ($match in [regex]::Matches($contents, '\]\((?<target>[^)\s]+)\)')) {
        $target = $match.Groups['target'].Value
        if ($target -match '^(?:[a-z][a-z0-9+.-]*:|#|//)') {
            continue
        }
        $relative = [Uri]::UnescapeDataString(($target -split '#', 2)[0])
        $path = [IO.Path]::GetFullPath((Join-Path $doc.DirectoryName $relative))
        if (($path -ne $repo -and -not $path.StartsWith($repoPrefix, [StringComparison]::OrdinalIgnoreCase)) -or
            -not (Test-Path -LiteralPath $path)) {
            throw "Invalid local link in $($doc.FullName): $target"
        }
    }
}
$zh = Get-Content -LiteralPath (Join-Path $repo 'README.md') -Raw -Encoding UTF8
$en = Get-Content -LiteralPath (Join-Path $repo 'README.en.md') -Raw -Encoding UTF8
if (-not $zh.Contains('](README.en.md)') -or -not $en.Contains('](README.md)')) {
    throw 'The Chinese and English READMEs must link to each other.'
}
Write-Output "Verified links in $($docs.Count) Markdown files."

dotnet build (Join-Path $repo 'src/DesktopCards/DesktopCards.csproj') -c Release --nologo
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}
