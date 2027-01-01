using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Streamlet
{
    public partial class Shell
    {
        Action applyPendingSettings;

        Grid Setting(Panel host, string title, string sub, FrameworkElement field)
        {
            var g = Add(host, Col(-1, 0));
            g.Margin = M(0, 7, 0, 11);
            var label = T(title, 14, Ink, true);
            if (String.IsNullOrEmpty(sub))
                Add(g, label);
            else
            {
                var s = Add(g, Stack());
                Add(s, label);
                Add(s, Para(sub, 12)).Margin = M(0, 4, 14);
            }
            Add(g, field, 1).VerticalAlignment = VerticalAlignment.Center;
            return g;
        }

        void ShowSettings()
        {
            var g = Add(main, Rows(0, -1));
            Add(g, T(Locale.Text("settings.title"), 17, Ink, true));
            var s = Stack();
            Add(g, Scroll(s), 0, 1).Margin = M(0, 6);
            AddStorageAndLanguage(s);
            AddNetworkSettings(s);
            AddAppearanceSettings(s);
            AddRuntimeInfo(s);
        }

        void AddStorageAndLanguage(Panel s)
        {
            var appearance = Block(s, Locale.Text("settings.displayLanguage"));
            var language = Combo(Locale.Names, Locale.Index, 210);
            AutomationPropertiesName(language, Locale.Text("settings.displayLanguage"));
            Setting(appearance, Locale.Text("settings.language"), "", language).Margin = M(0, 9, 0, 9);
            language.SelectionChanged += (sender, args) =>
            {
                int index = language.SelectedIndex;
                if (index >= 0 && index != Locale.Index)
                {
                    ApplyLanguage(Locale.Codes[index]);
                    Save();
                }
            };

            var paths = Block(s, Locale.Text("settings.storage"));
            var row = Add(paths, Col(-1, 0));
            dir = Add(row, T("", 13));
            dir.Margin = M(0, 0, 18);
            UpdateFolder();
            Add(row, Btn(Locale.Text("settings.folder"), Pick, Folder), 1);
            Add(paths, Para(Locale.Text("settings.folderHint"), 12)).Margin = M(0, 4, 0, 9);
            var naming =
                Combo(new[] { Locale.Text("names.title"), Locale.Text("names.author"), Locale.Text("names.date") },
                      P.Naming, 196);
            AutomationPropertiesName(naming, Locale.Text("settings.filename"));
            Setting(paths, Locale.Text("settings.filename"), Locale.Text("settings.filenameHint"), naming);
            naming.SelectionChanged += (sender, args) =>
            {
                if (naming.SelectedIndex >= 0)
                {
                    P.Naming = naming.SelectedIndex;
                    Save();
                }
            };
        }

        void AddNetworkSettings(Panel s)
        {
            var net = Block(s, Locale.Text("settings.network"));
            var parallel = Combo(new[] { Locale.Text("tasks.one"), Locale.Text("tasks.two"), Locale.Text("tasks.three"),
                                         Locale.Text("tasks.four") },
                                 P.Parallel - 1, 196);
            AutomationPropertiesName(parallel, Locale.Text("settings.concurrent"));
            Setting(net, Locale.Text("settings.concurrent"), Locale.Text("settings.concurrentHint"), parallel);
            var limits = NetworkSettings.Connections;
            var connections = Combo(
                limits.Select(x => x == 1 ? Locale.Text("parts.single") : Locale.Text("settings.connectionCount", x))
                    .ToArray(),
                Array.IndexOf(limits, P.HttpConnections), 196);
            AutomationPropertiesName(connections, Locale.Text("settings.connections"));
            Setting(net, Locale.Text("settings.connections"), Locale.Text("settings.connectionsHint"), connections);
            var nums = NetworkSettings.Fragments;
            var fragments = Combo(
                nums.Select(x => x == 1 ? Locale.Text("settings.oneSegment") : x + Locale.Text("settings.segments"))
                    .ToArray(),
                Array.IndexOf(nums, P.Fragments), 196);
            AutomationPropertiesName(fragments, Locale.Text("settings.parallel"));
            Setting(net, Locale.Text("settings.parallel"), Locale.Text("settings.parallelHint"), fragments);
            var force =
                Combo(new[] { Locale.Text("range.auto"), Locale.Text("range.force") }, P.ForceRange ? 1 : 0, 196);
            AutomationPropertiesName(force, Locale.Text("settings.http"));
            force.IsEnabled = SettingsValidation.ValidConnections(true, P.HttpConnections);
            Setting(net, Locale.Text("settings.http"), Locale.Text("settings.httpHint"), force);

            parallel.SelectionChanged += (sender, args) =>
            {
                if (parallel.SelectedIndex < 0)
                    return;
                P.Parallel = parallel.SelectedIndex + 1;
                Pump();
            };
            connections.SelectionChanged += (sender, args) =>
            {
                if (connections.SelectedIndex < 0)
                    return;
                P.HttpConnections = limits[connections.SelectedIndex];
                force.IsEnabled = SettingsValidation.ValidConnections(true, P.HttpConnections);
                if (!force.IsEnabled)
                {
                    P.ForceRange = false;
                    force.SelectedIndex = 0;
                }
                Save();
            };
            fragments.SelectionChanged += (sender, args) =>
            {
                if (fragments.SelectedIndex < 0)
                    return;
                P.Fragments = nums[fragments.SelectedIndex];
                Save();
            };
            force.SelectionChanged += (sender, args) =>
            {
                if (force.SelectedIndex < 0 || !force.IsEnabled)
                    return;
                P.ForceRange = force.SelectedIndex == 1;
                Save();
            };

            var limit = new TextBox { Text = P.Limit.ToString(), Width = 196, Height = 36 };
            var proxy = new TextBox { Text = P.Proxy, Width = 235, Height = 36 };
            var applyLimit = AddTextSetting(net, Locale.Text("settings.limit"), Locale.Text("settings.limitHint"),
                                            limit, Locale.Text("settings.limitError"),
                                            text =>
                                            {
                                                int value;
                                                if (!SettingsValidation.TryParseLimit(text, out value))
                                                    return false;
                                                if (value != P.Limit)
                                                {
                                                    P.Limit = value;
                                                    Save();
                                                }
                                                return true;
                                            });
            var applyProxy = AddTextSetting(net, Locale.Text("settings.proxy"), Locale.Text("settings.proxyHint"),
                                            proxy, Locale.Text("settings.proxyError"),
                                            text =>
                                            {
                                                string value = text.Trim();
                                                if (!SettingsValidation.ValidProxy(value))
                                                    return false;
                                                if (value != P.Proxy)
                                                {
                                                    P.Proxy = value;
                                                    Save();
                                                }
                                                return true;
                                            });
            applyPendingSettings = applyLimit + applyProxy;
        }

        Action AddTextSetting(Panel host, string title, string hint, TextBox box, string errorText,
                              Func<string, bool> apply)
        {
            var cell = Stack();
            Add(cell, box);
            AutomationPropertiesName(box, title);
            var error = Add(cell, Para(errorText, 12, Red));
            error.MaxWidth = box.Width;
            error.Margin = M(0, 4);
            error.Visibility = Visibility.Collapsed;
            Setting(host, title, hint, cell);

            // Wait for the user to finish typing a port or a speed before using it for new tasks.
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            Action commit = () =>
            {
                if (!timer.IsEnabled)
                    return;
                timer.Stop();
                error.Visibility = apply(box.Text) ? Visibility.Collapsed : Visibility.Visible;
            };
            timer.Tick += (sender, args) => commit();
            box.LostKeyboardFocus += (sender, args) => commit();
            box.TextChanged += (sender, args) =>
            {
                timer.Stop();
                timer.Start();
            };
            return commit;
        }

        void ApplyPendingSettings()
        {
            var apply = applyPendingSettings;
            applyPendingSettings = null;
            if (apply != null)
                apply();
        }

        void AddAppearanceSettings(Panel s)
        {
            var misc = Block(s, Locale.Text("settings.appearance"));
            var startup = Tick(Locale.Text("startup.enable"), P.StartupAnimation);
            AutomationPropertiesName(startup, Locale.Text("startup.title"));
            Setting(misc, Locale.Text("startup.title"), Locale.Text("startup.hint"), startup);
            RoutedEventHandler applyStartup = (sender, args) =>
            {
                P.StartupAnimation = startup.IsChecked == true;
                Save();
            };
            startup.Checked += applyStartup;
            startup.Unchecked += applyStartup;
            Setting(misc, Locale.Text("settings.temporary"), Locale.Text("settings.cleanupHint"),
                    Btn(Locale.Text("storage.cleanup"), ShowCleanup, Trash));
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
        }
    }
}
