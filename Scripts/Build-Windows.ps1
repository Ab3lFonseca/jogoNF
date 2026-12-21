<#
.SYNOPSIS
    Gera a build Windows 64 bits do jogo, valida os arquivos, roda o smoke test do
    executável e, opcionalmente, gera o instalador Inno Setup.

.DESCRIPTION
    Etapas, todas com log e código de saída próprio:
      1. Versão e ID de build (VERSION + hash do git + data UTC)
      2. Verificação de pré-requisitos (projeto Unity, Editor, módulo Windows, .NET, Inno Setup)
      3. Testes do núcleo (.NET)
      4. Build Unity em batchmode (Game.Editor.Build.BuildPipelineCli.BuildWindows)
      5. Validação dos arquivos gerados + manifesto com SHA-256
      6. Smoke test do executável fora do editor (--smoke-test)
      7. Instalador (-Installer)

    Códigos de saída: 0 ok · 10 pré-requisito · 20 testes · 30 build Unity ·
    40 validação · 50 smoke test · 60 instalador · 1 erro inesperado.

.EXAMPLE
    .\Scripts\Build-Windows.ps1
.EXAMPLE
    .\Scripts\Build-Windows.ps1 -Configuration Development -SkipSmokeTest
.EXAMPLE
    .\Scripts\Build-Windows.ps1 -Installer -UnityPath 'F:\Unity\6000.3.0f1\Editor\Unity.exe'
