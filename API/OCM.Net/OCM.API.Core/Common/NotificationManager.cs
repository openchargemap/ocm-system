using Microsoft.AspNetCore.Html;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Text.RegularExpressions;

namespace OCM.API.Common
{
    public enum NotificationType
    {
        LocationSubmitted = 10,
        LocationCommentReceived = 20,
        ContactUsMessage = 200,
        SubscriptionNotification = 300,
        PasswordReset = 400,
        FaultReport = 1000
    }

    public class NotificationSetting
    {
        public NotificationType NotificationType { get; set; }

        public string Subject { get; set; }

        public string TemplateFile { get; set; }
    }

    /// <summary>
    /// Summary description for NotificationManager
    /// </summary>
    public class NotificationManager
    {
        public string MessageBody { get; set; }

        public string Subject { get; set; }

        public bool SendViaAPI { get; set; }

        private List<NotificationSetting> Settings { get; set; }

        public string TemplateFolderPath { get; set; }

        public NotificationManager()
        {
            SendViaAPI = false;
            Settings = new List<NotificationSetting>();
            //load notification settings
            try
            {
                SendViaAPI = bool.Parse(ConfigurationManager.AppSettings["Notifications_SendViaAPI"]);

                string[] configVals = ConfigurationManager.AppSettings["NotificationSetting_ContactUs"].ToString().Split(';');
                Settings.Add(new NotificationSetting
                {
                    NotificationType = NotificationType.ContactUsMessage,
                    TemplateFile = configVals[0],
                    Subject = configVals[1]
                });

                configVals = ConfigurationManager.AppSettings["NotificationSetting_LocationSubmitted"].ToString().Split(';');
                Settings.Add(new NotificationSetting
                {
                    NotificationType = NotificationType.LocationSubmitted,
                    TemplateFile = configVals[0],
                    Subject = configVals[1]
                });

                configVals = ConfigurationManager.AppSettings["NotificationSetting_LocationCommentReceived"].ToString().Split(';');
                Settings.Add(new NotificationSetting
                {
                    NotificationType = NotificationType.LocationCommentReceived,
                    TemplateFile = configVals[0],
                    Subject = configVals[1]
                });

                configVals = ConfigurationManager.AppSettings["NotificationSetting_FaultReport"].ToString().Split(';');
                Settings.Add(new NotificationSetting
                {
                    NotificationType = NotificationType.FaultReport,
                    TemplateFile = configVals[0],
                    Subject = configVals[1]
                });

                configVals = ConfigurationManager.AppSettings["NotificationSetting_SubscriptionNotification"].ToString().Split(';');
                Settings.Add(new NotificationSetting
                {
                    NotificationType = NotificationType.SubscriptionNotification,
                    TemplateFile = configVals[0],
                    Subject = configVals[1]
                });

                configVals = ConfigurationManager.AppSettings["NotificationSetting_PasswordReset"].ToString().Split(';');
                Settings.Add(new NotificationSetting
                {
                    NotificationType = NotificationType.PasswordReset,
                    TemplateFile = configVals[0],
                    Subject = configVals[1]
                });
            }
            catch (Exception)
            {
                ; ; //failed to load notification settings
            }
        }

        private string GetAppPath()
        {
            // http://codebuckets.com/2017/10/19/getting-the-root-directory-path-for-net-core-applications/
            var exePath = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);

            return exePath.Replace("file:\\", "");
        }

        /// <summary>
        /// Prepare the subject and HTML message body for a notification
        /// </summary>
        /// <param name="notificationType"></param>
        /// <param name="templateParams">Values for the template placeholders. Values are HTML encoded in the message body
        /// unless supplied as IHtmlContent (e.g. HtmlString), which should only be used where user submitted content is already encoded.</param>
        public void PrepareNotification(NotificationType notificationType, Hashtable templateParams)
        {
            string templateFolder = "";

            if (this.TemplateFolderPath != null)
            {
                templateFolder = this.TemplateFolderPath;
            }
            else
            {
                templateFolder = Path.Join(GetAppPath(), "Templates", "Notifications");
            }
            string BaseTemplate = System.IO.File.ReadAllText(Path.Join(templateFolder, "BaseTemplate.htm"));

            MessageBody = BaseTemplate;

            var notificationSettings = Settings.FirstOrDefault(s => s.NotificationType == notificationType);

            if (notificationSettings != null)
            {
                //load message template and replace template placeholder keys with param values
                string messageTemplate = System.IO.File.ReadAllText(Path.Join(templateFolder, notificationSettings.TemplateFile));
                this.Subject = notificationSettings.Subject;
                MessageBody = MessageBody.Replace("{MessageBody}", messageTemplate);

                if (templateParams != null)
                {
                    foreach (string key in templateParams.Keys)
                    {
                        if (templateParams[key] != null)
                        {
                            Subject = Subject.Replace("{" + key + "}", templateParams[key].ToString());

                            string bodyValue = templateParams[key] is IHtmlContent ? templateParams[key].ToString() : WebUtility.HtmlEncode(templateParams[key].ToString());
                            MessageBody = MessageBody.Replace("{" + key + "}", bodyValue);
                        }
                    }
                }

                // MailMessage rejects subjects containing line breaks, which submitted values such as comments can include
                Subject = Regex.Replace(Subject, @"[\r\n]+", " ");
            }
            else
            {
                MessageBody = MessageBody.Replace("{MessageBody}", "");
            }
        }

