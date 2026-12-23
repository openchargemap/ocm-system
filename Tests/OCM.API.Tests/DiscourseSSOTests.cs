using Microsoft.AspNetCore.WebUtilities;
using OCM.Core.Util;
using System;
using System.Linq;
using System.Text;
using Xunit;

namespace OCM.API.Tests
{
    public class DiscourseSSOTests
    {
        private const string Secret = "test-secret";

        /// <summary>
        /// Read the signed query the way Discourse does: URL-decode, verify the signature, then parse the payload
        /// </summary>
        private static System.Collections.Generic.Dictionary<string, Microsoft.Extensions.Primitives.StringValues> Receive(string signedQuery)
        {
            var query = QueryHelpers.ParseQuery(signedQuery);
            var sso = query["sso"].ToString();

            Assert.Equal(DiscourseSSO.ComputeSignature(Secret, sso), query["sig"].ToString());

            return QueryHelpers.ParseQuery(Encoding.UTF8.GetString(Convert.FromBase64String(sso)));
        }

        [Theory]
        [InlineData("a1@lab.test", "eve&admin=true&require_activation=x")]
        [InlineData("member@forum.test&z=", "eve&require_activation=x")]
        [InlineData("a1@lab.test", "eve&external_id=1&email=member@forum.test")]
        [InlineData("a1@lab.test", "eve%26admin%3Dtrue")]
        [InlineData("a1@lab.test", "eve;admin=true#+\r\n")]
        [InlineData("a+tag@lab.test", "Zo\u00eb ~\u5145\u7535~ >>>")]
        [InlineData("a1@lab.test", "")]
        [InlineData(null, null)]
        public void UserValuesCannotAddOrChangeFields(string email, string username)
        {
            var fields = Receive(DiscourseSSO.CreateSignedQuery(Secret, "nonce1", 3, email, username));

            Assert.Equal(new[] { "email", "external_id", "nonce", "require_activation", "username" }, fields.Keys.OrderBy(k => k, StringComparer.Ordinal));
            Assert.Equal("nonce1", fields["nonce"].Single());
            Assert.Equal("true", fields["require_activation"].Single());
            Assert.Equal("3", fields["external_id"].Single());
            Assert.Equal(email ?? "", fields["email"].Single());
            Assert.Equal(username ?? "", fields["username"].Single());
        }

        [Fact]
        public void SignatureSurvivesPlusInBase64()
        {
            // a "+" which is not URL-encoded arrives as a space and invalidates the signature
            var signedQueries = Enumerable.Range(0, 3)
                .Select(i => DiscourseSSO.CreateSignedQuery(Secret, "n", 3, "a1@lab.test", new string('x', i) + "~~~"))
                .ToList();

            Assert.Contains(signedQueries, q => q.Contains("%2B"));
            Assert.All(signedQueries, q => Receive(q));
        }

        [Fact]
        public void SignatureMatchesKnownHmacSha256Vector()
        {
            Assert.Equal("f7bc83f430538424b13298e6aa6fb143ef4d59a14946175997479dbc2d1a3cd8",
                DiscourseSSO.ComputeSignature("key", "The quick brown fox jumps over the lazy dog"));
        }

        [Theory]
        [InlineData("user@example.com", true)]
        [InlineData("first.last+tag@mail.example.co.uk", true)]
        [InlineData("o'brien&sons@example.com", true)]
        [InlineData("user@b\u00fccher.example", true)]
        [InlineData("member@forum.test&z=", false)]
        [InlineData("member@forum.test&admin=true", false)]
        [InlineData("member@forum.test\n", false)]
        [InlineData("member@forum.test ", false)]
        [InlineData("a@b@example.com", false)]
        [InlineData("user@localhost", false)]
        [InlineData("not an email", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void EmailAddressFormatIsChecked(string email, bool expected)
        {
            Assert.Equal(expected, SecurityHelper.IsValidEmailAddress(email));
        }
    }
}
