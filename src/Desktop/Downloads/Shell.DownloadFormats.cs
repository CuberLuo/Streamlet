using System;
using System.Linq;

namespace Streamlet
{
    public partial class Shell
    {
        string[] modes = { "MP4", "Auto", "MKV", "MP3", "M4A", "WAV", "FLAC", "Audio" };
        string[] labels
        {
            get {
                return new[] { Locale.Text("media.mp4"),  Locale.Text("media.original"), Locale.Text("media.mkv"),
                               Locale.Text("media.mp3"),  Locale.Text("media.m4a"),      Locale.Text("media.wav"),
                               Locale.Text("media.flac"), Locale.Text("media.auto") };
            }
        }
        int[] heights = { 0, 4320, 2160, 1440, 1080, 720, 480, 360, 240 };
        int[] rates = { 320, 256, 192, 128, 96 };
        int[] choices;

        static bool Audio(string mode)
        {
            return mode != "MP4" && mode != "MKV" && mode != "Auto";
        }

        static string Preset(Media m)
        {
            string name = m.Mode == "Auto"    ? Locale.Text("track.video")
                          : m.Mode == "Audio" ? Locale.Text("track.audio")
                                              : m.Mode;
            return name + (Audio(m.Mode) ? (m.Quality == 0 ? "" : "  ·  " + m.Quality + " kbps")
                                         : (m.State == "done" && m.Height > 0 ? "  ·  " + m.Height + "p"
                                            : m.Quality > 0                   ? "  ·  ≤ " + m.Quality + "p"
                                                                              : Locale.Text("quality.bestLabel")));
        }

        void SetQuality()
        {
            bool rate = P.Mode == "MP3";
            choices = rate ? rates : Audio(P.Mode) ? new int[] { 0 } : heights;
            quality.ItemsSource = choices
                                      .Select(q => rate            ? q + " kbps"
                                                   : Audio(P.Mode) ? Locale.Text("common.auto")
                                                   : q == 0        ? Locale.Text("quality.best")
                                                                   : Locale.Text("quality.upTo", q))
                                      .ToArray();
            quality.SelectedIndex = Array.IndexOf(choices, P.Quality) >= 0 ? Array.IndexOf(choices, P.Quality)
                                    : rate                                 ? 2
                                                                           : 0;
            quality.IsEnabled = choices.Length > 1;
            P.Quality = choices[quality.SelectedIndex];
        }
    }
}
