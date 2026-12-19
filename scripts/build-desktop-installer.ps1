param(
    [string]$Wix = 'wix'
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repo 'src/FinanceManager.Desktop/FinanceManager.Desktop.csproj'
$publish = Join-Path $repo 'outputs/finance-manager-desktop'
$installer = Join-Path $repo 'outputs/FinanceManager-Instalador-Windows-x64.msi'

dotnet publish $project -c Release -r win-x64 --self-contained -p:RuntimeFrameworkVersion=10.0.16 -o $publish
if ($LASTEXITCODE -ne 0) { throw 'Falha ao publicar o Finance Manager.' }

& $Wix build (Join-Path $PSScriptRoot 'FinanceManager.Installer.wxs') -arch x64 -d "PublishDir=$publish" -o $installer
if ($LASTEXITCODE -ne 0) { throw 'Falha ao gerar o instalador MSI.' }
