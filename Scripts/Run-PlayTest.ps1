<#
.SYNOPSIS
  Roda o play test no executável já gerado, com a janela na tela secundária (se houver).
.EXAMPLE
  .\Scripts\Run-PlayTest.ps1
.NOTES
  Sai com 0 se o play test passou, 1 se falhou ou passou do tempo.
#>
[CmdletBinding()]
param(
    [string]$ExePath,
    [string]$OutputDir,
    [int]$TimeoutSeconds = 280
)

$ErrorActionPreference = 'Stop'
# $PSScriptRoot vem vazio nos valores padrão de param() no PowerShell 5.1.
if (-not $ExePath) { $ExePath = Join-Path $PSScriptRoot '..\Build\Windows\FiscalTycoon.exe' }
if (-not $OutputDir) { $OutputDir = Join-Path $PSScriptRoot ('..\Logs\playtest-' + (Get-Date -Format 'yyyyMMdd-HHmmss')) }
if (-not (Test-Path $ExePath)) { throw "Executável não encontrado: $ExePath. Rode Build-Windows.ps1 antes." }
$ExePath = (Resolve-Path $ExePath).Path
$OutputDir = (New-Item -ItemType Directory -Force $OutputDir).FullName
$report = Join-Path $OutputDir 'report.txt'
$log = Join-Path $OutputDir 'player.log'

. (Join-Path $PSScriptRoot 'SecondaryScreen.ps1')

$playerArgs = "-screen-fullscreen 0 -screen-width 1600 -screen-height 900 --play-test --play-report `"$report`" --play-screenshots `"$OutputDir`" -logFile `"$log`""
if (Get-SecondaryScreen) { $playerArgs = '-monitor 2 ' + $playerArgs }

$proc = Start-Process -FilePath $ExePath -ArgumentList $playerArgs -PassThru
$null = $proc.Handle # mantém o identificador para ler o código de saída depois

Move-ToSecondaryScreen $proc

if (-not $proc.WaitForExit($TimeoutSeconds * 1000)) {
    Stop-Process -Id $proc.Id
    Write-Host "Play test passou de $TimeoutSeconds s e foi encerrado."
    exit 1
}
if (Test-Path $report) { Get-Content $report -Encoding UTF8 }
Write-Host "Saída: $OutputDir"
if ($proc.ExitCode -ne 0) { exit 1 }
exit 0
