namespace DisplayToggleTray;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Single instance: a second launch just exits.
        using var mutex = new Mutex(initiallyOwned: true, name: "DisplayToggleTray.SingleInstance", out bool createdNew);
        if (!createdNew) return;

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayAppContext());
    }
}
