namespace Streamlet
{
    public partial class Shell
    {
        void Options()
        {
            var body = Stack();
            Section(body, Locale.Text("subtitles.title"), 0);
            var sub = Add(body, Combo(new[] { Locale.Text("subtitles.none"), Locale.Text("subtitles.chinese"),
                                              Locale.Text("subtitles.english"), Locale.Text("subtitles.both"),
                                              Locale.Text("subtitles.all") },
                                      P.Sub));
            var autosub = Add(body, Tick(Locale.Text("subtitles.automatic"), P.AutoSub));
            autosub.Margin = M(0, 12);
            Add(body, Para(Locale.Text("subtitles.hint"), 12)).Margin = M(0, 6);
            Section(body, Locale.Text("options.extra"), 20);
            var cover = Add(body, Tick(Locale.Text("options.thumbnail"), P.Cover));
            var list = Add(body, Tick(Locale.Text("options.playlist"), P.Playlist));
            Add(body, Para(Locale.Text("options.hintPlaylist"), 12));
            Dialog(Locale.Text("options.title"), body,
                   Btn(Locale.Text("options.save"),
                       () =>
                       {
                           P.Sub = sub.SelectedIndex;
                           P.AutoSub = autosub.IsChecked == true;
                           P.Cover = cover.IsChecked == true;
                           P.Playlist = list.IsChecked == true;
                           ShowOptionState();
                           HideDialog();
                           if (Save())
                               Toast(Locale.Text("options.saved"));
                       },
                       null, "main"),
                   null, Locale.Text("common.cancel"));
        }
    }
}