#>
[CmdletBinding()]
param(
    [ValidateSet('Release', 'Development')]
    [string]$Configuration = 'Release',
    [string]$UnityPath,
    [switch]$SkipTests,
    [switch]$SkipSmokeTest,
    [switch]$Installer,
    [int]$SmokeTestTimeoutSeconds = 180
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Nome provisório do executável; muda junto com o título do jogo (e com BuildPipelineCli.ExecutableName).
$ExecutableName = 'FiscalTycoon'

$Root        = Split-Path -Parent $PSScriptRoot
$ProjectPath = Join-Path $Root 'Source\Game'
$DotNetSln   = Join-Path $Root 'Source\DotNet\Game.sln'
$OutputDir   = Join-Path $Root 'Build\Windows'
$IssFile     = Join-Path $Root 'Installer\setup.iss'
$InstallerOut = Join-Path $Root 'Installer\Output'

class BuildFailure : System.Exception {
    [int]$Code
    BuildFailure([int]$code, [string]$message) : base($message) { $this.Code = $code }
}

function Write-Step([string]$Message) {
    Write-Host ''
    Write-Host ("==> [{0}] {1}" -f (Get-Date -Format 'HH:mm:ss'), $Message) -ForegroundColor Cyan
}

function Fail([int]$Code, [string]$Message) { throw [BuildFailure]::new($Code, $Message) }

function Get-BuildIdentity {
    $versionFile = Join-Path $Root 'VERSION'
    if (-not (Test-Path $versionFile)) { Fail 10 "Arquivo VERSION não encontrado em $Root." }
    $version = (Get-Content $versionFile -Raw).Trim()
    if ($version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') { Fail 10 "VERSION inválido: '$version' (esperado SemVer, ex.: 0.1.0)." }

    $sha = 'nogit'
    $dirty = $false
    $git = Get-Command git -ErrorAction SilentlyContinue
    if ($git) {
        # No PowerShell 5.1, stderr de comando nativo vira exceção com ErrorActionPreference=Stop
        # (ex.: repositório sem commits). Aqui a ausência de commit é um caso válido.
        $previous = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try {
            $head = & git -C $Root rev-parse --short=8 HEAD 2>$null
            if ($LASTEXITCODE -eq 0 -and $head) { $sha = "$head".Trim() }
            $status = & git -C $Root status --porcelain 2>$null
            $dirty = [bool]$status
        }
        finally { $ErrorActionPreference = $previous }
    }

    $stamp = (Get-Date).ToUniversalTime().ToString('yyyyMMdd.HHmmss')
    $suffix = if ($dirty) { '.dirty' } else { '' }
    [pscustomobject]@{
        Version = $version
        Commit  = $sha
        Dirty   = $dirty
        BuildId = "$version+$sha.$stamp$suffix"
        Stamp   = $stamp
    }
}

function Get-UnityEditorVersion {
    $file = Join-Path $ProjectPath 'ProjectSettings\ProjectVersion.txt'
    if (-not (Test-Path $file)) {
        Fail 10 "Projeto Unity não inicializado: $file não existe. Abra Source\Game no Unity Hub (Add project from disk) uma vez."
    }
    $line = Select-String -Path $file -Pattern '^m_EditorVersion:\s*(\S+)' | Select-Object -First 1
    if (-not $line) { Fail 10 "Não foi possível ler m_EditorVersion em $file." }
    $line.Matches[0].Groups[1].Value
}

function Resolve-UnityExecutable([string]$EditorVersion) {
    $candidates = New-Object System.Collections.Generic.List[string]
    if ($UnityPath) { $candidates.Add($UnityPath) }
    if ($env:UNITY_EDITOR) { $candidates.Add($env:UNITY_EDITOR) }
    $candidates.Add((Join-Path $env:ProgramFiles "Unity\Hub\Editor\$EditorVersion\Editor\Unity.exe"))

    # Pasta de instalação secundária configurada no Unity Hub (ex.: editores no F:).
    $secondary = Join-Path $env:APPDATA 'UnityHub\secondaryInstallPath.json'
    if (Test-Path $secondary) {
        try {
            $dir = (Get-Content $secondary -Raw | ConvertFrom-Json)
            if ($dir) { $candidates.Add((Join-Path $dir "$EditorVersion\Editor\Unity.exe")) }
        } catch { Write-Warning "Não foi possível ler $secondary : $_" }
    }

    foreach ($c in $candidates) {
        if ($c -and (Test-Path $c)) { return (Resolve-Path $c).Path }
    }
    Fail 10 ("Unity $EditorVersion não encontrada. Procurado em:`n  " + ($candidates -join "`n  ") +
             "`nInstale essa versão pelo Unity Hub ou informe -UnityPath.")
}

function Assert-WindowsModule([string]$UnityExe) {
    $engines = Join-Path (Split-Path $UnityExe -Parent) 'Data\PlaybackEngines\windowsstandalonesupport'
    if (-not (Test-Path $engines)) {
        Fail 10 "Módulo 'Windows Build Support' não encontrado em $engines. Adicione-o pelo Unity Hub."
    }
    if ($Configuration -eq 'Release') {
        $il2cpp = Get-ChildItem (Join-Path $engines 'Variations') -Directory -ErrorAction SilentlyContinue |
                  Where-Object { $_.Name -match 'il2cpp' }
        if (-not $il2cpp) {
            Fail 10 "Módulo 'Windows Build Support (IL2CPP)' não encontrado. Adicione-o pelo Unity Hub, ou use -Configuration Development (Mono)."
        }
    }
}

function Resolve-DotNet {
    # PATH pode estar desatualizado na sessão (SDK instalado depois de abrir o terminal).
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    foreach ($candidate in @((Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'), (Join-Path $env:USERPROFILE '.dotnet\dotnet.exe'))) {
        if (Test-Path $candidate) { return $candidate }
    }
    return $null
}

function Invoke-CoreTests([string]$LogDir) {
$dotnet = Resolve-DotNet
    if (-not $dotnet) { Fail 10 '.NET SDK não encontrado (necessário para os testes do núcleo).' }
    $log = Join-Path $LogDir 'core-tests.log'
    & $dotnet test $DotNetSln --nologo --configuration Release *>&1 | Tee-Object -FilePath $log | Out-Host
    if ($LASTEXITCODE -ne 0) { Fail 20 "Testes do núcleo falharam. Log: $log" }
}

function Invoke-UnityBuild([string]$UnityExe, $Identity, [string]$LogDir) {
    $log = Join-Path $LogDir 'unity-build.log'
    if (Test-Path $OutputDir) { Remove-Item $OutputDir -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

    $unityArgs = @(
        '-batchmode', '-quit', '-nographics',
        '-projectPath', "`"$ProjectPath`"",
        '-buildTarget', 'Win64',
        '-executeMethod', 'Game.Editor.Build.BuildPipelineCli.BuildWindows',
        '-logFile', "`"$log`"",
        '-gameVersion', $Identity.Version,
        '-buildId', "`"$($Identity.BuildId)`"",
        '-commit', $Identity.Commit,
        '-outputPath', "`"$OutputDir`"",
        '-configuration', $Configuration
    )
    # Unity.exe é aplicação GUI: só Start-Process -Wait garante espera e código de saída.
    $proc = Start-Process -FilePath $UnityExe -ArgumentList $unityArgs -Wait -PassThru -NoNewWindow
    if ($proc.ExitCode -ne 0) {
        $tail = if (Test-Path $log) { (Get-Content $log -Tail 40) -join "`n" } else { '(log não gerado)' }
        Fail 30 "Build Unity falhou (código $($proc.ExitCode)). Log: $log`n--- últimas linhas ---`n$tail"
    }
}

function Test-BuildOutput($Identity, [string]$LogDir) {
    $exe = Join-Path $OutputDir "$ExecutableName.exe"
    $data = Join-Path $OutputDir "${ExecutableName}_Data"
    $required = @($exe, $data, (Join-Path $OutputDir 'UnityPlayer.dll'), (Join-Path $data 'StreamingAssets\build_info.json'))
    $missing = $required | Where-Object { -not (Test-Path $_) }
    if ($missing) { Fail 40 ("Arquivos obrigatórios ausentes na build:`n  " + ($missing -join "`n  ")) }

    $runtimeOk = (Test-Path (Join-Path $OutputDir 'GameAssembly.dll')) -or (Test-Path (Join-Path $OutputDir 'MonoBleedingEdge'))
    if (-not $runtimeOk) { Fail 40 'Runtime ausente: nem GameAssembly.dll (IL2CPP) nem MonoBleedingEdge (Mono).' }

    $info = Get-Content (Join-Path $data 'StreamingAssets\build_info.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($info.buildId -ne $Identity.BuildId) { Fail 40 "build_info.json tem buildId '$($info.buildId)', esperado '$($Identity.BuildId)'." }

    # Pastas de diagnóstico que a Unity gera e que NÃO devem ir para o jogador.
    $symbolsDir = Join-Path $LogDir 'symbols'
    # Créditos e licenças de terceiros acompanham o jogo: a OFL da fonte Inter exige.
    $licensesDir = Join-Path $OutputDir 'Licenses'
    New-Item -ItemType Directory -Force -Path $licensesDir | Out-Null
    Copy-Item (Join-Path $Root 'CREDITS.md') $licensesDir -Force
    Copy-Item (Join-Path $Root 'Source\Game\Assets\ThirdParty\Inter\License.txt') (Join-Path $licensesDir 'Inter-OFL.txt') -Force

    Get-ChildItem $OutputDir -Directory | Where-Object { $_.Name -match '_DoNotShip$|_ButDontShipItWithYourGame$' } | ForEach-Object {
        New-Item -ItemType Directory -Force -Path $symbolsDir | Out-Null
        Move-Item $_.FullName (Join-Path $symbolsDir $_.Name) -Force
        Write-Host "  Movido para fora da build (não distribuir): $($_.Name)"
    }

    $files = Get-ChildItem $OutputDir -Recurse -File
    $manifest = [pscustomobject]@{
        buildId       = $Identity.BuildId
        version       = $Identity.Version
        commit        = $Identity.Commit
        configuration = $Configuration
        generatedUtc  = (Get-Date).ToUniversalTime().ToString('o')
        totalBytes    = ($files | Measure-Object Length -Sum).Sum
        files         = @($files | ForEach-Object {
            [pscustomobject]@{
                path   = $_.FullName.Substring($OutputDir.Length + 1)
                bytes  = $_.Length
                sha256 = (Get-FileHash $_.FullName -Algorithm SHA256).Hash
            }
        })
    }
    $manifest | ConvertTo-Json -Depth 4 | Set-Content -Path (Join-Path $LogDir 'build-manifest.json') -Encoding UTF8
    $manifest
}

function Invoke-SmokeTest([string]$LogDir) {
    $exe = Join-Path $OutputDir "$ExecutableName.exe"
    $report = Join-Path $LogDir 'smoke-report.json'
    $playerLog = Join-Path $LogDir 'player-smoke.log'
    $playerArgs = @('-batchmode', '-nographics', '--smoke-test', '--smoke-report', "`"$report`"", '-logFile', "`"$playerLog`"")

    $stdout = Join-Path $LogDir 'player-smoke-stdout.log'
    $stderr = Join-Path $LogDir 'player-smoke-stderr.log'
    $proc = Start-Process -FilePath $exe -ArgumentList $playerArgs -PassThru -NoNewWindow `
        -RedirectStandardOutput $stdout -RedirectStandardError $stderr
    # Sem ler Handle logo após o início, Process.ExitCode volta vazio no PowerShell 5.1.
    $null = $proc.Handle
    if (-not $proc.WaitForExit($SmokeTestTimeoutSeconds * 1000)) {
        try { $proc.Kill() } catch { }
        Fail 50 "Smoke test excedeu $SmokeTestTimeoutSeconds s e foi encerrado. Log do jogo: $playerLog"
    }
    $proc.WaitForExit()  # garante a coleta do código de saída
    if ($proc.ExitCode -ne 0) { Fail 50 "Smoke test terminou com código $($proc.ExitCode). Relatório: $report · Log: $playerLog" }
    if (-not (Test-Path $report)) { Fail 50 "Smoke test não gerou relatório em $report." }

    $result = Get-Content $report -Raw -Encoding UTF8 | ConvertFrom-Json
    if (-not $result.passed) { Fail 50 "Smoke test reprovado: $($result.failure). Relatório: $report" }

    $errors = @()
    if (Test-Path $playerLog) {
        $errors = @(Select-String -Path $playerLog -Pattern 'Exception|\[Error\]|NullReference|Missing' -SimpleMatch:$false)
    }
    if ($errors.Count -gt 0) {
        Write-Warning ("Smoke test passou, mas o log do jogo tem {0} linha(s) suspeita(s). Revise: {1}" -f $errors.Count, $playerLog)
    }
    $result
}

function Resolve-Iscc {
    $candidates = @(
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
    )
    $cmd = Get-Command iscc -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    foreach ($c in $candidates) { if (Test-Path $c) { return $c } }
    Fail 10 'Inno Setup 6 (ISCC.exe) não encontrado. Instale com: winget install --id JRSoftware.InnoSetup --exact'
}

function Invoke-Installer($Identity, [string]$LogDir) {
    $iscc = Resolve-Iscc
    $log = Join-Path $LogDir 'installer.log'
    New-Item -ItemType Directory -Force -Path $InstallerOut | Out-Null
    $numericVersion = ($Identity.Version -split '-')[0]
    & $iscc "/DAppVersion=$numericVersion" "/DBuildId=$($Identity.BuildId)" "/DSourceDir=$OutputDir" "/DOutputDir=$InstallerOut" "/DExeName=$ExecutableName" $IssFile *>&1 |
        Tee-Object -FilePath $log | Out-Host
    if ($LASTEXITCODE -ne 0) { Fail 60 "Inno Setup falhou (código $LASTEXITCODE). Log: $log" }
    $setup = Get-ChildItem $InstallerOut -Filter "*$numericVersion*.exe" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $setup) { Fail 60 "Instalador não encontrado em $InstallerOut." }
    $setup
}

# ------------------------------------------------------------------ main
$identity = $null
$logDir = $null
$transcribing = $false
try {
    $identity = Get-BuildIdentity
    $logDir = Join-Path $Root ("Logs\build-{0}" -f $identity.Stamp)
    New-Item -ItemType Directory -Force -Path $logDir | Out-Null
    Start-Transcript -Path (Join-Path $logDir 'build-script.log') | Out-Null
    $transcribing = $true

    Write-Step "Build $($identity.BuildId) · $Configuration"
    if ($identity.Dirty) { Write-Warning 'Há alterações não commitadas: a build não corresponde exatamente a um commit.' }

    Write-Step 'Verificando pré-requisitos'
    $editorVersion = Get-UnityEditorVersion
    $unity = Resolve-UnityExecutable $editorVersion
    Assert-WindowsModule $unity
    Write-Host "  Unity $editorVersion : $unity"
    if ($Installer) { Write-Host "  Inno Setup: $(Resolve-Iscc)" }

    if (-not $SkipTests) { Write-Step 'Testes do núcleo (.NET)'; Invoke-CoreTests $logDir }
    else { Write-Warning 'Testes do núcleo PULADOS (-SkipTests).' }

    Write-Step 'Build Unity (Win64)'
    Invoke-UnityBuild $unity $identity $logDir

    Write-Step 'Validando arquivos gerados'
    $manifest = Test-BuildOutput $identity $logDir

    $smoke = $null
    if (-not $SkipSmokeTest) { Write-Step 'Smoke test do executável'; $smoke = Invoke-SmokeTest $logDir }
    else { Write-Warning 'Smoke test PULADO (-SkipSmokeTest): o executável NÃO foi testado.' }

    $setup = $null
    if ($Installer) { Write-Step 'Gerando instalador (Inno Setup)'; $setup = Invoke-Installer $identity $logDir }

    Write-Step 'Resumo'
    Write-Host ("  Versão       : {0}" -f $identity.Version)
    Write-Host ("  Build ID     : {0}" -f $identity.BuildId)
    Write-Host ("  Saída        : {0}" -f $OutputDir)
    Write-Host ("  Tamanho      : {0:N1} MB ({1} arquivos)" -f ($manifest.totalBytes / 1MB), $manifest.files.Count)
    Write-Host ("  Smoke test   : {0}" -f $(if ($smoke) { 'APROVADO' } else { 'não executado' }))
    if ($setup) { Write-Host ("  Instalador   : {0} ({1:N1} MB)" -f $setup.FullName, ($setup.Length / 1MB)) }
    Write-Host ("  Logs         : {0}" -f $logDir)
    exit 0
}
catch [BuildFailure] {
    Write-Host ''
    Write-Host "FALHA (código $($_.Exception.Code)): $($_.Exception.Message)" -ForegroundColor Red
    if ($logDir) { Write-Host "Logs: $logDir" }
    exit $_.Exception.Code
}
catch {
    Write-Host ''
    Write-Host "ERRO INESPERADO: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host $_.ScriptStackTrace
    exit 1
}
finally {
    if ($transcribing) { Stop-Transcript | Out-Null }
}
