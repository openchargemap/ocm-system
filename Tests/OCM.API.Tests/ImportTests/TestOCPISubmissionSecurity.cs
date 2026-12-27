using OCM.Import.Misc;
using OCM.Import.Providers.OCPI;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading.Tasks;
using Xunit;

namespace OCM.API.Tests.ImportTests
{
    /// <summary>
    /// Covers data sharing agreements submitted to probe the site: names used as file paths or markup, and feed
    /// urls which make the server request internal addresses.
    /// </summary>
    public class TestOCPISubmissionSecurity
    {
        private const string TraversalName = "a/../../../app/wwwroot/i40947m";
        private const string MarkupName = "i41303\"><img src=x onerror=\"window.__i41303=1\">";

        [Theory]
        [InlineData(TraversalName)]
        [InlineData(MarkupName)]
        [InlineData(@"a\..\..\web")]
        [InlineData("a..b")]
        [InlineData("C:evil")]
        [InlineData("line\nbreak")]
        [InlineData("trailing\n")]
        [InlineData("...")]
        [InlineData("")]
        [InlineData(null)]
        public void ProviderName_RefusesPathsAndMarkup(string name)
        {
            Assert.NotNull(OCPISubmissionRules.GetProviderNameError(name));
        }

        [Theory]
        [InlineData("My Charging Network")]
        [InlineData("lakd.lt")]
        [InlineData("punkt-e")]
        [InlineData("E.ON Drive & Co (UK)")]
        [InlineData("Électricité d'Été")]
        [InlineData("Зарядка 24")]
        public void ProviderName_AllowsOrdinaryNames(string name)
        {
            Assert.Null(OCPISubmissionRules.GetProviderNameError(name));
        }

        [Fact]
        public void CompanyName_AllowsSlashButNotPathsOrMarkup()
        {
            Assert.Null(OCPISubmissionRules.GetNameError("Company name", "Clever A/S"));
            Assert.NotNull(OCPISubmissionRules.GetNameError("Company name", TraversalName));
            Assert.NotNull(OCPISubmissionRules.GetNameError("Company name", MarkupName));
        }

        [Theory]
        [InlineData("http://43.224.224.53:18080/i40947/ocpi")]
        [InlineData("https://openchargemap.org/")]
        [InlineData("https://api.openchargemap.io/v3/poi")]
        [InlineData("http://localhost/ocpi")]
        [InlineData("http://2130706433/ocpi")]
        [InlineData("http://[::1]/ocpi")]
        [InlineData("http://db/ocpi")]
        [InlineData("http://metadata.google.internal/ocpi")]
        [InlineData("https://user:pass@feeds.somecpo.com/ocpi")]
        [InlineData("file:///etc/passwd")]
        [InlineData("ftp://feeds.somecpo.com/ocpi")]
        [InlineData("https://example.org/")]
        [InlineData(null)]
        public void FeedUrl_RefusesUnidentifiableOrInternalHosts(string url)
        {
            Assert.NotNull(OCPISubmissionRules.GetFeedUrlError(url));
        }

        [Theory]
        [InlineData("https://feeds.somecpo.com/ocpi/2.2.1/locations")]
        [InlineData("http://ocpi.somecpo.co.uk:8080/versions")]
        public void FeedUrl_AllowsPublicDomains(string url)
        {
            Assert.Null(OCPISubmissionRules.GetFeedUrlError(url));
        }

        [Fact]
        public void PlaceholderContactDetailsAreRefused()
        {
            Assert.NotNull(OCPISubmissionRules.GetWebsiteUrlError("https://example.org/"));
            Assert.NotNull(OCPISubmissionRules.GetContactEmailError("i41116@example.org"));
            Assert.Null(OCPISubmissionRules.GetWebsiteUrlError(null));
            Assert.Null(OCPISubmissionRules.GetContactEmailError("data@somecpo.com"));
        }

