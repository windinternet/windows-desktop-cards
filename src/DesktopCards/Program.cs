using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

using static DesktopCards.UiText;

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
        SetLanguage(store.Language);
        using var desktop = new ExplorerDesktop(store);
        using var trayMenu = new ContextMenuStrip();
        using var tray = new NotifyIcon
        {
            Icon = AppIcon.Tray,
            ContextMenuStrip = trayMenu
        };
        var settingsItem = trayMenu.Items.Add(T("SettingsMenu"));
        trayMenu.Items.Add(new ToolStripSeparator());
        var showItem = trayMenu.Items.Add(T("ShowCards"));
        var hideItem = trayMenu.Items.Add(T("HideCards"));
        var exitItem = trayMenu.Items.Add(T("Exit"));
        tray.Text = T("AppName");
        tray.Visible = true;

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
            bool startsAtSignIn;
            try
            {
                startsAtSignIn = LoginStartup.IsEnabled();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                MessageBox.Show(error.Message, T("OpenSettingsFailed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            settings = new SettingsForm(session, startsAtSignIn);
            settings.FormClosed += (_, _) =>
            {
                settings = null;
                string previousLanguage = Language;
                SetLanguage(store.Language);
                if (Language != previousLanguage)
                {
                    settingsItem.Text = T("SettingsMenu");
                    showItem.Text = T("ShowCards");
                    hideItem.Text = T("HideCards");
                    exitItem.Text = T("Exit");
                    tray.Text = T("AppName");
                    desktop.ResetWindows();
                }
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

        settingsItem.Click += (_, _) => OpenSettings();
        showItem.Click += (_, _) => SetCardVisibility(true);
        hideItem.Click += (_, _) => SetCardVisibility(false);
        exitItem.Click += (_, _) => Application.ExitThread();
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
