using System.Windows.Controls;

namespace Streamlet
{
    public partial class Shell
    {
        void ShowHelp()
        {
            var g = Add(main, Rows(0, -1));
            Add(g, T("Streamlet  " + Engine.Release, 19, Ink, true));
            var body = Stack();
            Add(g, Scroll(body), 0, 1);
            var brand = Block(body, Locale.Text("about.title"));
            var intro = Add(brand, Col(0, -1, 0));
            intro.Margin = M(0, 4, 0, 4);
            Add(intro, new Image { Source = Icon, Width = 45, Height = 45, Margin = M(0, 0, 13) });
            var description = Add(intro, Stack(), 1);
            Add(description, T(Locale.Text("about.author"), 15, Ink, true));
            Add(description,
                T(Locale.Text("about.version") + Engine.Release + "   ·   " + Engine.Edition + "   ·   Windows x64", 12,
                  Muted))
                .Margin = M(0, 6);
            Add(intro, Btn(Locale.Text("about.data"), () => OpenDir(Engine.Root), Folder, "flat"), 2);
            var faq = Block(body, Locale.Text("help.faq"));
            foreach (var pair in new[] { new[] { Locale.Text("help.batchTitle"), Locale.Text("help.batch") },
                                         new[] { Locale.Text("help.formatTitle"), Locale.Text("help.format") },
                                         new[] { Locale.Text("help.duplicateTitle"), Locale.Text("help.duplicate") },
                                         new[] { Locale.Text("help.segmentsTitle"), Locale.Text("help.segments") },
                                         new[] { Locale.Text("help.dynamicTitle"), Locale.Text("help.dynamic") },
                                         new[] { Locale.Text("help.resumeTitle"), Locale.Text("help.resume") },
                                         new[] { Locale.Text("help.singleTitle"), Locale.Text("help.single") },
                                         new[] { Locale.Text("help.pauseTitle"), Locale.Text("help.pause") },
                                         new[] { Locale.Text("help.progressTitle"), Locale.Text("help.progress") },
                                         new[] { Locale.Text("help.failedTitle"), Locale.Text("help.failed") },
                                         new[] { Locale.Text("help.dataTitle"), Locale.Text("help.data") } })
            {
                Section(faq, pair[0], 10);
                Add(faq, Para(pair[1])).Margin = M(0, 0, 0, 9);
            }
        }
    }
}
