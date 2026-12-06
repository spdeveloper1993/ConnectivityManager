namespace ConnectivityManager;

static class Program
{
    [STAThread]   // required for the RDP ActiveX control
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}
