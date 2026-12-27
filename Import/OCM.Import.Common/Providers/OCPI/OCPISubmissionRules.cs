using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace OCM.Import.Providers.OCPI
{
    /// <summary>
    /// Rules for the details a user can submit with a data sharing agreement. Each check returns the reason a
    /// value is refused, or null when it is acceptable.
    /// </summary>
    public static class OCPISubmissionRules
    {
        public const int MaxNameLength = 100;
        public const int MaxUrlLength = 500;

        // letters and digits in any language, plus the punctuation found in ordinary organisation names
        private static readonly Regex ProviderNamePattern = new Regex(@"^[\p{L}\p{M}\p{N} .,\-_&'’()+]+\z", RegexOptions.CultureInvariant);

        private static readonly Regex HeaderNamePattern = new Regex(@"^[A-Za-z0-9_\-]{1,64}\z", RegexOptions.CultureInvariant);

        // reserved for documentation, testing or private networks, so never a real organisation or feed
        private static readonly string[] UnusableDomains =
        {
            "example.com", "example.net", "example.org", "example", "test", "invalid", "localhost", "local", "internal", "lan", "home.arpa"
        };

        private static readonly string[] OwnDomains = { "openchargemap.org", "openchargemap.io" };

        /// <summary>
        /// The provider name becomes the data provider title, credential name and import file names.
        /// </summary>
        public static string GetProviderNameError(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return "Provider name is required.";
            }

            if (name.Length > MaxNameLength)
            {
                return $"Provider name must be {MaxNameLength} characters or fewer.";
            }

            if (!ProviderNamePattern.IsMatch(name) || name.Contains("..", StringComparison.Ordinal) || !name.Any(char.IsLetterOrDigit))
            {
                return "Provider name can only contain letters, numbers, spaces and . , - _ & ' ( ) +";
            }

            return null;
        }

        /// <summary>
        /// Company and representative names allow more punctuation, such as "Company A/S", but not markup or paths.
        /// </summary>
        public static string GetNameError(string label, string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return $"{label} is required.";
            }

            if (name.Length > MaxNameLength)
            {
                return $"{label} must be {MaxNameLength} characters or fewer.";
            }

            if (name.Any(c => char.IsControl(c) || c == '<' || c == '>' || c == '\\')
                || name.Contains("../", StringComparison.Ordinal)
                || !name.Any(char.IsLetterOrDigit))
            {
                return $"{label} contains characters which are not allowed.";
            }

            return null;
        }

        public static string GetFeedUrlError(string url)
        {
            var error = GetUrlError("Feed URL", url, out var host);
            if (error != null)
            {
                return error;
            }

            return IsInDomain(host, OwnDomains) ? "Feed URL must be your own data feed." : null;
        }

        public static string GetWebsiteUrlError(string url)
        {
            // optional
            return string.IsNullOrWhiteSpace(url) ? null : GetUrlError("Website URL", url, out _);
        }

        public static string GetContactEmailError(string email)
        {
            var domain = email?.Split('@').Last().Trim();

            return string.IsNullOrEmpty(domain) || IsInDomain(domain, UnusableDomains)
                ? "Contact email must be a real address we can reply to."
                : null;
        }

        public static string GetAuthHeaderKeyError(string headerKey)
        {
            // optional
            return string.IsNullOrWhiteSpace(headerKey) || HeaderNamePattern.IsMatch(headerKey.Trim())
                ? null
                : "Authorization header key can only contain letters, numbers, - and _";
        }

        private static string GetUrlError(string label, string url, out string host)
        {
            host = null;

            if (string.IsNullOrWhiteSpace(url)
                || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                return $"{label} must be a valid http or https URL.";
            }

            if (url.Length > MaxUrlLength)
            {
                return $"{label} must be {MaxUrlLength} characters or fewer.";
            }

            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                return $"{label} must not include a username or password.";
            }

            host = uri.IdnHost.TrimEnd('.');

            // an organisation can be identified by its domain name, but not by a bare IP address
            if (uri.HostNameType != UriHostNameType.Dns || !host.Contains('.') || IsInDomain(host, UnusableDomains))
            {
                return $"{label} must use the public domain name of your organisation or its feed host.";
            }

            return null;
        }

        private static bool IsInDomain(string host, string[] domains)
        {
            host = host.TrimEnd('.');

            return domains.Any(domain =>
                host.Equals(domain, StringComparison.OrdinalIgnoreCase)
                || host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase));
        }
    }
}
