using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Streamlet
{
    internal static class LinkParser
    {
        internal static List<string> Parse(string input, out string errorKey)
        {
            if (String.IsNullOrEmpty(input))
            {
                errorKey = "input.missing";
                return null;
            }
            if (input.Length > 1048576)
            {
                errorKey = "input.tooLong";
                return null;
            }
            var links =
                Regex.Split(input.Trim(), @"\s+").Where(s => s.Length > 0).Distinct(StringComparer.Ordinal).ToList();
            if (links.Count == 0)
                errorKey = "input.missing";
            else if (links.Count > 100)
                errorKey = "input.limit";
            else if (links.Any(link => !Valid(link)))
                errorKey = "input.invalid";
            else
                errorKey = null;
            return errorKey == null ? links : null;
        }

        internal static bool Valid(string link)
        {
            Uri uri;
            return Uri.TryCreate(link, UriKind.Absolute, out uri) && (uri.Scheme == "http" || uri.Scheme == "https") &&
                   !String.IsNullOrEmpty(uri.Host) && String.IsNullOrEmpty(uri.UserInfo) && link.Length < 8192;
        }
    }
}
