$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
$old = $env:NUGET_PACKAGES, $env:DOTNET_CLI_HOME, $env:APPDATA
try {
    $tools = Join-Path $PSScriptRoot '.kilnparty-tools'
    $env:NUGET_PACKAGES = "$tools\packages"
    $env:DOTNET_CLI_HOME = "$tools\cli"
    $env:APPDATA = "$tools\appdata"
    $stage = Join-Path $PSScriptRoot "obj\validation\$([guid]::NewGuid())"
    dotnet build -c Release -t:KilnPack "-p:KilnPackageOutputPath=$stage" "-p:OutputPath=$stage\mod" -p:NuGetAudit=false
    if ($LASTEXITCODE) { throw 'Build or pack failed' }
    $version = ([xml](Get-Content KilnParty.csproj -Raw)).Project.PropertyGroup.Version
    $package = "$stage\kiln-party-$version.kiln"
    $manifest = Get-Content "$stage\mod\kiln.mod.json" -Raw | ConvertFrom-Json
    if ($manifest.version -ne $version -or $manifest.apiVersion -ne '0.2.66' -or
        $manifest.side -ne 'both' -or $manifest.clients -ne 'mod' -or $manifest.id -ne 'kiln-party') { throw 'Unexpected manifest' }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::OpenRead($package)
    try {
        foreach ($file in 'KilnParty.dll','kiln.mod.json','mod-icon.png','assets/party-art/avatar-catalog.json') {
            if (!$zip.GetEntry($file)) { throw "Missing $file" }
        }
        if ($zip.Entries.FullName -match '(^|/)(\.kilnparty-tools|CustomAvatars|bin|obj|Outputs)/|\.cs$|^Kiln\..*dll$') { throw 'Unexpected package files' }
    } finally { $zip.Dispose() }
    dotnet run --project "$tools\checks" -c Release "-p:PartyOutput=$stage\mod" -- "$stage\mod" $package
    if ($LASTEXITCODE) { throw 'Offline checks failed' }
    Write-Output $package
} finally {
    $env:NUGET_PACKAGES, $env:DOTNET_CLI_HOME, $env:APPDATA = $old
    Pop-Location
}
