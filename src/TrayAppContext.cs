namespace DisplayToggleTray;

/// <summary>
/// Tray-only UI: a NotifyIcon whose context menu lists the displays.
/// Checked = currently active. Clicking an entry toggles that display.
/// The menu is rebuilt every time it opens, so it always reflects the
/// real state (including changes made in Windows Settings).
/// </summary>
internal sealed class TrayAppContext : ApplicationContext
{
    private readonly NotifyIcon _notifyIcon;
    private readonly Icon _appIcon;
    private readonly ContextMenuStrip _menu = new();

    public TrayAppContext()
    {
        _menu.Opening += (_, _) => RebuildMenu();

        _appIcon = LoadAppIcon();
        _notifyIcon = new NotifyIcon
        {
            Icon = _appIcon,
            Text = "DisplayToggleTray",
            Visible = true,
            ContextMenuStrip = _menu,
        };
        _notifyIcon.DoubleClick += (_, _) => RunSafe(DisplayConfig.EnableAll);
    }

    /// <summary>Loads the bunny-and-display icon embedded in the assembly.</summary>
    private static Icon LoadAppIcon()
    {
        var assembly = typeof(TrayAppContext).Assembly;
        using var stream = assembly.GetManifestResourceStream("DisplayToggleTray.app.ico");
        if (stream != null) return new Icon(stream);
        return Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
    }

    private void RebuildMenu()
    {
        _menu.Items.Clear();

        IReadOnlyList<DisplayConfig.DisplayTarget> targets;
        try
        {
            targets = DisplayConfig.ListTargets();
        }
        catch (Exception ex)
        {
            _menu.Items.Add(new ToolStripMenuItem($"Error: {ex.Message}") { Enabled = false });
            AddExitItem();
            return;
        }

        if (targets.Count == 0)
        {
            _menu.Items.Add(new ToolStripMenuItem("No displays found") { Enabled = false });
        }

        // Sequential numbers follow the enumeration order of ListTargets(),
        // which is stable per display: toggling a display off and on does
        // not renumber the others.
        for (int i = 0; i < targets.Count; i++)
        {
            var captured = targets[i];
            var item = new ToolStripMenuItem($"{i + 1}. {captured.FriendlyName}")
            {
                Checked = captured.IsActive,
                CheckState = captured.IsActive ? CheckState.Checked : CheckState.Unchecked,
            };
            item.Click += (_, _) =>
            {
                if (captured.IsActive) RunSafe(() => DisplayConfig.Disable(captured));
                else RunSafe(() => DisplayConfig.Enable(captured));
            };
            _menu.Items.Add(item);
        }

        _menu.Items.Add(new ToolStripSeparator());
        var allOn = new ToolStripMenuItem("Enable all displays");
        allOn.Click += (_, _) => RunSafe(DisplayConfig.EnableAll);
        _menu.Items.Add(allOn);

        AddExitItem();
    }

    private void AddExitItem()
    {
        _menu.Items.Add(new ToolStripSeparator());
        var exit = new ToolStripMenuItem("Exit");
        exit.Click += (_, _) => ExitThread();
        _menu.Items.Add(exit);
    }

    private void RunSafe(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            _notifyIcon.BalloonTipTitle = "DisplayToggleTray";
            _notifyIcon.BalloonTipText = ex.Message;
            _notifyIcon.ShowBalloonTip(3000);
        }
    }

    protected override void ExitThreadCore()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _appIcon.Dispose();
        _menu.Dispose();
        base.ExitThreadCore();
    }
}
