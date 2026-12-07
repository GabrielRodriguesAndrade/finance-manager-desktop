# Finance Manager Desktop

Aplicativo de finanças pessoais para Windows x64. A janela WinForms usa WebView2 para carregar a interface React empacotada. A API .NET roda na própria máquina, e os dados ficam em SQLite.

## Funcionalidades

Receitas, despesas, categorias, cartões, compras parceladas, faturas, metas, recorrências e relatórios em CSV, Excel e PDF.

## Uso

Instale pelo MSI e abra pelo menu Iniciar. Crie uma conta no primeiro acesso. O aplicativo usa o Microsoft Edge WebView2 Runtime e funciona offline. O banco fica em `%LOCALAPPDATA%\FinanceManager\finance-manager.db`. Para fazer backup, feche o aplicativo e copie esse arquivo.

## Compilação

No Windows, com .NET SDK 10, Node.js/npm e WebView2:

```powershell
npm ci --prefix frontend/finance-manager-web
dotnet run --project src/FinanceManager.Desktop/FinanceManager.Desktop.csproj
```

Com WiX 6 instalado, gere o MSI em `outputs`:

```powershell
./scripts/build-desktop-installer.ps1
```

Teste as regras financeiras com `dotnet test tests/FinanceManager.UnitTests/FinanceManager.UnitTests.csproj`.