        [Theory]
        [InlineData(TraversalName)]
        [InlineData(MarkupName)]
        [InlineData(@"..\..\appsettings")]
        public void ImportFiles_StayInsideTheirFolder(string name)
        {
            var folder = Path.Combine(Path.GetTempPath(), "ocm-import");

            foreach (var fileName in new[] { "cache_" + name + ".dat", "processed_" + name + ".json", name + ".csv" })
            {
                var path = Path.GetFullPath(ImportFilePath.Build(folder, fileName));

                Assert.Equal(Path.GetFullPath(folder), Path.GetDirectoryName(path));
            }
        }

        [Theory]
        [InlineData(TraversalName, "ok")]
        [InlineData("ok", TraversalName)]
        [InlineData(MarkupName, "ok")]
        public void StoredConfigWithUnsafeNames_CannotBeImported(string providerName, string outputNamePrefix)
        {
            var config = new OCPIProviderConfiguration
            {
                ProviderName = providerName,
                OutputNamePrefix = outputNamePrefix,
                DataProviderId = 165,
                LocationsEndpointUrl = "https://feeds.somecpo.com/ocpi"
            };

            Assert.NotEmpty(OCPIProviderLoader.GetConfigurationErrors(config));

            var loader = new OCPIProviderLoader();
            Assert.True(loader.LoadFromJson(Newtonsoft.Json.JsonConvert.SerializeObject(config)));
            Assert.Empty(loader.CreateProviders(enabledOnly: false));
        }

        [Theory]
        [InlineData("lakd.lt")]
        [InlineData("go-evio")]
        [InlineData("e.on-&-co-(uk)")]
        public void StoredConfigWithOrdinaryNames_IsStillUsable(string providerName)
        {
            Assert.Empty(OCPIProviderLoader.GetConfigurationErrors(new OCPIProviderConfiguration
            {
                ProviderName = providerName,
                DataProviderId = 1,
                LocationsEndpointUrl = "https://feeds.somecpo.com/ocpi"
            }));
        }

        [Theory]
        [InlineData("127.0.0.1")]
        [InlineData("0.0.0.0")]
        [InlineData("10.1.2.3")]
        [InlineData("172.17.0.2")]
        [InlineData("192.168.1.1")]
        [InlineData("100.64.0.1")]
        [InlineData("169.254.169.254")]
        [InlineData("168.63.129.16")]
        [InlineData("255.255.255.255")]
        [InlineData("::1")]
        [InlineData("::")]
        [InlineData("fe80::1")]
        [InlineData("fd00:ec2::254")]
        [InlineData("::ffff:127.0.0.1")]
        [InlineData("::ffff:169.254.169.254")]
        [InlineData("64:ff9b::a9fe:a9fe")]
        [InlineData("2002:7f00:1::")]
        public void InternalAddressesAreNotPublic(string address)
        {
            Assert.False(PublicNetworkHttpHandler.IsPublicAddress(IPAddress.Parse(address)));
        }

        [Theory]
        [InlineData("8.8.8.8")]
        [InlineData("172.32.0.1")]
        [InlineData("2606:4700:4700::1111")]
        public void InternetAddressesArePublic(string address)
        {
            Assert.True(PublicNetworkHttpHandler.IsPublicAddress(IPAddress.Parse(address)));
        }

        [Theory]
        [InlineData("127.0.0.1")]
        [InlineData("localhost")]
        public async Task FeedRequests_NeverConnectToThisMachine(string host)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();

            try
            {
                var port = ((IPEndPoint)listener.LocalEndpoint).Port;
                using var client = new HttpClient(PublicNetworkHttpHandler.Create());

                var error = await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync($"http://{host}:{port}/"));

                Assert.Contains("not a public internet address", error.ToString());
                Assert.False(listener.Pending());
            }
            finally
            {
                listener.Stop();
            }
        }

        [Fact]
        public void SubmittedCredentialName_CannotMatchAnotherProvider()
        {
            // the agreement ID is appended when a submission is stored
            Assert.Equal("OCPI-EVIO-264", OCPICredentialNaming.BuildCredentialKey("evio 264"));
            Assert.Equal("OCPI-264", OCPICredentialNaming.BuildCredentialKey("Зарядка 264"));
        }
    }
}
