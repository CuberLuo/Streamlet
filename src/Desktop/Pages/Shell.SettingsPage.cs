using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Streamlet
{
    public partial class Shell
    {
        sealed class SettingsForm
        {
            internal ComboBox Language, Naming, Parallel, Connections, Fragments, ForceRange, Motion;
            internal TextBox Limit, Proxy;
            internal CheckBox StartupAnimation;
        }

        Grid Setting(Panel host, string title, string sub, Control field)
        {
            var g = Add(host, Col(-1, 0));
            g.Margin = M(0, 7, 0, 11);
            var s = Add(g, Stack());
            Add(s, T(title, 14, Ink, true));
            if (sub != "")
                Add(s, Para(sub, 12)).Margin = M(0, 4, 14);
            Add(g, field, 1).VerticalAlignment = VerticalAlignment.Center;
            return g;
        }

        void ShowSettings()
        {
            var g = Add(main, Rows(0, -1));
            var head = Add(g, Col(-1, 0));
            Add(head, T(Locale.Text("settings.title"), 17, Ink, true));
            var s = Stack();
            Add(g, Scroll(s), 0, 1).Margin = M(0, 6);
            var form = new SettingsForm();
            AddStorageAndLanguage(s, form);
            AddNetworkSettings(s, form);
            AddAppearanceSettings(s, form);
            Add(head, Btn(Locale.Text("settings.save"), () => SaveSettings(form), Check, "main"), 1);
            AddRuntimeInfo(s);
        }

        void AddStorageAndLanguage(Panel s, SettingsForm form)
        {
            var appearance = Block(s, Locale.Text("settings.displayLanguage"));
            form.Language = Combo(Locale.Names, Locale.Index, 210);
            AutomationPropertiesName(form.Language, Locale.Text("settings.displayLanguage"));
            Setting(appearance, Locale.Text("settings.language"), Locale.Text("settings.languageHint"), form.Language);
            var paths = Block(s, Locale.Text("settings.storage"));
            var row = Add(paths, Col(-1, 0));
            dir = Add(row, T("", 13));
            dir.Margin = M(0, 0, 18);
            UpdateFolder();
            Add(row, Btn(Locale.Text("settings.folder"), Pick, Folder), 1);
            Add(paths, Para(Locale.Text("settings.folderHint"), 12)).Margin = M(0, 4, 0, 9);
            form.Naming =
                Combo(new[] { Locale.Text("names.title"), Locale.Text("names.author"), Locale.Text("names.date") },
                      P.Naming, 196);
            Setting(paths, Locale.Text("settings.filename"), Locale.Text("settings.filenameHint"), form.Naming);
        }

        void AddNetworkSettings(Panel s, SettingsForm form)
        {
            var net = Block(s, Locale.Text("settings.network"));
            form.Parallel = Combo(new[] { Locale.Text("tasks.one"), Locale.Text("tasks.two"),
                                          Locale.Text("tasks.three"), Locale.Text("tasks.four") },
                                  P.Parallel - 1, 196);
            Setting(net, Locale.Text("settings.concurrent"), Locale.Text("settings.concurrentHint"), form.Parallel);
            var limits = NetworkSettings.Connections;
            form.Connections = Combo(
                limits.Select(x => x == 1 ? Locale.Text("parts.single") : Locale.Text("settings.connectionCount", x))
                    .ToArray(),
                Array.IndexOf(limits, P.HttpConnections), 196);
            AutomationPropertiesName(form.Connections, Locale.Text("settings.connections"));
            Setting(net, Locale.Text("settings.connections"), Locale.Text("settings.connectionsHint"),
                    form.Connections);
            var nums = NetworkSettings.Fragments;
            form.Fragments = Combo(
                nums.Select(x => x == 1 ? Locale.Text("settings.oneSegment") : x + Locale.Text("settings.segments"))
                    .ToArray(),
                Array.IndexOf(nums, P.Fragments), 196);
            Setting(net, Locale.Text("settings.parallel"), Locale.Text("settings.parallelHint"), form.Fragments);
            form.ForceRange =
                Combo(new[] { Locale.Text("range.auto"), Locale.Text("range.force") }, P.ForceRange ? 1 : 0, 196);
            Setting(net, Locale.Text("settings.http"), Locale.Text("settings.httpHint"), form.ForceRange);
            form.Limit = new TextBox { Text = P.Limit.ToString(), Width = 196, Height = 36 };
            Setting(net, Locale.Text("settings.limit"), Locale.Text("settings.limitHint"), form.Limit);
            form.Proxy = new TextBox { Text = P.Proxy, Width = 235, Height = 36 };
            Setting(net, Locale.Text("settings.proxy"), Locale.Text("settings.proxyHint"), form.Proxy);
        }

        void AddAppearanceSettings(Panel s, SettingsForm form)
        {
            var misc = Block(s, Locale.Text("settings.appearance"));
            form.Motion =
                Combo(new[] { Locale.Text("theme.circular"), Locale.Text("theme.instant") }, P.Motion ? 0 : 1, 196);
            Setting(misc, Locale.Text("settings.motion"), Locale.Text("settings.motionHint"), form.Motion);
            form.StartupAnimation = Tick(Locale.Text("startup.enable"), P.StartupAnimation);
            AutomationPropertiesName(form.StartupAnimation, Locale.Text("startup.title"));
            Setting(misc, Locale.Text("startup.title"), Locale.Text("startup.hint"), form.StartupAnimation);
            Setting(misc, Locale.Text("settings.temporary"), Locale.Text("settings.cleanupHint"),
                    Btn(Locale.Text("storage.cleanup"), ShowCleanup, Trash));
        }

        void SaveSettings(SettingsForm form)
        {
            int limit;
            string proxy = form.Proxy.Text.Trim();
            bool forceRange = form.ForceRange.SelectedIndex == 1;
            if (!SettingsValidation.TryParseLimit(form.Limit.Text, out limit))
            {
                Toast(Locale.Text("settings.limitError"));
                form.Limit.Focus();
                return;
            }
            if (!SettingsValidation.ValidProxy(proxy))
            {
                Toast(Locale.Text("settings.proxyError"));
                form.Proxy.Focus();
                return;
            }
            int connections = NetworkSettings.Connections[form.Connections.SelectedIndex];
            if (!SettingsValidation.ValidConnections(forceRange, connections))
            {
                Toast(Locale.Text("settings.parallelError"));
                form.Connections.Focus();
                return;
            }

            P.ForceRange = forceRange;
            P.Motion = form.Motion.SelectedIndex == 0;
            P.StartupAnimation = form.StartupAnimation.IsChecked == true;
            P.Proxy = proxy;
            P.Limit = limit;
            P.Naming = form.Naming.SelectedIndex;
            P.HttpConnections = connections;
            P.Fragments = NetworkSettings.Fragments[form.Fragments.SelectedIndex];
            P.Parallel = form.Parallel.SelectedIndex + 1;
            int language = form.Language.SelectedIndex;
            if (language >= 0 && language != Locale.Index)
                ApplyLanguage(Locale.Codes[language]);
            if (Pump())
                Toast(Locale.Text("settings.saved"));
        }

        void AddRuntimeInfo(Panel s)
        {
            var tools = Block(s, Locale.Text("runtime.title"));
            foreach (var pair in new[] { new[] { "yt-dlp", Engine.Version + Locale.Text("runtime.bundled") },
                                         new[] { "Python", Engine.Python }, new[] { "FFmpeg", Engine.FFmpeg },
                                         new[] { "Node / Deno", Engine.Node } })
            {
                var line = Add(tools, Col(122, -1, 0));
                line.Margin = M(0, 7, 0, 7);
                Add(line, T(pair[0], 13, Ink, true));
                Add(line, T(pair[1] ?? Locale.Text("runtime.missing"), 12, Muted), 1).ToolTip = pair[1];
                Add(line,
                    T(pair[1] != null ? Locale.Text("runtime.ready") : Locale.Text("runtime.absent"), 12,
                      pair[1] != null ? Green : Red),
                    2)
                    .Margin = M(10);
            }
            Add(tools, Para(Engine.Full ? Locale.Text("runtime.full") : Locale.Text("runtime.lite"), 12)).Margin =
                M(0, 5);
            Add(tools, Btn(Locale.Text("runtime.releases"), () => Launch("https://github.com/yt-dlp/yt-dlp/releases"),
                           Link, "link"))
                .HorizontalAlignment = HorizontalAlignment.Left;
        }
    }
}
