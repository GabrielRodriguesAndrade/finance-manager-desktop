namespace FinanceManager.Desktop;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        using var instance = new Mutex(true, @"Local\FinanceManager.Desktop", out var firstInstance);
        if (!firstInstance)
        {
            MessageBox.Show("O Finance Manager já está aberto.", "Finance Manager");
            return;
        }

        try
        {
            SQLitePCL.Batteries_V2.Init();
            var dataDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FinanceManager");
            Directory.CreateDirectory(dataDirectory);
            using var window = new FinanceWindow(dataDirectory);
            System.Windows.Forms.Application.Run(window);
        }
        catch (Exception exception)
        {
            MessageBox.Show($"Não foi possível abrir o Finance Manager.\n\n{exception.Message}",
                "Finance Manager", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
