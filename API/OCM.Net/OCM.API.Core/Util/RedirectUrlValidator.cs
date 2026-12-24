using System;
using System.Linq;

namespace OCM.Core.Util
{
    /// <summary>
    /// Decides whether a client supplied url can be redirected to, so that links to this site can't be used to send users to other sites
    /// </summary>
    public static class RedirectUrlValidator
    {
        // includes subdomains, e.g. the app at map.openchargemap.io returns to itself after sign in
        private static readonly string[] TrustedDomains = { "openchargemap.org", "openchargemap.io" };

        /// <summary>
        /// True if the url is a path on this site, or an absolute http/https url for this site or another Open Charge Map site
        /// </summary>
        /// <param name="url"></param>
        /// <param name="currentHost">Host (and port, if any) of the current request</param>
        /// <returns></returns>
        public static bool IsAllowed(string url, string currentHost)
        {
            if (string.IsNullOrEmpty(url)) return false;

            // browsers ignore some control characters and treat \ as /, so could see a different host to the one checked here
            if (url.Any(c => char.IsControl(c) || char.IsWhiteSpace(c) || c == '\\')) return false;

            // local path, but not a protocol relative url such as //example.com
            if (url[0] == '/') return url.Length == 1 || url[1] != '/';

            if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) return false;

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || !string.IsNullOrEmpty(uri.UserInfo)) return false;

            if (!string.IsNullOrEmpty(currentHost) && string.Equals(uri.Authority, currentHost, StringComparison.OrdinalIgnoreCase)) return true;

            return uri.IsDefaultPort && TrustedDomains.Any(d =>
                uri.Host.Equals(d, StringComparison.OrdinalIgnoreCase)
                || uri.Host.EndsWith("." + d, StringComparison.OrdinalIgnoreCase));
        }
    }
}
