using System;
using System.IO;
using System.Diagnostics;
using System.Windows;
using Forms = System.Windows.Forms;

namespace Streamlet
{
    public partial class Shell
    {
        void OpenDir(string path)
        {
            try
            {
                Directory.CreateDirectory(path);
                Process.Start("explorer.exe", "\"" + path + "\"");
            }
            catch (Exception e)
            {
                Toast(e.Message);
            }
        }
        void Pick()
        {
            using (var picker = new Forms.FolderBrowserDialog())
            {
                picker.Description = Locale.Text("files.chooseFolder");
                picker.SelectedPath = Directory.Exists(P.Folder) ? P.Folder : Path.GetDirectoryName(P.Folder);
                if (picker.ShowDialog() != Forms.DialogResult.OK)
                    return;
                P.Folder = picker.SelectedPath;
                Save();
                UpdateFolder();
            }
        }
        void CopyText(string text)
        {
            try
            {
                Clipboard.SetText(text);
                Toast(Locale.Text("clipboard.copied"));
            }
            catch
            {
                Toast(Locale.Text("clipboard.unavailable"));
            }
        }
        void Launch(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Toast(ex.Message);
            }
        }
    }
}
