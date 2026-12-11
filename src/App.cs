// My Calendar: a small Windows shell around index.html, drawn by the WebView2 runtime that ships with Windows.
// Compiled with the C# compiler built into Windows (C# 5), so no newer language features here.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;

[assembly: AssemblyTitle("My Calendar")]
[assembly: AssemblyProduct("My Calendar")]
[assembly: AssemblyVersion(BuildInfo.Version)]
[assembly: AssemblyFileVersion(BuildInfo.Version)]

namespace MyCalendar
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            bool hidden = false, quit = false;
            string testData = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--hidden") hidden = true;
                else if (args[i] == "--quit") quit = true;
                else if (args[i] == "--data" && i + 1 < args.Length) testData = Path.GetFullPath(args[++i]);   // for testing
            }

            // One copy per data folder. A second launch just asks the first one to show itself (or to quit).
            string id = "MyCalendar.Lite" + (testData == null ? "" : "." + Hash(testData));
            bool first;
            using (var mutex = new Mutex(true, id, out first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, id + ".show"))
            using (var stop = new EventWaitHandle(false, EventResetMode.AutoReset, id + ".quit"))
            {
                if (!first)
                {
                    if (quit) stop.Set(); else show.Set();
                    return;
                }
                if (quit) return;

                SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                var app = new CalendarApp(testData, hidden);
                var showWait = ThreadPool.RegisterWaitForSingleObject(show, delegate { app.Post(app.ShowWindow); }, null, -1, false);
                var stopWait = ThreadPool.RegisterWaitForSingleObject(stop, delegate { app.Post(app.Quit); }, null, -1, false);
                Application.Run(app);
                showWait.Unregister(null);
                stopWait.Unregister(null);
                GC.KeepAlive(mutex);
            }
        }

        static string Hash(string s)
        {
            using (var sha = SHA1.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(s.ToLowerInvariant()))).Replace("-", "");
        }
    }

    class CalendarApp : ApplicationContext
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunName = "My Calendar";
        const string OldRunName = "com.mycalendar.app";   // used by the Electron versions (1.1.0 and earlier)

        // Page side of the three things the calendar asks the desktop to do.
        const string Bridge = @"(() => {
  const waiting = [];
  const ask = msg => new Promise(done => { waiting.push(done); chrome.webview.postMessage(msg); });
  chrome.webview.addEventListener('message', e => { const done = waiting.shift(); if (done) done(e.data === 'true'); });
  window.desktop = {
    attention: () => chrome.webview.postMessage('attention'),
    getAutostart: () => ask('autostart:get'),
    setAutostart: on => ask(on ? 'autostart:on' : 'autostart:off'),
  };
  if (window.Notification && Notification.permission === 'default') Notification.requestPermission();
})();";

        readonly bool testing;
        readonly string dataDir;
        readonly string pageUri;
        readonly Form window;
        readonly WebView2 web;
        readonly NotifyIcon tray;
        bool quitting;

        public CalendarApp(string testData, bool hidden)
        {
            testing = testData != null;
            dataDir = testData ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MyCalendarData");
            pageUri = new Uri(Path.Combine(Application.StartupPath, "index.html")).AbsoluteUri;
            Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

            window = new Form();
            window.Text = "My Calendar";
            window.Icon = icon;
            float scale;
            using (var g = window.CreateGraphics()) scale = g.DpiX / 96f;
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            window.MinimumSize = new Size((int)(700 * scale), (int)(500 * scale));
            window.Size = new Size(Math.Min((int)(1280 * scale), area.Width), Math.Min((int)(820 * scale), area.Height));
            window.StartPosition = FormStartPosition.CenterScreen;
            // Closing the window hides it to the tray so reminders keep working.
            window.FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (quitting) return;
                if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; window.Hide(); }
                else Quit();
            };

            web = new WebView2();
            web.Dock = DockStyle.Fill;
            window.Controls.Add(web);

            var menu = new ContextMenuStrip();
            menu.Items.Add("Open Calendar", null, delegate { ShowWindow(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit (stops reminders)", null, delegate { Quit(); });
            tray = new NotifyIcon();
            tray.Icon = icon;
            tray.Text = "My Calendar";
            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ShowWindow(); };
            tray.BalloonTipClicked += delegate { ShowWindow(); };
            tray.Visible = true;

            IntPtr handle = window.Handle;   // create the window now so the page can run while it is still hidden
            GC.KeepAlive(handle);
            if (!hidden) window.Show();
            Start();
        }

        public void Post(Action action)
        {
            try { window.BeginInvoke(action); }
            catch (InvalidOperationException) { }   // already shutting down
        }

        async void Start()
        {
            try
            {
                ImportOldData();
                if (!testing) MoveOldAutostart();
                var options = new CoreWebView2EnvironmentOptions(
                    // let the alarm sound play without a click, and keep the reminder timer accurate while hidden
                    "--autoplay-policy=no-user-gesture-required --disable-background-timer-throttling " +
                    "--disable-renderer-backgrounding --disable-backgrounding-occluded-windows");
                var env = await CoreWebView2Environment.CreateAsync(null, dataDir, options);
                await web.EnsureCoreWebView2Async(env);
                var core = web.CoreWebView2;

                web.AllowExternalDrop = false;
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.AreBrowserAcceleratorKeysEnabled = false;
                core.Settings.IsStatusBarEnabled = false;

                core.PermissionRequested += delegate(object s, CoreWebView2PermissionRequestedEventArgs e)
                {
                    if (e.PermissionKind == CoreWebView2PermissionKind.Notifications) e.State = CoreWebView2PermissionState.Allow;
                };
                try { HandleNotifications(core); }
                catch (Exception) { }   // an old runtime shows its own notifications instead

                core.WebMessageReceived += OnMessage;
                core.DocumentTitleChanged += delegate { window.Text = core.DocumentTitle; };
                // This window only ever shows the calendar.
                core.NavigationStarting += delegate(object s, CoreWebView2NavigationStartingEventArgs e)
                {
                    if (!e.Uri.StartsWith(pageUri, StringComparison.OrdinalIgnoreCase)) e.Cancel = true;
                };
                core.NewWindowRequested += delegate(object s, CoreWebView2NewWindowRequestedEventArgs e) { e.Handled = true; };
                core.ProcessFailed += delegate(object s, CoreWebView2ProcessFailedEventArgs e)
                {
                    if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) core.Reload();
                };

                await core.AddScriptToExecuteOnDocumentCreatedAsync(Bridge);
                core.Navigate(pageUri);
            }
            catch (WebView2RuntimeNotFoundException)
            {
                var answer = MessageBox.Show("My Calendar needs the Microsoft Edge WebView2 Runtime, which is not on this PC.\n\nOpen the download page?",
                    "My Calendar", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (answer == DialogResult.Yes) Process.Start("https://developer.microsoft.com/microsoft-edge/webview2/");
                Quit();
            }
            catch (Exception ex)
            {
                MessageBox.Show("My Calendar could not start.\n\n" + ex.Message, "My Calendar", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Quit();
            }
        }

        void HandleNotifications(CoreWebView2 core)
        {
            core.NotificationReceived += delegate(object s, CoreWebView2NotificationReceivedEventArgs e)
            {
                e.Handled = true;
                var n = e.Notification;
                tray.ShowBalloonTip(10000, n.Title, string.IsNullOrEmpty(n.Body) ? " " : n.Body, ToolTipIcon.None);
                n.ReportShown();
            };
        }

        void OnMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            string msg = e.TryGetWebMessageAsString();
            if (msg == "attention") { Attention(); return; }
            if (msg == "autostart:on") SetAutostart(true);
            if (msg == "autostart:off") SetAutostart(false);
            if (msg.StartsWith("autostart:")) web.CoreWebView2.PostWebMessageAsString(GetAutostart() ? "true" : "false");
        }

        // ---------- window ----------
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool FlashWindow(IntPtr hWnd, bool invert);

        public void ShowWindow()
        {
            window.Show();
            if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
            window.Activate();
            SetForegroundWindow(window.Handle);
        }

        // An alarm fired: pop the window to the front.
        void Attention()
        {
            ShowWindow();
            window.TopMost = true;
            FlashWindow(window.Handle, true);
            var timer = new System.Windows.Forms.Timer();
            timer.Interval = 1500;
            timer.Tick += delegate { timer.Dispose(); window.TopMost = false; };
            timer.Start();
        }

        public void Quit()
        {
            if (quitting) return;
            quitting = true;
            tray.Visible = false;
            tray.Dispose();
            web.Dispose();   // lets the page's saved data flush to disk
            window.Dispose();
            ExitThread();
        }

        // ---------- start with Windows ----------
        static string RunCommand { get { return "\"" + Application.ExecutablePath + "\" --hidden"; } }

        bool GetAutostart()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                return key != null && string.Equals(key.GetValue(RunName) as string, RunCommand, StringComparison.OrdinalIgnoreCase);
        }

        void SetAutostart(bool on)
        {
            if (testing) return;
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) key.SetValue(RunName, RunCommand);
                else key.DeleteValue(RunName, false);
            }
        }

        // If the old app started with Windows, start this one instead.
        void MoveOldAutostart()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (key == null || key.GetValue(OldRunName) == null) return;
                key.SetValue(RunName, RunCommand);
                key.DeleteValue(OldRunName, false);
            }
        }

        // ---------- data from the Electron versions ----------
        // Both versions keep the calendar in Chromium "local storage", so the first run just copies it over.
        // The old files are only read, never changed.
        void ImportOldData()
        {
            string target = Path.Combine(dataDir, @"EBWebView\Default\Local Storage\leveldb");
            if (Directory.Exists(target)) return;
            string source = testing ? Path.Combine(dataDir, "old-leveldb")
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"my-calendar\Local Storage\leveldb");
            if (!Directory.Exists(source)) return;
            string partial = target + ".importing";
            try
            {
                if (Directory.Exists(partial)) Directory.Delete(partial, true);
                Directory.CreateDirectory(partial);
                foreach (string file in Directory.GetFiles(source))
                {
                    if (Path.GetFileName(file) == "LOCK") continue;
                    using (var from = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var to = File.Create(Path.Combine(partial, Path.GetFileName(file))))
                        from.CopyTo(to);
                }
                Directory.Move(partial, target);
            }
            catch (Exception ex)
            {
                // Stop here: starting now would create an empty calendar and the import would never be retried.
                throw new IOException("Your tasks from the old version could not be copied. Quit the old My Calendar (tray icon, Quit) and try again.\n\n" + ex.Message, ex);
            }
        }
    }
}
