#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Inspect','Package')][string]$Mode,
    [Parameter(Mandatory)][string]$Executable,
    [string]$Tag = '',
    [string]$Destination
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$exe = Get-Item -LiteralPath $Executable
if ($exe.PSIsContainer -or $exe.Name -cne 'TrayVista.exe' -or $exe.LinkType) {
    throw 'Expected a regular TrayVista.exe file.'
}
$info = $exe.VersionInfo
if ($info.ProductName -cne '托盘常显' -or $info.OriginalFilename -cne 'TrayVista.exe' -or
    $info.FileVersion -cne $info.ProductVersion -or
    $info.ProductVersion -cnotmatch '^((?:0|[1-9]\d*)\.(?:0|[1-9]\d*)\.(?:0|[1-9]\d*))\.0$') {
    throw 'Unexpected product name, file name or version metadata.'
}
$version = $Matches[1]
if ($Tag -and $Tag -cne "v$version") { throw 'The tag must match the three-part product version.' }
$signature = Get-AuthenticodeSignature -LiteralPath $exe.FullName
if ($Mode -eq 'Inspect') {
    if ($signature.Status -ne 'NotSigned') { throw 'The signing input must be unsigned.' }
    Write-Output $version
    return
}

# Do not make any output until all signature and metadata checks pass.
if ($signature.Status -ne 'Valid' -or $signature.SignatureType -ne 'Authenticode' -or
    $null -eq $signature.SignerCertificate -or $null -eq $signature.TimeStamperCertificate) {
    throw 'Expected a valid, timestamped Authenticode signature.'
}
$signer = $signature.SignerCertificate
if ($signer.GetNameInfo([System.Security.Cryptography.X509Certificates.X509NameType]::SimpleName, $false) -cne 'SignPath Foundation') {
    throw 'The signer is not SignPath Foundation.'
}
$eku = $signer.Extensions | Where-Object { $_.Oid.Value -eq '2.5.29.37' }
if (!$eku -or '1.3.6.1.5.5.7.3.3' -notin $eku.EnhancedKeyUsages.Value) {
    throw 'Code-signing usage is missing.'
}
if (!$Tag -or !$Destination -or $Tag -ceq 'v1.2.0') { throw 'A new release tag and destination are required.' }
if (Test-Path -LiteralPath $Destination) { throw 'Use a fresh output directory.' }
$root = Split-Path -Parent $PSScriptRoot
$out = New-Item -ItemType Directory -Path $Destination -ErrorAction Stop
$name = "TrayVista-$version-win-x64.zip"
$zip = Join-Path $out.FullName $name
$files = @($exe.FullName, (Join-Path $root 'docs/START-HERE.txt'), (Join-Path $root 'LICENSE'))
Compress-Archive -LiteralPath $files -DestinationPath $zip -CompressionLevel Optimal
$archive = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    if ($archive.Entries.Count -ne 3) { throw 'Unexpected package contents.' }
    foreach ($file in $files) {
        $stream = $archive.GetEntry([IO.Path]::GetFileName($file)).Open()
        try {
            if ((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $file).Hash) {
                throw 'Release ZIP verification failed.'
            }
        } finally { $stream.Dispose() }
    }
} finally { $archive.Dispose() }
$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash.ToLowerInvariant()
"$hash  $name" | Set-Content -LiteralPath (Join-Path $out.FullName 'SHA256SUMS.txt') -Encoding ascii
Write-Output "Verified $name ($hash)"
