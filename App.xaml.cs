using System;
using System.IO;
using System.Threading;
using System.Windows;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace YounisRadioDesktop
{
    public partial class App : Application
    {
        private Mutex? _mutex;
        private MainWindow? _mainWindow;
        private IslandWindow? _islandWindow;
        private Forms.NotifyIcon? _trayIcon;
        private bool _exiting;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            _mutex = new Mutex(true, "Global\\YounisRadioDesktopExeV45", out bool createdNew);
            if (!createdNew)
            {
                Shutdown();
                return;
            }

            _mainWindow = new MainWindow();
            _islandWindow = new IslandWindow(_mainWindow);
            _mainWindow.AttachIsland(_islandWindow);

            SetupTrayIcon();

            _islandWindow.Show();
            _mainWindow.Show();
        }

        private void SetupTrayIcon()
        {
            _trayIcon = new Forms.NotifyIcon
            {
                Text = "يونس راديو v4.5 — الجزيرة العائمة الشفافة",
                Visible = true
            };

            string icoPath = Path.Combine(AppContext.BaseDirectory, "app.ico");
            if (File.Exists(icoPath))
            {
                try { _trayIcon.Icon = new Drawing.Icon(icoPath); }
                catch { _trayIcon.Icon = Drawing.SystemIcons.Application; }
            }
            else
            {
                _trayIcon.Icon = Drawing.SystemIcons.Application;
            }

            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("📻 فتح نافذة الراديو الكاملة", null, (_, _) => ShowMainWindow());
            menu.Items.Add("▶ تشغيل / إيقاف", null, (_, _) => _mainWindow?.SendHostCommand("toggle"));
            menu.Items.Add("✨ عرض آية أو دعاء الآن", null, (_, _) => _islandWindow?.ShowSpiritualNow());
            menu.Items.Add("⇄ نقل الجزيرة (يمين / يسار)", null, (_, _) => _islandWindow?.ToggleDockEdge());
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("❌ إغلاق يونس راديو بالكامل", null, (_, _) => ExitApp());

            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.DoubleClick += (_, _) => ShowMainWindow();
        }

        public void ShowMainWindow()
        {
            if (_mainWindow == null) return;
            _mainWindow.Show();
            if (_mainWindow.WindowState == WindowState.Minimized)
                _mainWindow.WindowState = WindowState.Normal;
            _mainWindow.Activate();
        }

        public void ExitApp()
        {
            if (_exiting) return;
            _exiting = true;
            try
            {
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                }
                _islandWindow?.ForceClose();
                _mainWindow?.ForceClose();
            }
            catch { }
            finally
            {
                _mutex?.ReleaseMutex();
                Shutdown();
            }
        }
    }
}
