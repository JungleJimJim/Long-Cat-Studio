param([Parameter(Mandatory=$true)][string]$Root)
$ErrorActionPreference='Stop'
function Get-LongCatDigest([string]$Path) {
    $stream=[IO.File]::OpenRead($Path)
    $sha=[Security.Cryptography.SHA256CryptoServiceProvider]::new()
    try { return [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') }
    finally { $stream.Dispose(); $sha.Dispose() }
}
$Root=[IO.Path]::GetFullPath($Root)
$files=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'files.json') -Raw | ConvertFrom-Json
$engine=Join-Path $Root 'ComfyUI_windows_portable'
$cache=Join-Path $Root 'downloads'
[IO.Directory]::CreateDirectory($cache) | Out-Null
function Get-VerifiedFile($entry,$dest) {
    $label=[IO.Path]::GetFileName($dest)
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest)) | Out-Null
    if(Test-Path -LiteralPath $dest){
        Write-Output "Checking $label"
        if((Get-LongCatDigest $dest) -eq $entry.hash){return}
        throw "Unexpected file at $dest. Move it aside and retry."
    }
    $part=$dest+'.part'
    for($i=0;$i -lt 6;$i++){
        if((Test-Path -LiteralPath $part) -and (Get-Item -LiteralPath $part).Length -eq $entry.size){break}
        Write-Output "Downloading $label"
        & "$env:SystemRoot\System32\curl.exe" -fsSL --proto '=https' --connect-timeout 35 --speed-time 90 --speed-limit 1024 -C - -o $part $entry.url
        if($LASTEXITCODE -eq 0){break}
        if($LASTEXITCODE -eq 33 -and (Test-Path -LiteralPath $part)){ Remove-Item -LiteralPath $part }
        Start-Sleep -Seconds 4
    }
    if(!(Test-Path -LiteralPath $part) -or (Get-Item -LiteralPath $part).Length -ne $entry.size){throw "Incomplete download of $label. Check your connection and retry to resume."}
    Write-Output "Verifying $label"
    if((Get-LongCatDigest $part) -ne $entry.hash){Remove-Item -LiteralPath $part; throw "SHA-256 mismatch for $label. Retry to download it again."}
    [IO.File]::Move($part,$dest)
}
$archive=Join-Path $cache $files[0].name
if(!(Test-Path -LiteralPath "$Root\engine-v049.ok")){
    Get-VerifiedFile $files[0] $archive
    Write-Output 'Unpacking NVIDIA runtime'
    & "$env:SystemRoot\System32\tar.exe" -xf $archive -C $Root
    if($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath "$engine\python_embeded\python.exe")){throw 'Runtime extraction failed. Try a short path on an NTFS disk.'}
    [IO.File]::WriteAllText("$Root\engine-v049.ok",'0.49.0')
    Remove-Item -LiteralPath $archive
}
foreach($entry in $files[1..6]){
    Get-VerifiedFile $entry (Join-Path "$engine\ComfyUI\models" $entry.name)
}
Write-Output 'All six models verified'
