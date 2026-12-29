# Compila o Print Claude, cria o atalho de inicialização do Windows e abre o programa.
# Não precisa de administrador e não altera o registro. Para remover: desinstalar.bat
param([switch]$Remover)
$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot 'PrintClaude.exe'
$lnk = Join-Path ([Environment]::GetFolderPath('Startup')) 'Print Claude.lnk'

# fecha só a cópia que roda desta pasta
Get-Process PrintClaude -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | ForEach-Object {
    Stop-Process -Id $_.Id
    $_.WaitForExit(5000) | Out-Null
}

if ($Remover) {
    if (Test-Path $lnk) { Remove-Item $lnk }
    Write-Host 'Print Claude removido da inicialização. Agora é só apagar esta pasta.'
    exit 0
}

& (Join-Path $PSScriptRoot 'compilar.ps1')
if ($LASTEXITCODE -ne 0) { Write-Host 'A compilação falhou.'; exit 1 }

$atalho = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
$atalho.TargetPath = $exe
$atalho.WorkingDirectory = $PSScriptRoot
$atalho.Save()
Start-Process $exe
Write-Host 'Pronto! Aperte Alt+PageUp (ou o atalho que você escolheu) e arraste o mouse.'