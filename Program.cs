// Program.cs
// Hook Parring v2 — Entry Point

using System.Windows.Forms;
using HookParringApp.Forms;

namespace HookParringApp
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            ApplicationConfiguration.Initialize();

            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (_, e) =>
                MessageBox.Show($"Unexpected error:\n\n{e.Exception.Message}",
                    "Hook Parring — Error", MessageBoxButtons.OK, MessageBoxIcon.Error);

            Application.Run(new MainForm());
        }
    }
}
