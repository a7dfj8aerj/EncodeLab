param([switch]$MetricsOnly)
$ErrorActionPreference = 'Stop'
$root = Join-Path $env:RUNNER_TEMP 'hdr-compare'
New-Item -ItemType Directory -Path $root | Out-Null
function Expand-CheckedArchive([string] $Name, [string] $Url, [string] $Digest) {
    $archive = Join-Path $root "$Name.zip"
    Invoke-WebRequest -Uri $Url -OutFile $archive
    if ((Get-FileHash $archive -Algorithm SHA256).Hash -ne $Digest) { throw "Digest mismatch for $Name" }
    Expand-Archive $archive (Join-Path $root $Name)
}
Expand-CheckedArchive FFmpeg 'https://github.com/GyanD/codexffmpeg/releases/download/9.1/ffmpeg-9.1-essentials_build.zip' 'b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd'
$bin = Join-Path $root 'FFmpeg/ffmpeg-9.1-essentials_build/bin'
if ($MetricsOnly) {
    dotnet build Tests -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Metric test build failed' }
    Copy-Item dist/encodelab-ssim2.exe Tests/bin/Release/net10.0/
    dotnet Tests/bin/Release/net10.0/Tests.dll "$bin/ffmpeg.exe" "$bin/ffprobe.exe" --ssim2
    if ($LASTEXITCODE -ne 0) { throw 'Metric tests failed' }
    return
}
Expand-CheckedArchive Viewer 'https://github.com/pixop/video-compare/releases/download/20261123/video-compare-20261123-win10-x86_64.zip' '7f8e1127a579696b569487484b47ce771a70fe183483b90d40aa5b2bd7b214f6'
dotnet run --project Tests -c Release -- "$bin/ffmpeg.exe" "$bin/ffprobe.exe" --compare-fixture $root
if ($LASTEXITCODE -ne 0) { throw 'HDR fixture failed' }
$viewer = Start-Process "$root/Viewer/video-compare.exe" -ArgumentList 'reference.mkv','sample.mkv' -WorkingDirectory $root -PassThru -RedirectStandardError "$root/viewer.log"
try {
    for ($i=0; $i -lt 40; $i++) {
        Start-Sleep -Milliseconds 500
        $viewer.Refresh()
        if ($viewer.HasExited) { Get-Content "$root/viewer.log"; throw 'Viewer exited early' }
        if ($viewer.MainWindowHandle -ne 0 -and $viewer.Responding) { break }
    }
    Start-Sleep -Seconds 3
    $viewer.Refresh()
    if ($viewer.HasExited -or !$viewer.Responding -or $viewer.MainWindowHandle -eq 0) { throw 'No responsive viewer window' }
    Write-Host 'Video Compare opened PQ sample and FFV1 reference'
} finally {
    if (!$viewer.HasExited) { $viewer.Kill() }
    Get-Content "$root/viewer.log"
}
