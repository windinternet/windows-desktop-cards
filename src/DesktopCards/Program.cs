using System;
using System.Threading;
using System.Windows.Forms;

namespace DesktopCards;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        using var instance = new Mutex(true, @"Local\AnyThing.DesktopCards", out var isFirstInstance);
        if (!isFirstInstance)
        {
            return;
        }

        Application.EnableVisualStyles();
        Application.OleRequired();
        var store = new CardStore();
        using var desktop = new ExplorerDesktop(store);
        SettingsForm? settings = null;
        void OpenSettings()
        {
            if (settings is not null)
            {
                settings.WindowState = FormWindowState.Normal;
                settings.Activate();
                return;
            }
            var session = new LayoutEditSession(store, desktop.WorkAreaForSettings());
            settings = new SettingsForm(session);
            settings.FormClosed += (_, _) =>
            {
                settings = null;
                desktop.SetEditor(null);
            };
            desktop.SetEditor(session);
            settings.Show();
            settings.Activate();
        }
        void SetCardVisibility(bool visible)
        {
            desktop.Visible = visible;
            desktop.Refresh();
        }

        using var trayMenu = new ContextMenuStrip();
        trayMenu.Items.Add("设置…", null, (_, _) => OpenSettings());
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("显示卡片", null, (_, _) => SetCardVisibility(true));
        trayMenu.Items.Add("隐藏卡片", null, (_, _) => SetCardVisibility(false));
        trayMenu.Items.Add("退出", null, (_, _) => Application.ExitThread());

        using var tray = new NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = "桌面卡片",
            Visible = true,
            ContextMenuStrip = trayMenu
        };
        tray.DoubleClick += (_, _) => OpenSettings();
        using var refresh = new System.Windows.Forms.Timer { Interval = 2000 };
        refresh.Tick += (_, _) => desktop.Refresh();
        desktop.Refresh();
        refresh.Start();
        if (Array.IndexOf(args, "--settings") >= 0)
        {
            OpenSettings();
        }
        Application.Run();
    }
}
