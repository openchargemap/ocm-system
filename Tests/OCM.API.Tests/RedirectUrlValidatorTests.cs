using OCM.Core.Util;
using Xunit;

namespace OCM.API.Tests
{
    /// <summary>
    /// Sign in returns users to a client supplied url, which must stay within Open Charge Map
    /// </summary>
    public class RedirectUrlValidatorTests
    {
        [Theory]
        [InlineData("/")]
        [InlineData("/poi/details/100?a=1#comments")]
        [InlineData("/poi/details/100?next=https://example.com")]
        [InlineData("https://openchargemap.org/poi/details/100")]
        [InlineData("http://openchargemap.org/")]
        [InlineData("https://map.openchargemap.io")]
        [InlineData("https://MAP.OpenChargeMap.io/")]
        [InlineData("http://localhost:5000/profile")]
        public void OwnUrlsAreAllowed(string url)
        {
            Assert.True(RedirectUrlValidator.IsAllowed(url, "localhost:5000"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("https://example.com")]
        [InlineData("//example.com")]
        [InlineData("///example.com")]
        [InlineData("/\\example.com")]
        [InlineData("\\\\example.com")]
        [InlineData("/\t/example.com")]
        [InlineData("/\r\n/example.com")]
        [InlineData(" https://example.com")]
        [InlineData("https:example.com")]
        [InlineData("https:/example.com")]
        [InlineData("https:///example.com")]
        [InlineData("https://openchargemap.org.example.com")]
        [InlineData("https://notopenchargemap.org")]
        [InlineData("https://openchargemap.org@example.com")]
        [InlineData("https://openchargemap.org:pw@example.com")]
        [InlineData("https://example.com\\.openchargemap.org")]
        [InlineData("https://example.com#.openchargemap.org")]
        [InlineData("https://example.com?.openchargemap.org")]
        [InlineData("https://example.com/.openchargemap.org")]
        [InlineData("https://openchargemap.org:8443/")]
        [InlineData("http://localhost:6000/")]
        [InlineData("javascript:alert(1)")]
        [InlineData("data:text/html,test")]
        [InlineData("ftp://openchargemap.org/")]
        [InlineData("example.com")]
        public void OtherUrlsAreRejected(string url)
        {
            Assert.False(RedirectUrlValidator.IsAllowed(url, "localhost:5000"));
        }

        [Fact]
        public void MissingCurrentHostOnlyAllowsKnownSites()
        {
            Assert.True(RedirectUrlValidator.IsAllowed("https://openchargemap.org/", null));
            Assert.False(RedirectUrlValidator.IsAllowed("http://localhost:5000/", null));
        }
    }
}
