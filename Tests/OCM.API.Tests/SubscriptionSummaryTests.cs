using OCM.API.Common;
using OCM.API.Common.Model;
using System;
using System.Collections.Generic;
using Xunit;

namespace OCM.API.Tests
{
    /// <summary>
    /// The subscription summary is output as raw HTML on the website and in emails, so submitted values must be encoded
    /// </summary>
    public class SubscriptionSummaryTests
    {
        // the quote breaks out of the single quoted img src attribute if it is not encoded
        private const string Payload = "'><img src=x onerror=alert(1)>";

        private static ChargePoint GetPOI(string title, string addressLine)
        {
            return new ChargePoint
            {
                ID = 100,
                AddressInfo = new AddressInfo
                {
                    Title = title,
                    AddressLine1 = addressLine,
                    AddressLine2 = addressLine,
                    Town = addressLine,
                    StateOrProvince = addressLine,
                    Postcode = addressLine
                }
            };
        }

        private static string GetSummary(SubscriptionMatchCategory category, ChargePoint poi, object item)
        {
            return new UserSubscriptionManager().GetSubscriptionMatchHTMLSummary(new SubscriptionMatchGroup
            {
                SubscriptionMatches = new List<SubscriptionMatch>
                {
                    new SubscriptionMatch
                    {
                        Category = category,
                        Description = "Matches",
                        ItemList = new List<SubscriptionMatchItem> { new SubscriptionMatchItem { POI = poi, Item = item } }
                    }
                }
            });
        }

        private static object GetItem(SubscriptionMatchCategory category)
        {
            switch (category)
            {
                case SubscriptionMatchCategory.ChargingRequestEmergency:
                case SubscriptionMatchCategory.ChargingRequestGeneral:
                    return new Core.Data.UserChargingRequest
                    {
                        Comment = Payload,
                        User = new Core.Data.User { Username = Payload }
                    };

                case SubscriptionMatchCategory.EditedPOI:
                case SubscriptionMatchCategory.UpdatedPOI:
                    return new Core.Data.EditQueueItem();

                case SubscriptionMatchCategory.NewComment:
                    return new UserComment
                    {
                        UserName = Payload,
                        Comment = Payload,
                        CommentType = new UserCommentType { Title = Payload },
                        CheckinStatusType = new CheckinStatusType { Title = Payload }
                    };

                case SubscriptionMatchCategory.NewMediaUpload:
                    return new MediaItem
                    {
                        User = new User { Username = Payload },
                        Comment = Payload,
                        ItemThumbnailURL = Payload
                    };

                default:
                    return null;
            }
        }

        public static IEnumerable<object[]> AllCategories()
        {
            foreach (var category in Enum.GetValues<SubscriptionMatchCategory>())
            {
                yield return new object[] { category };
            }
        }

        [Theory]
        [MemberData(nameof(AllCategories))]
        public void SubmittedValuesAreEncoded(SubscriptionMatchCategory category)
        {
            var html = GetSummary(category, GetPOI(Payload, Payload), GetItem(category));

            Assert.DoesNotContain("<img src=x", html);
            Assert.DoesNotContain("'>&lt;img", html);
            Assert.Contains("&#39;&gt;&lt;img src=x onerror=alert(1)&gt;", html);
        }

        [Fact]
        public void SummaryMarkupIsPreserved()
        {
            var html = GetSummary(SubscriptionMatchCategory.EditedPOI, GetPOI("Smith & Sons", "1 High Street"), new Core.Data.EditQueueItem());

            Assert.Contains("<li>OCM-100: Smith &amp; Sons : 1 High Street, ", html);
            Assert.Contains("<a href='https://openchargemap.org/poi/details/100'>View POI Details</a></li>", html);
        }
    }
}
