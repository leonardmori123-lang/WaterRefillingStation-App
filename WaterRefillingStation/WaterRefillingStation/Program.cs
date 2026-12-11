using System;
using System.IO;
using System.Windows.Forms;
using WaterRefillingStation.Database;
using WaterRefillingStation.Forms;
using WaterRefillingStation.Security;

namespace WaterRefillingStation
{
    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            // The installer runs "WaterRefillingStation.exe /initdb" to create the database during setup.
            // This path shows no windows at all and always exits, so it can never hang the installer.
            if (args.Length > 0 && string.Equals(args[0], "/initdb", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    Db.Initialize();
                }
                catch
                {
                }
                Environment.Exit(0);
            }

            // Must run before any window is created. A mistake or a locked database then shows a
            // message and the app keeps running, instead of the raw .NET crash window.
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => ReportUnexpectedError(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => ReportUnexpectedError(e.ExceptionObject as Exception);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            try
            {
                Db.Initialize();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "The database could not be set up:\n\n" + ex.Message,
                    "Water Refilling Station",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            while (true)
            {
                using (var login = new LoginForm())
                {
                    if (login.ShowDialog() != DialogResult.OK) return;
                }

                Application.Run(new MainForm());

                // Still logged in means the window was closed with X, so exit.
                // Logout calls Session.End(), so the login screen shows again.
                if (Session.IsLoggedIn) return;
            }
        }

        private static void ReportUnexpectedError(Exception ex)
        {
            string detail = ex == null ? "Unknown error." : ex.Message;

            try
            {
                string logPath = Path.Combine(Path.GetDirectoryName(Db.DbPath), "error.log");
                File.AppendAllText(logPath,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine +
                    (ex == null ? "Unknown error." : ex.ToString()) + Environment.NewLine + Environment.NewLine);
            }
            catch
            {
                // Logging must never cause a second error.
            }

            MessageBox.Show(
                "An unexpected error happened:\n\n" + detail +
                "\n\nThe last action may not have been saved. Please check your records and try again. " +
                "Details were written to error.log in the WaterRefillingStation folder.",
                "Water Refilling Station", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}