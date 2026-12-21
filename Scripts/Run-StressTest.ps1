<#
.SYNOPSIS
    Roda o stress test de navegação (--stress-test) no executável já compilado e resume o resultado.

.DESCRIPTION
    Abre o jogo em janela (renderização real; não usa -nographics), espera o relatório JSON e
    imprime FPS médio, 1% low e percentis de frame time. Gere a build antes com Build-Windows.ps1.

    Códigos de saída: 0 aprovado · 10 executável ausente · 50 reprovado ou sem relatório · 1 erro inesperado.

.EXAMPLE
    .\Scripts\Run-StressTest.ps1
    .\Scripts\Run-StressTest.ps1 -Agents 300 -DurationSeconds 60 -MinFps 60
#>
[CmdletBinding()]
param(
    [string]$ExePath,
    [ValidateRange(1, 5000)][int]$Agents = 300,
    [ValidateRange(0, 120)][int]$WarmupSeconds = 5,
    [ValidateRange(5, 600)][int]$DurationSeconds = 30,
    [ValidateRange(0, 1000)][double]$MinFps = 0,
    [int]$Width = 1920,
    [int]$Height = 1080
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$RepoRoot = Split-Path -Parent $PSScriptRoot
if (-not $ExePath) { $ExePath = Join-Path $RepoRoot 'Build\Windows\FiscalTycoon.exe' }

try {
    if (-not (Test-Path $ExePath)) {
        Write-Host "Executável não encontrado: $ExePath. Rode Scripts\Build-Windows.ps1 antes." -ForegroundColor Red
        exit 10
    }

    $stamp = (Get-Date).ToUniversalTime().ToString('yyyyMMdd.HHmmss')
    $logDir = Join-Path $RepoRoot "Logs\stress-$stamp"
    New-Item -ItemType Directory -Force -Path $logDir | Out-Null
    $report = Join-Path $logDir 'stress-report.json'
    $playerLog = Join-Path $logDir 'player-stress.log'
    $screenshot = Join-Path $logDir 'stress-screenshot.png'

    $inv = [Globalization.CultureInfo]::InvariantCulture
    $playerArgs = @(
        '--stress-test', '--stress-report', "`"$report`"",
        '--stress-agents', $Agents, '--stress-warmup', $WarmupSeconds,
        '--stress-duration', $DurationSeconds, '--stress-min-fps', $MinFps.ToString($inv),
        '-screen-fullscreen', '0', '-screen-width', $Width, '-screen-height', $Height,
        '--stress-screenshot', "`"$screenshot`"",
        '-logFile', "`"$playerLog`""
    )

    Write-Host "==> Stress test: $Agents agentes, aquecimento $WarmupSeconds s, medição $DurationSeconds s ($Width x $Height)" -ForegroundColor Cyan
    . (Join-Path $PSScriptRoot 'SecondaryScreen.ps1')
    if (Get-SecondaryScreen) { $playerArgs = @('-monitor', '2') + $playerArgs }
    $proc = Start-Process -FilePath $ExePath -ArgumentList $playerArgs -PassThru
    $null = $proc.Handle  # sem isso, ExitCode volta vazio no PowerShell 5.1
    Move-ToSecondaryScreen $proc
    $timeoutMs = ($WarmupSeconds + $DurationSeconds + 120) * 1000
    if (-not $proc.WaitForExit($timeoutMs)) {
        try { $proc.Kill() } catch { }
        Write-Host "Stress test excedeu o tempo limite e foi encerrado. Log: $playerLog" -ForegroundColor Red
        exit 50
    }
    $proc.WaitForExit()

    if (-not (Test-Path $report)) {
        Write-Host "Sem relatório (código $($proc.ExitCode)). Log: $playerLog" -ForegroundColor Red
        exit 50
    }
    $r = Get-Content $report -Raw -Encoding UTF8 | ConvertFrom-Json

    Write-Host ''
    Write-Host ("  Resultado      : {0}" -f $(if ($r.passed) { 'APROVADO' } else { "REPROVADO - $($r.failure)" }))
    Write-Host ("  Agentes        : {0}/{1} · destinos alcançados {2} · nunca chegaram {3} · caminho inválido {4}" -f `
        $r.agentsSpawned, $r.agentsRequested, $r.destinationsReached, $r.agentsNeverArrived, $r.agentsWithInvalidPath)
    Write-Host ("  FPS médio      : {0:0.0}   1% low: {1:0.0}" -f $r.avgFps, $r.onePercentLowFps)
    Write-Host ("  Frame time     : mediana {0:0.00} ms · p95 {1:0.00} · p99 {2:0.00} · máx {3:0.00} ({4} frames)" -f `
        $r.medianFrameMs, $r.p95FrameMs, $r.p99FrameMs, $r.maxFrameMs, $r.framesMeasured)
    Write-Host ("  NavMesh        : gerado em {0:0} ms" -f $r.navMeshBuildMs)
    Write-Host ("  Hardware       : {0} ({1} núcleos) · {2} · {3} MB RAM · {4}" -f $r.cpu, $r.cpuCores, $r.gpu, $r.ramMb, $r.resolution)
    Write-Host ("  Relatório      : {0}" -f $report)
    if (Test-Path $screenshot) { Write-Host ("  Captura        : {0}" -f $screenshot) } else { Write-Warning 'Captura de tela não foi gerada.' }

    if ($r.passed -and $proc.ExitCode -eq 0) { exit 0 }
    exit 50
}
catch {
    Write-Host "ERRO INESPERADO: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
