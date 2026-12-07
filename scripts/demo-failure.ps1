<#
.SYNOPSIS
    Demonstracao academica de falha real no pipeline de CI do TaskFlow.

.DESCRIPTION
    Altera temporariamente uma regra de negocio real: uma nova tarefa passa a ser
    criada com status "InProgress" em vez de "Pending". O teste automatizado
    CreateAsync_ValidTask_ReturnsPendingTaskWithId detecta a regressao e falha,
    fazendo o pipeline falhar (e impedindo qualquer publicacao de imagem).

    O script NAO cria commits e NAO faz push. Fluxo completo:
        git checkout -b feature/demo-failure
        .\scripts\demo-failure.ps1
        dotnet test
        git add .
        git commit -m "test: demonstrate pipeline failure"
        git push -u origin feature/demo-failure
    Correcao:
        git revert HEAD --no-edit
        dotnet test
        git push
#>
$ErrorActionPreference = 'Stop'

$AllowedBranch = 'feature/demo-failure'
$TargetFile    = 'src/TaskFlow.API/Services/TaskService.cs'
$OriginalRule  = 'Status = TaskStatus.Pending, CreatedAt = UtcNow()'
$BrokenRule    = 'Status = TaskStatus.InProgress, CreatedAt = UtcNow()'

function Stop-Demo([string]$Message) {
    Write-Host "ERRO: $Message" -ForegroundColor Red
    exit 1
}

Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    if (-not (Get-Command git -ErrorAction SilentlyContinue)) { Stop-Demo 'Git nao encontrado no PATH.' }

    $branch = (git rev-parse --abbrev-ref HEAD).Trim()
    if ($LASTEXITCODE -ne 0) { Stop-Demo 'Este diretorio nao e um repositorio Git.' }

    if ($branch -in @('main', 'master')) {
        Stop-Demo "Execucao bloqueada na branch '$branch'. Use: git checkout -b $AllowedBranch"
    }
    if ($branch -ne $AllowedBranch) {
        Stop-Demo "Branch atual: '$branch'. Este script so pode ser executado na branch '$AllowedBranch'."
    }

    $pending = git status --porcelain
    if ($LASTEXITCODE -ne 0) { Stop-Demo 'Nao foi possivel verificar o status do Git.' }
    if ($pending) {
        Stop-Demo "O diretorio de trabalho possui alteracoes nao commitadas. Faca commit ou descarte antes:`n$($pending -join "`n")"
    }

    $path = Join-Path (Get-Location) $TargetFile
    if (-not (Test-Path $path)) { Stop-Demo "Arquivo nao encontrado: $TargetFile" }

    $content = [System.IO.File]::ReadAllText($path)
    if (-not $content.Contains($OriginalRule)) {
        Stop-Demo "Regra original nao encontrada em $TargetFile (a demonstracao ja foi aplicada?)."
    }

    $content = $content.Replace($OriginalRule, $BrokenRule)
    [System.IO.File]::WriteAllText($path, $content, (New-Object System.Text.UTF8Encoding($false)))

    Write-Host ''
    Write-Host 'Falha controlada aplicada.' -ForegroundColor Yellow
    Write-Host "Arquivo alterado : $TargetFile"
    Write-Host "Antes            : $OriginalRule"
    Write-Host "Depois           : $BrokenRule"
    Write-Host 'Teste que falhara: TaskServiceTests.CreateAsync_ValidTask_ReturnsPendingTaskWithId'
    Write-Host ''
    Write-Host 'Proximos passos (nenhum commit ou push foi feito pelo script):' -ForegroundColor Cyan
    Write-Host '  dotnet test'
    Write-Host '  git add .'
    Write-Host '  git commit -m "test: demonstrate pipeline failure"'
    Write-Host "  git push -u origin $AllowedBranch"
    Write-Host ''
    Write-Host 'Para corrigir depois: git revert HEAD --no-edit ; dotnet test ; git push'
}
finally {
    Pop-Location
}
