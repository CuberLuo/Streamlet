using System;

namespace Streamlet
{
    public partial class Shell
    {
        static string Duration(int seconds)
        {
            if (seconds <= 0)
                return "";
            return TimeSpan.FromSeconds(seconds).ToString(seconds >= 3600 ? @"h\:mm\:ss" : @"m\:ss");
        }

        static string Bytes(long n)
        {
            if (n < 1024)
                return n + " B";
            if (n < 1048576)
                return (n / 1024d).ToString("0") + " KB";
            if (n < 1073741824)
                return (n / 1048576d).ToString("0.0") + " MB";
            return (n / 1073741824d).ToString("0.00") + " GB";
        }
    }
}