        public bool SendNotification(string toEmail)
        {
            return SendNotification(toEmail, null);
        }

        //Send notification to default recipients (sys admin)
        public bool SendNotification(NotificationType recipientType)
        {
            string defaultRecipients = ConfigurationManager.AppSettings["DefaultRecipientEmailAddresses"].ToString();
            string customRecipients = ConfigurationManager.AppSettings["DefaultRecipientEmailAddresses_" + recipientType.ToString()];
            if (!String.IsNullOrEmpty(customRecipients)) defaultRecipients = customRecipients;

            return SendNotification(defaultRecipients, null);
        }

        public bool SendNotification(string toEmail, string bccEmail)
        {
            bool isDebugOnly = false;
            try
            {
                MailMessage mail = new MailMessage();

                if (ConfigurationManager.AppSettings["DebugEmailAddress"] != "")
                {
                    toEmail = ConfigurationManager.AppSettings["DebugEmailAddress"].ToString();
                    isDebugOnly = true;
                }
                if (!SendViaAPI)
                {
                    //send via standard SMTP
                    //split list of addresses
                    string[] addresses = toEmail.Split(';');

                    foreach (string emailAddress in addresses)
                    {
                        mail.To.Add(emailAddress);
                    }

                    if (!String.IsNullOrEmpty(bccEmail) && !isDebugOnly)
                    {
                        addresses = bccEmail.Split(';');
                        foreach (string emailAddress in addresses)
                        {
                            mail.Bcc.Add(emailAddress);
                        }
                    }

                    mail.From = new MailAddress(ConfigurationManager.AppSettings["DefaultSenderEmailAddress"], "openchargemap.org - automated notification");
                    mail.Subject = this.Subject;

                    AlternateView htmlView = AlternateView.CreateAlternateViewFromString(MessageBody, null, "text/html");

                    mail.AlternateViews.Add(htmlView);
                    SmtpClient smtp = new SmtpClient();
                    smtp.Host = System.Configuration.ConfigurationManager.AppSettings["SMTPHost"];
                    if (!String.IsNullOrEmpty(System.Configuration.ConfigurationManager.AppSettings["SMTPUser"]))
                    {
                        NetworkCredential basicCredential = new NetworkCredential(ConfigurationManager.AppSettings["SMTPUser"], ConfigurationManager.AppSettings["SMTPPwd"]);
                        smtp.UseDefaultCredentials = false;
                        smtp.Credentials = basicCredential;

                        //smtp.DeliveryMethod = SmtpDeliveryMethod.PickupDirectoryFromIis;
                        smtp.Port = 587;
                    }
                    //smtp.DeliveryMethod = SmtpDeliveryMethod.PickupDirectoryFromIis;
                    try
                    {
                        smtp.Send(mail);
                    }
                    catch (Exception exp)
                    {
                        // failed to send
                        try
                        {
                            System.IO.File.AppendAllText("OCM_notifications_error.log", "Failed to send: " + exp.ToString()); ;
                        }
                        catch { }

                        System.Diagnostics.Debug.WriteLine("Failed to send email notification: " + exp.ToString());
                        return false;
                    }

                    return true;
                }

            }
            catch (Exception ex)
            {
                LogEvent(Newtonsoft.Json.JsonConvert.SerializeObject(new { eventDate = DateTime.UtcNow, result = ex }));
            }

            return false;
        }

        private void LogEvent(string content)
        {
            try
            {
                if (bool.Parse(ConfigurationManager.AppSettings["EnableNotificationLogging"]) == true)
                {
                    string logPath = Path.Join(ConfigurationManager.AppSettings["CachePath"], "notifications.log");
                    System.IO.File.AppendAllText(logPath, content + "\r\n");
                }
            }
            catch (Exception) { }
        }
    }
}