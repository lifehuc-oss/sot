param(
    [Parameter(Mandatory=$true)][string]$ExePath,
    [Parameter(Mandatory=$true)][string]$Tag,
    [int]$Runs = 3,
    [string]$OutDir = "G:\UnityProjects\MOIP_Coursework\BenchResults",
    [int]$Width = 1920,
    [int]$Height = 1080,
    [int]$Warmup = 60,
    [int]$Frames = 600
)

if (-not (Test-Path -LiteralPath $ExePath)) {
    Write-Error "Executable not found: $ExePath"
    exit 1
}

New-Item -ItemType Directory -Path $OutDir -Force | Out-Null

Write-Host "=== Running $Runs benchmark runs for tag '$Tag' ($Width x $Height) ==="
for ($i = 1; $i -le $Runs; $i++) {
    Write-Host "[Run $i/$Runs] Launching $ExePath ..."
    $argsList = @(
        "--bench",
        "--run=$i",
        "--tag=$Tag",
        "--out=$OutDir",
        "--width=$Width",
        "--height=$Height",
        "--warmup=$Warmup",
        "--frames=$Frames"
    )
    $proc = Start-Process -FilePath $ExePath -ArgumentList $argsList -PassThru -Wait
    Write-Host "[Run $i/$Runs] Finished with exit code $($proc.ExitCode)."
    if ($i -lt $Runs) {
        Start-Sleep -Seconds 3
    }
}

Write-Host "=== Done. Results saved to $OutDir ==="
