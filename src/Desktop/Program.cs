using System;
using System.Threading;
using System.Windows;

namespace Streamlet
{
    static class Program
    {
        [STAThread]
        public static void Main()
        {
            bool first;
            using (var m = new Mutex(true, @"Local\Streamlet.Desktop.2.0", out first))
            {
                if (!first)
                {
                    Locale.Select(LibraryStore.ReadLanguage());
                    MessageBox.Show(Locale.Text("window.alreadyRunning"), "Streamlet");
                    return;
                }
                try
                {
                    var app = new Application();
                    app.Run(new Shell());
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.ToString(), Locale.Text("window.startupError"));
                }
            }
        }
    }
}
