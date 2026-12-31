using System;

namespace Streamlet
{
    internal static class SettingsValidation
    {
        internal static bool TryParseLimit(string text, out int value)
        {
            return Int32.TryParse(text, out value) && value >= 0;
        }

        internal static bool ValidProxy(string address)
        {
            if (String.IsNullOrEmpty(address))
                return true;
            Uri server;
            if (!Uri.TryCreate(address, UriKind.Absolute, out server))
                return false;
            bool supported = server.Scheme == "http" || server.Scheme == "https" || server.Scheme == "socks5" ||
                             server.Scheme == "socks5h";
            return supported && server.UserInfo == "" && server.AbsolutePath == "/" && server.Query == "" &&
                   server.Fragment == "";
        }

        internal static bool ValidConnections(bool forceRange, int count)
        {
            return !forceRange || count >= 2;
        }
    }
}
