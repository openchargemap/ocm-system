using Microsoft.AspNetCore.Html;
using OCM.API.Common;
using System.Collections;
using System.Collections.Generic;
using Xunit;

namespace OCM.API.Tests
{
    /// <summary>
    /// Notification emails are HTML, so submitted values must be encoded when they are merged into the message body
    /// </summary>
    public class NotificationEncodingTests
    {
        private const string Payload = "<a href=\"https://phishing.test\">Sign in</a>";
        private const string EncodedPayload = "&lt;a href=&quot;https://phishing.test&quot;&gt;Sign in&lt;/a&gt;";

        public static IEnumerable<object[]> AllTemplates()
        {
            yield return new object[] { NotificationType.ContactUsMessage, new[] { "Name", "Email", "Comment" } };
            yield return new object[] { NotificationType.LocationSubmitted, new[] { "UserName", "MessageBody" } };
            yield return new object[] { NotificationType.LocationCommentReceived, new[] { "UserName", "MessageBody" } };
            yield return new object[] { NotificationType.FaultReport, new[] { "UserName", "MessageBody" } };
            yield return new object[] { NotificationType.SubscriptionNotification, new[] { "UserName", "SubscriptionTitle" } };
            yield return new object[] { NotificationType.PasswordReset, new[] { "Email" } };
        }

        [Theory]
        [MemberData(nameof(AllTemplates))]
        public void SubmittedValuesAreEncodedInBody(NotificationType notificationType, string[] keys)
        {
            var msgParams = new Hashtable();
            foreach (var key in keys) msgParams.Add(key, Payload);

            var notification = new NotificationManager();
            notification.PrepareNotification(notificationType, msgParams);

            Assert.DoesNotContain(Payload, notification.MessageBody);

            // each value should appear once, encoded
            Assert.Equal(keys.Length, notification.MessageBody.Split(EncodedPayload).Length - 1);
        }

        [Fact]
        public void PreparedHtmlIsNotEncodedAgain()
        {
            var notification = new NotificationManager();
            notification.PrepareNotification(NotificationType.SubscriptionNotification, new Hashtable { { "SummaryContent", new HtmlString("<ul><li>Smith &amp; Sons</li></ul>") } });

            Assert.Contains("<ul><li>Smith &amp; Sons</li></ul>", notification.MessageBody);
        }

        [Fact]
        public void SubjectIsPlainText()
        {
            var notification = new NotificationManager();
            notification.PrepareNotification(NotificationType.LocationSubmitted, new Hashtable { { "Description", "Smith & Sons" } });

            Assert.EndsWith("Smith & Sons", notification.Subject);
        }

        [Theory]
        [InlineData("Hello\r\n\r\nI have a question")]
        [InlineData("Hello\nI have a question")]
        [InlineData("Hello\rI have a question")]
        public void SubjectWithLineBreaksCanBeSent(string comment)
        {
            var notification = new NotificationManager();
            notification.PrepareNotification(NotificationType.ContactUsMessage, new Hashtable { { "Description", comment } });

            using var mail = new System.Net.Mail.MailMessage();
            mail.Subject = notification.Subject;

            Assert.EndsWith("Hello I have a question", mail.Subject);
        }
    }
}
