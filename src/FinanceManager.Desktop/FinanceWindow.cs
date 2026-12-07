using FinanceManager.API.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace FinanceManager.Desktop;

internal sealed class FinanceWindow : Form
{
    private readonly WebView2 browser = new() { Dock = DockStyle.Fill };
    private readonly CancellationTokenSource shutdown = new();
    private Task startup = Task.CompletedTask;
    private bool readyToClose;

    public FinanceWindow(string dataDirectory)
    {
        Text = "Finance Manager";
        FormBorderStyle = FormBorderStyle.Sizable;
        ControlBox = true;
        MaximizeBox = true;
        MinimizeBox = true;
        MinimumSize = new Size(800, 600);
        Size = new Size(1280, 850);
        StartPosition = FormStartPosition.CenterScreen;
        Controls.Add(browser);

        var webRoot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        var databasePath = Path.Combine(dataDirectory, "finance-manager.db");
        var profilePath = Path.Combine(dataDirectory, "WebView2");
        Shown += (_, _) => startup = StartAsync();
        FormClosing += async (_, args) =>
        {
            if (readyToClose)
                return;

            args.Cancel = true;
            if (shutdown.IsCancellationRequested)
                return;

            shutdown.Cancel();
            browser.Enabled = false;
            await Task.Yield();
            try
            {
                await startup;
                if (host is not null)
                {
                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                    await host.StopAsync(timeout.Token);
                }
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                try
                {
                    if (host is not null)
                        await host.DisposeAsync();
                }
                finally
                {
                    shutdown.Dispose();
                    readyToClose = true;
                    Close();
                }
            }
        };

        async Task StartAsync()
        {
            browser.Enabled = false;
            try
            {
                host = FinanceManagerHost.Build([], new DesktopHostOptions(databasePath, webRoot));
                await DesktopHosting.InitializeDatabaseAsync(host, shutdown.Token);
                await host.StartAsync(shutdown.Token);
                var origin = new Uri(host.Urls.Single());

                var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: profilePath);
                shutdown.Token.ThrowIfCancellationRequested();
                await browser.EnsureCoreWebView2Async(environment);
                shutdown.Token.ThrowIfCancellationRequested();
                var view = browser.CoreWebView2;
                view.Settings.AreDevToolsEnabled = false;
                view.Settings.AreHostObjectsAllowed = false;
                view.Settings.AreDefaultScriptDialogsEnabled = true;
                view.NewWindowRequested += (_, args) => args.Handled = true;
                view.NavigationStarting += (_, args) => args.Cancel = !IsSameOrigin(args.Uri, origin);
                view.WebMessageReceived += async (_, args) =>
                {
                    if (IsSameOrigin(args.Source, origin) && args.WebMessageAsJson == "\"export-pdf\"")
                    {
                        await Task.Yield();
                        await ExportPdfAsync(view);
                    }
                };
                browser.Source = origin;
                browser.Enabled = true;
            }
            catch (Exception exception)
            {
                if (!shutdown.IsCancellationRequested)
                {
                    MessageBox.Show(this, $"Não foi possível iniciar o aplicativo.\n\n{exception.Message}",
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    Close();
                }
            }
        }
    }

    private WebApplication? host;
    private bool exportingPdf;

    private static bool IsSameOrigin(string address, Uri origin) =>
        Uri.TryCreate(address, UriKind.Absolute, out var target)
        && target.GetLeftPart(UriPartial.Authority) == origin.GetLeftPart(UriPartial.Authority);

    private async Task ExportPdfAsync(CoreWebView2 view)
    {
        if (exportingPdf || IsDisposed || shutdown.IsCancellationRequested)
            return;

        exportingPdf = true;
        try
        {
            using var dialog = new SaveFileDialog
            {
                FileName = "finance-manager.pdf",
                Filter = "Documento PDF (*.pdf)|*.pdf",
                DefaultExt = "pdf"
            };
            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            var settings = view.Environment.CreatePrintSettings();
            settings.ShouldPrintBackgrounds = true;
            if (!await view.PrintToPdfAsync(dialog.FileName, settings))
                throw new IOException("O arquivo PDF não pôde ser salvo.");
        }
        catch (Exception)
        {
            if (!IsDisposed)
                MessageBox.Show(this, "Não foi possível exportar o relatório em PDF.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            exportingPdf = false;
        }
    }

}
