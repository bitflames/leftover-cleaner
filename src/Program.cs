using System;
using System.Windows.Forms;

namespace LeftoverCleaner
{
    /// <summary>
    /// Application entry point. The window must run in a single-threaded apartment.
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
