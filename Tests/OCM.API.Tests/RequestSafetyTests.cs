using OCM.API.Common;
using OCM.API.InputProviders;
using OCM.Core.Util;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace OCM.API.Tests
{
    public class UploadFileNameTests
    {
        [Theory]
        [InlineData("photo.jpg", ".jpg")]
        [InlineData("PHOTO.JPEG", ".jpeg")]
        [InlineData("x/../../../wwwroot/js/site.png", ".png")]
        [InlineData(@"..\..\web.gif", ".gif")]
        [InlineData("C:\\site\\app.png", ".png")]
        public void OnlyTheExtensionIsKept(string submitted, string extension)
        {
            var name = HTMLFormInputProvider.GetUploadFileName(submitted);

            Assert.Matches("^[0-9a-f]{32}\\" + extension + "$", name);
            Assert.NotEqual(name, HTMLFormInputProvider.GetUploadFileName(submitted));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("noextension")]
        [InlineData("../../site.js")]
        [InlineData("view.cshtml")]
        [InlineData("photo.png.js")]
        [InlineData("photo.tiff")]
        public void UnsupportedFilesAreRejected(string submitted)
        {
            Assert.Null(HTMLFormInputProvider.GetUploadFileName(submitted));
        }
    }

    public class PasswordResetTokenTests
    {
        private static readonly byte[] Key = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();
        private static readonly DateTimeOffset Now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        [Fact]
        public void TokenIsValidUntilItExpires()
        {
            var token = PasswordResetToken.Create(Key, 1, "hash", "session", Now);

            Assert.True(PasswordResetToken.IsValid(Key, token, 1, "hash", "session", Now));
            Assert.True(PasswordResetToken.IsValid(Key, " " + token + " ", 1, "hash", "session", Now.Add(PasswordResetToken.Lifetime)));
            Assert.False(PasswordResetToken.IsValid(Key, token, 1, "hash", "session", Now.Add(PasswordResetToken.Lifetime).AddSeconds(1)));
        }

        [Fact]
        public void TokenOnlyWorksForTheSameUserPasswordSessionAndKey()
        {
            var token = PasswordResetToken.Create(Key, 1, "hash", "session", Now);

            Assert.False(PasswordResetToken.IsValid(Key, token, 2, "hash", "session", Now));
            Assert.False(PasswordResetToken.IsValid(Key, token, 1, "new hash", "session", Now));
            Assert.False(PasswordResetToken.IsValid(Key, token, 1, "hash", "new session", Now));
            Assert.False(PasswordResetToken.IsValid(new byte[32], token, 1, "hash", "session", Now));
        }

        [Fact]
        public void ExpiryCannotBeExtended()
        {
            var token = PasswordResetToken.Create(Key, 1, "hash", "session", Now);
            var extended = Now.AddYears(1).ToUnixTimeSeconds() + "." + token.Split('.')[1];

            Assert.False(PasswordResetToken.IsValid(Key, extended, 1, "hash", "session", Now));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(".")]
        [InlineData("session")]
        [InlineData("99999999999.")]
        [InlineData("99999999999.abc")]
        [InlineData("a.b.c")]
        public void MalformedTokensAreRejected(string token)
        {
            Assert.False(PasswordResetToken.IsValid(Key, token, 1, "hash", "session", Now));
        }
    }

    public class RequestLimitTests
    {
        private static int GetMaxResults(string value)
        {
            var filter = new APIRequestParams();
            var requestParams = new NullSafeDictionary<string, string>();
            requestParams.Add("maxresults", value);
            filter.ParseParameters(filter, requestParams);
            return filter.MaxResults;
        }

        [Fact]
        public void MaxResultsIsLimited()
        {
            Assert.Equal(500, GetMaxResults("500"));
            Assert.Equal(APIRequestParams.MaxResultsLimit, GetMaxResults(APIRequestParams.MaxResultsLimit.ToString()));
            Assert.Equal(APIRequestParams.MaxResultsLimit, GetMaxResults("2000000"));
            Assert.Equal(100, GetMaxResults("not a number"));
        }

        [Fact]
        public void PolylineSearchAreaCoversTheRoute()
        {
            // 100km apart along a line of longitude, with many points in between
            var points = Enumerable.Range(0, 1001).Select(i => new LatLon { Latitude = 50 + i / 1000d, Longitude = 1 }).ToList();
            const double distanceKM = 10;

            var area = PolylineEncoder.SearchPolygonFromPolyLine(points, distanceKM).ToList();

            // the distance is converted to degrees by the search as km / 2 / 100
            const double expected = distanceKM / 2 / 100;
            Assert.InRange(area.Min(p => p.Latitude.Value), 50 - expected - 0.0015, 50 - expected + 0.0015);
            Assert.InRange(area.Max(p => p.Latitude.Value), 51 + expected - 0.0015, 51 + expected + 0.0015);
            Assert.InRange(area.Min(p => p.Longitude.Value), 1 - expected - 0.0015, 1 - expected + 0.0015);
            Assert.InRange(area.Max(p => p.Longitude.Value), 1 + expected - 0.0015, 1 + expected + 0.0015);
        }
    }
}
