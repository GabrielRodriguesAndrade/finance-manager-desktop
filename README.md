# Finance Manager Desktop

**[⬇ Baixar para Windows (64 bits)](https://github.com/GabrielRodriguesAndrade/finance-manager-desktop/releases/latest/download/FinanceManager-Windows-x64.msi)**

Abra o arquivo `.msi`, conclua a instalação e procure **Finance Manager** no menu Iniciar.

O Finance Manager é um aplicativo para Windows que ajuda você a acompanhar o dinheiro que entra, o que já saiu e o que ainda está previsto. Você pode usar o app para conferir o mês, entender quanto ainda tem disponível no cartão ou lembrar de uma despesa que está por vir.

## Do lançamento ao resumo do mês

Em **Lançamentos**, registre uma receita ou despesa com valor, data e categoria. Por exemplo, um pagamento pode entrar em **Salário** e uma compra no mercado em **Alimentação**. As categorias ajudam a entender para onde foi o dinheiro quando você consultar o mês.

Receitas e despesas novas entram no saldo assim que são registradas. Compras no crédito são consideradas no mês da fatura. Se precisar corrigir um lançamento, você pode cancelá-lo. Lançamentos antigos que já estavam pendentes mantêm a opção de confirmação. Em **Gerenciar categorias**, escolha uma cor da paleta pastel para cada nova categoria.

## Como funcionam os cartões

Cadastre um cartão com limite, dia de fechamento e dia de vencimento. Ao registrar uma compra no crédito, o app associa a compra ao cartão e distribui as parcelas nas faturas correspondentes. Por exemplo, uma compra de **R$ 300 em 3 vezes** aparece como **R$ 100 em cada uma das três faturas**.

Em **Cartões e faturas**, você pode consultar o limite disponível, fechar uma fatura e marcá-la como paga depois de pagar pelo seu banco.

## Planejamento e relatórios

- **Metas** guardam o valor e o prazo de um objetivo, como juntar R$ 3.000 para uma viagem.
- **Recorrências** registram o valor, a frequência e a próxima data de compromissos como aluguel, salário ou assinaturas. Ao carregar o painel, o aplicativo registra as ocorrências até a data atual e atualiza o saldo do mês correspondente. Excluir uma recorrência encerra os próximos lançamentos e preserva os que já foram registrados.
- **Relatórios** ajudam a comparar entradas e saídas por mês e exportar os dados em CSV, Excel ou PDF.

## Como começar

Instale pelo arquivo MSI e abra **Finance Manager** no menu Iniciar. Crie uma conta local no primeiro acesso. Depois de ter o Microsoft Edge WebView2 instalado, você pode usar o aplicativo sem internet.

Seus dados ficam no seu computador. Para guardar uma cópia antes de atualizar, feche o aplicativo e copie o arquivo `%LOCALAPPDATA%\FinanceManager\finance-manager.db`. Na primeira abertura depois da atualização, o app atualiza o banco local em uma transação.

O limite do cartão inclui as parcelas em faturas abertas ou fechadas até o pagamento. Você pode cancelar uma parcela vinculada a uma fatura aberta. Ao atualizar, vínculos antigos com mais de uma correspondência possível são preservados na fatura e ficam indisponíveis para cancelamento pelo lançamento.

<details>
<summary>Como compilar a partir do código</summary>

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
Para testar a API local com SQLite, incluindo a atualização de um banco existente, execute `dotnet test tests/FinanceManager.DesktopTests/FinanceManager.DesktopTests.csproj`.

Para publicar uma nova versão, atualize `Version` no arquivo `scripts/FinanceManager.Installer.wxs` e envie uma tag correspondente, como `v1.0.3`. O GitHub Actions publica o MSI depois dos testes. O botão de download acompanha a última release.

</details>
