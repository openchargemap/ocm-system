using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using OCM.API.Common.Model;
using OCM.API.Utils;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace OCM.API.Common
{
    public enum StandardPermissionAttributes
    {
        Administrator = 1,
        CountryLevel_Editor = 100,
        CountryLevel_Approver = 200
    }

    public enum AccountDeletionResult
    {
        /// <summary>
        /// The user does not exist, or is an account which can't be deleted
        /// </summary>
        NotDeleted,

        /// <summary>
        /// Nothing referred to the user, so their profile was deleted
        /// </summary>
        Deleted,

        /// <summary>
        /// The user has contributions which were kept, so their personal details were removed instead
        /// </summary>
        Anonymised
    }

    public class UserManager : ManagerBase
    {
        /// <summary>
        /// Community forum users are directed to in order to discuss reinstatement of their edit permissions
        /// </summary>
        public const string CommunityDiscussionURL = "https://community.openchargemap.org/";

        /// <summary>
        /// Message presented to users (and API clients) when the account has been blocked from editing by an administrator
        /// </summary>
        public const string EditingBlockedMessage = "Your account is currently blocked from making edits or contributions to Open Charge Map. To discuss your intent and request that your edit permissions are reinstated please visit " + CommunityDiscussionURL;

        /// <summary>
        /// Identity provider set on accounts which have been anonymised. No login uses this provider, so the account can't be signed in to again.
        /// </summary>
        public const string DeletedIdentityProvider = "Deleted";

        public class PasswordNotSetException : Exception { }

        public Model.User GetUser(OCM.API.Common.Model.LoginModel loginModel)
        {
            if (loginModel != null && !String.IsNullOrEmpty(loginModel.EmailAddress))
            {
                var user = dataModel.Users.FirstOrDefault(u => u.EmailAddress.ToLower() == loginModel.EmailAddress.ToLower());

                if (user != null)
                {
                    if (String.IsNullOrEmpty(user.PasswordHash)) throw new PasswordNotSetException();

                    if (IsCorrectPassword(user.PasswordHash, loginModel.Password))
                    {
                        return Model.Extensions.User.FromDataModel(user);
                    }
                }
            }

            return null;
        }

        public bool IsExistingUser(string emailAddress)
        {
            if (!string.IsNullOrWhiteSpace(emailAddress))
            {
                var user = dataModel.Users.FirstOrDefault(u => u.EmailAddress.ToLower() == emailAddress);

                if (user != null)
                {
                    return true;
                }
            }

            return false;
        }

        public bool HasPassword(int userId)
        {
            var user = dataModel.Users.FirstOrDefault(u => u.Id == userId);
            if (user != null)
            {
                if (!String.IsNullOrEmpty(user.PasswordHash))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// validated hashed passwords match for given user
        /// </summary>
        /// <param name="user"></param>
        /// <param name="suppliedPassword"></param>
        public bool IsCorrectPassword(string storedHash, string suppliedPassword)
        {
            var salt = storedHash.Substring(0, 8);
            var testHash = OCM.Core.Util.SecurityHelper.GetSHA256Hash(salt + suppliedPassword);
            if (salt + testHash == storedHash)
            {
                return true;
            }
            else
            {
                return false;
            }
        }

        public bool BeginPasswordReset(string email)
        {
            var user = dataModel.Users.FirstOrDefault(u => u.EmailAddress.ToLower() == email.ToLower());
            if (user != null)
            {
                string token = OCM.Core.Util.PasswordResetToken.Create(GetPasswordResetKey(), user.Id, user.PasswordHash, user.CurrentSessionToken, DateTimeOffset.UtcNow);
                string resetConfirmationURL = "https://openchargemap.org/loginprovider/confirmpasswordreset?token=" + System.Web.HttpUtility.UrlEncode(token) + "&email=" + System.Web.HttpUtility.UrlEncode(email.ToLower());
                //send notification

                var msgParams = new Hashtable();
                msgParams.Add("Email", user.EmailAddress.ToLower());
                msgParams.Add("ResetConfirmationURL", resetConfirmationURL);
                var notificationManager = new NotificationManager();
                notificationManager.PrepareNotification(NotificationType.PasswordReset, msgParams);
                bool sentOK = notificationManager.SendNotification(user.EmailAddress);
                return sentOK;
            }
            else
            {
                //user not found, can't begin password reset
                return false;
            }
        }

        private const string PasswordResetKeyName = "PasswordResetKey";
        private static byte[] _passwordResetKey;

        /// <summary>
        /// Secret used to sign password reset links. It is created on first use and kept in the database so that all instances of the site share it.
        /// </summary>
        private static byte[] GetPasswordResetKey()
        {
            if (_passwordResetKey != null) return _passwordResetKey;

            using (var db = new Core.Data.OCMEntities())
            {
                var config = db.SystemConfigs.AsNoTracking().FirstOrDefault(c => c.ConfigKeyName == PasswordResetKeyName);

                if (config == null)
                {
                    try
                    {
                        db.SystemConfigs.Add(new Core.Data.SystemConfig
                        {
                            ConfigKeyName = PasswordResetKeyName,
                            ConfigValue = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32))
                        });
                        db.SaveChanges();
                    }
                    catch (DbUpdateException)
                    {
                        //another instance may have created the key at the same time, if not the query below will fail
                    }

                    config = db.SystemConfigs.AsNoTracking().First(c => c.ConfigKeyName == PasswordResetKeyName);
                }

                return _passwordResetKey = Convert.FromBase64String(config.ConfigValue);
            }
        }

        /// <summary>
        /// Set a new password for a user and sign them out of API clients by replacing their session token
        /// </summary>
        /// <param name="userId"></param>
        /// <param name="model"></param>
        /// <param name="requireCurrentPassword">Must be decided by the server. The equivalent value in the model comes from the submitted form, so is not used here.</param>
        /// <returns></returns>
        public bool SetNewPassword(int userId, API.Common.Model.PasswordChangeModel model, bool requireCurrentPassword)
        {
            var userDetails = dataModel.Users.FirstOrDefault(u => u.Id == userId);
            if (userDetails != null)
            {
                if (requireCurrentPassword && !String.IsNullOrEmpty(userDetails.PasswordHash) && !IsCorrectPassword(userDetails.PasswordHash, model.CurrentPassword))
                {
                    //current password is required, incorrect password supplied or none given
                    return false;
                }

                //proceed to update password
                userDetails.PasswordHash = GetNewPasswordHash(model.Password);
                userDetails.CurrentSessionToken = Guid.NewGuid().ToString();
                dataModel.SaveChanges();
                return true;
            }
            return false;
        }

        public string GetNewPasswordHash(string password)
        {
            string salt = Guid.NewGuid().ToString().Substring(0, 8);
            return salt + OCM.Core.Util.SecurityHelper.GetSHA256Hash(salt + password);
        }

        /// <summary>
        /// Register a new OCM User (identified by email/password)
        /// </summary>
        /// <param name="model"></param>
        /// <returns></returns>
        public User RegisterNewUser(API.Common.Model.RegistrationModel model)
        {
            model.EmailAddress = model.EmailAddress.Trim().ToLower();
            if (!OCM.Core.Util.SecurityHelper.IsValidEmailAddress(model.EmailAddress))
            {
                return null;
            }

            var existingUser = dataModel.Users.FirstOrDefault(u => u.EmailAddress.ToLower() == model.EmailAddress.ToLower().Trim());
            if (existingUser != null)
            {
                //if existing user has same email address, cannot perform new registration
                return null;
            }

            var userDetails = new Core.Data.User();
            userDetails.IdentityProvider = "OCM";
            userDetails.Identifier = model.EmailAddress;

            userDetails.Username = model.Username ?? model.EmailAddress.Substring(0, model.EmailAddress.IndexOf("@"));
            userDetails.EmailAddress = model.EmailAddress;
            userDetails.DateCreated = DateTime.UtcNow;
            userDetails.DateLastLogin = DateTime.UtcNow;
            userDetails.IsProfilePublic = true;

            dataModel.Users.Add(userDetails);
            dataModel.SaveChanges();

            SetNewPassword(userDetails.Id, (PasswordChangeModel)model, requireCurrentPassword: false);

            return GetUser(userDetails.Id);
        }

        public User GetUser(int id)
        {
            var userDetails = dataModel.Users.FirstOrDefault(u => u.Id == id);
            if (userDetails != null)
            {
                return Model.Extensions.User.FromDataModel(userDetails);
            }
            else
            {
                return null;
            }
        }

        public User GetUserFromResetToken(string email, string token)
        {
            if (!String.IsNullOrEmpty(email) && !String.IsNullOrEmpty(token))
            {
                var key = GetPasswordResetKey();
                var user = dataModel.Users.Where(u => u.EmailAddress.ToLower() == email.Trim().ToLower()).ToList()
                    .FirstOrDefault(u => OCM.Core.Util.PasswordResetToken.IsValid(key, token, u.Id, u.PasswordHash, u.CurrentSessionToken, DateTimeOffset.UtcNow));
                return Model.Extensions.User.FromDataModel(user);
            }

            return null;
        }

        public User GetUserFromIdentifier(string Identifier, string SessionToken)
        {
            if (Identifier == null || SessionToken == null) return null;

            var userDetails = dataModel.Users.FirstOrDefault(u => u.Identifier == Identifier);
            if (userDetails != null)
            {
                User user = Model.Extensions.User.FromDataModel(userDetails);
                if (user.CurrentSessionToken != SessionToken)
                    user.IsCurrentSessionTokenValid = false;
                else
                    user.IsCurrentSessionTokenValid = true;

                return user;
            }
            else
            {
                return null;
            }
        }

        public User GetUserFromAPIKey(string apiKey)
        {

            var reg = dataModel.RegisteredApplicationUsers.Include(r => r.User).FirstOrDefault(u => u.Apikey.ToLower() == apiKey.ToLower());

            if (reg != null && reg.IsEnabled == true && reg.IsWriteEnabled == true)
            {
                return Model.Extensions.User.FromDataModel(reg.User);
            }

            // A registered application's primary API key must never resolve to a user: app keys are
            // public (embedded in the website, map and mobile apps), so acting as the app owner would
            // attribute every submission sent with that key to the owner, take precedence over the
            // submitter's own JWT, and let anyone edit with the owner's permissions.
            return null;
        }
        public void AddReputationPoints(int userId, int amount)
        {
            var user = Model.Extensions.User.FromDataModel(dataModel.Users.FirstOrDefault(u => u.Id == userId));
            this.AddReputationPoints(user, amount);
        }

        /// <summary>
        /// Add reputation points to a user
        /// </summary>
        /// <param name="user"></param>
        /// <param name="amount"></param>
        public void AddReputationPoints(User user, int amount)
        {
            try
            {
                if (user != null)
                {
                    if (user.ID > 0)
                    {
                        var userData = dataModel.Users.First(u => u.Id == user.ID);
                        if (userData != null)
                        {
                            if (userData.ReputationPoints == null) userData.ReputationPoints = 0;
                            userData.ReputationPoints += amount;
                            dataModel.SaveChanges();
                        }
                    }
                }
            }
            catch (Exception)
            {
                //could not add points to given user
            }
        }

        public void AssignNewSessionToken(int userId, bool updateDateLastLogin = false)
        {
            var user = dataModel.Users.FirstOrDefault(u => u.Id == userId);
            if (user != null)
            {
                user.CurrentSessionToken = Guid.NewGuid().ToString();

                if (updateDateLastLogin)
                {
                    user.DateLastLogin = DateTime.UtcNow;
                }
                dataModel.SaveChanges();
            }
        }

        /// <summary>
        /// Apply updates to a user profile
        /// </summary>
        /// <param name="user"></param>
        /// <returns></returns>
        public bool UpdateUserProfile(User updatedProfile, bool allowAdminChanges)
        {
            try
            {
                if (updatedProfile != null)
                {
                    if (updatedProfile.ID > 0)
                    {
                        var userData = dataModel.Users.First(u => u.Id == updatedProfile.ID);
                        if (userData != null)
                        {
                            //a session left open elsewhere can't add personal details back to a deleted account
                            if (userData.IdentityProvider == DeletedIdentityProvider && !allowAdminChanges) return false;

                            if (userData.IdentityProvider == "OCM" && String.IsNullOrWhiteSpace(updatedProfile.EmailAddress))
                            {
                                //cannot proceed with update, email required as user name for login
                                return false;
                            }
                            updatedProfile.EmailAddress = updatedProfile.EmailAddress?.Trim();

                            if (userData.EmailAddress != updatedProfile.EmailAddress && !string.IsNullOrWhiteSpace(updatedProfile.EmailAddress))
                            {
                                if (!OCM.Core.Util.SecurityHelper.IsValidEmailAddress(updatedProfile.EmailAddress))
                                {
                                    return false;
                                }

                                //ensure email address is not in use by another account before changing
                                if (dataModel.Users.Any(e => e.Id != userData.Id && e.EmailAddress != null && e.EmailAddress.Trim().ToLower() == updatedProfile.EmailAddress.ToLower().Trim()))
                                {
                                    //cannot proceed, user is trying to change email address to match another user
                                    return false;
                                }
                            }

                            userData.Location = updatedProfile.Location;
                            userData.Profile = updatedProfile.Profile;
                            userData.Username = updatedProfile.Username;
                            userData.WebsiteUrl = updatedProfile.WebsiteURL;

                            userData.IsProfilePublic = (updatedProfile.IsProfilePublic != null ? (bool)updatedProfile.IsProfilePublic : false);
                            userData.IsPublicChargingProvider = (updatedProfile.IsPublicChargingProvider != null ? (bool)updatedProfile.IsPublicChargingProvider : false);
                            userData.IsEmergencyChargingProvider = (updatedProfile.IsEmergencyChargingProvider != null ? (bool)updatedProfile.IsEmergencyChargingProvider : false);
                            userData.EmailAddress = updatedProfile.EmailAddress;

                            userData.Latitude = updatedProfile.Latitude;
                            userData.Longitude = updatedProfile.Longitude;

                            //TODO: SyncedSettings
                            if (allowAdminChanges)
                            {
                                userData.ReputationPoints = updatedProfile.ReputationPoints;
                                userData.Identifier = updatedProfile.Identifier;
                                userData.Permissions = updatedProfile.Permissions;
                                userData.IdentityProvider = updatedProfile.IdentityProvider;
                            }

                            if (userData.IdentityProvider == "OCM" && !String.IsNullOrWhiteSpace(userData.EmailAddress)) userData.Identifier = userData.EmailAddress;

                            dataModel.SaveChanges();

                            return true;
                        }
                    }
                }
            }
            catch (Exception)
            {
                //could not update user
                return false;
            }

            return false;
        }

        /// <summary>
        /// Delete a user's account, at their own request or by an administrator. The profile is deleted if nothing else refers to the user, otherwise it is kept with all personal details removed.
        /// </summary>
        /// <param name="userId">user to delete</param>
        /// <param name="removeMediaItems">also remove all photos the user has submitted</param>
        /// <param name="removeComments">also remove all comments the user has submitted</param>
        /// <param name="administrator">administrator deleting the account, or null if the user is deleting their own</param>
        public AccountDeletionResult DeleteAccount(int userId, bool removeMediaItems, bool removeComments, User administrator = null)
        {
            //administrators delete their own account in the same way as any other user, which also signs them out
            if (administrator != null && (!IsUserAdministrator(administrator) || administrator.ID == userId)) return AccountDeletionResult.NotDeleted;

            //the system user owns imports and system audit log entries
            if (userId == (int)StandardUsers.System) return AccountDeletionResult.NotDeleted;

            var result = AccountDeletionResult.NotDeleted;
            int? affectedPOIId = null;

            //either everything is applied or nothing is. The execution strategy may run this more than once, so it starts afresh each time.
            dataModel.Database.CreateExecutionStrategy().Execute(() =>
            {
                dataModel.ChangeTracker.Clear();
                using var transaction = dataModel.Database.BeginTransaction();

                var user = dataModel.Users.FirstOrDefault(u => u.Id == userId);
                if (user == null)
                {
                    result = AccountDeletionResult.NotDeleted;
                    return;
                }

                //cached POIs include the name and profile image of contributors, so each one has to be refreshed even if the contributions are kept
                var affectedPOIs = dataModel.ChargePoints.Where(p => p.UserComments.Any(c => c.UserId == userId) || p.MediaItems.Any(m => m.UserId == userId));
                affectedPOIId = affectedPOIs.Select(p => (int?)p.Id).FirstOrDefault();
                affectedPOIs.ExecuteUpdate(s => s.SetProperty(p => p.DateLastStatusUpdate, DateTime.UtcNow));

                if (removeMediaItems) dataModel.MediaItems.Where(m => m.UserId == userId).ExecuteDelete();
                if (removeComments) dataModel.UserComments.Where(c => c.UserId == userId).ExecuteDelete();

                //account settings rather than contributions. Authorized applications include API keys which can submit changes as this user.
                dataModel.UserSubscriptions.Where(s => s.UserId == userId).ExecuteDelete();
                dataModel.RegisteredApplicationUsers.Where(r => r.UserId == userId).ExecuteDelete();

                if (!IsUserReferenced(userId) && TryDeleteUser(user))
                {
                    result = AccountDeletionResult.Deleted;
                }
                else
                {
                    AnonymiseUser(user);
                    dataModel.SaveChanges();

                    //comments keep their own copy of the username
                    var username = user.Username;
                    dataModel.UserComments.Where(c => c.UserId == userId).ExecuteUpdate(s => s.SetProperty(c => c.UserName, username));

                    result = AccountDeletionResult.Anonymised;
                }

                transaction.Commit();
            });

            if (result != AccountDeletionResult.NotDeleted)
            {
                //logged as the system user if there is no administrator, an entry for the user would refer to the account being deleted
                var description = administrator != null ? "Administrator deleted user account" : "User deleted their account";
                AuditLogManager.Log(administrator, AuditEventType.DeletedItem, "{EntityType:\"User\",EntityID:" + userId + "}",
                    $"{description} ({result}). Photos removed: {removeMediaItems}, comments removed: {removeComments}");

                //refreshes every POI modified since the last refresh, not only the one given
                if (affectedPOIId != null) _ = Task.Run(() => Core.Data.CacheManager.RefreshCachedPOI(affectedPOIId.Value));
            }

            return result;
        }

        /// <summary>
        /// Returns true if any contribution, or other record which has to be kept, refers to the user
        /// </summary>
        private bool IsUserReferenced(int userId)
        {
            return dataModel.UserComments.Any(c => c.UserId == userId)
                || dataModel.MediaItems.Any(m => m.UserId == userId)
                || dataModel.EditQueueItems.Any(e => e.UserId == userId || e.ProcessedByUserId == userId)
                || dataModel.EditQueueItemArchives.Any(e => e.UserId == userId || e.ProcessedByUserId == userId)
                || dataModel.OperatorProposals.Any(p => p.SubmittedByUserId == userId || p.ReviewedByUserId == userId)
                || dataModel.DataSharingAgreements.Any(a => a.UserId == userId)
                || dataModel.RegisteredApplications.Any(a => a.UserId == userId)
                || dataModel.UserChargingRequests.Any(r => r.UserId == userId)
                || dataModel.Statistics.Any(s => s.UserId == userId)
                || dataModel.AuditLogs.Any(a => a.UserId == userId);
        }

        /// <summary>
        /// Delete the user, or return false if the database reports that something still refers to them
        /// </summary>
        private bool TryDeleteUser(Core.Data.User user)
        {
            const int constraintViolation = 547;

            try
            {
                dataModel.Users.Remove(user);
                dataModel.SaveChanges();
                return true;
            }
            catch (DbUpdateException exp) when (exp.InnerException is Microsoft.Data.SqlClient.SqlException { Number: constraintViolation })
            {
                dataModel.Entry(user).State = EntityState.Unchanged;
                return false;
            }
        }

        /// <summary>
        /// Remove all personal details from a user, and anything which would allow the account to be used again
        /// </summary>
        public static void AnonymiseUser(Core.Data.User user)
        {
            var anonymousName = "deleted_" + user.Id;

            user.Username = anonymousName;
            user.Identifier = anonymousName;
            user.IdentityProvider = DeletedIdentityProvider;

            //cleared rather than replaced, as notifications are sent to any address which is present
            user.EmailAddress = null;
            user.Profile = null;
            user.Location = null;
            user.WebsiteUrl = null;
            user.Latitude = null;
            user.Longitude = null;
            user.SyncedSettings = null;
            user.IsProfilePublic = false;
            user.IsPublicChargingProvider = false;
            user.IsEmergencyChargingProvider = false;

            user.PasswordHash = null;
            user.Apikey = null;
            user.Permissions = null;
            user.PermissionsRequested = null;

            //existing API sessions are signed with the previous token
            user.CurrentSessionToken = Guid.NewGuid().ToString();
        }

        /// <summary>
        /// Returns true if users exists but the provided session token is invalid
        /// </summary>
        /// <param name="Identifier"></param>
        /// <param name="SessionToken"></param>
        /// <returns></returns>
        public bool HasUserSessionExpired(string Identifier, string SessionToken)
        {
            var userDetails = dataModel.Users.FirstOrDefault(u => u.Identifier == Identifier);
            if (userDetails != null)
            {
                if (userDetails.CurrentSessionToken == SessionToken) return false;
                else return true;
            }
            return false;
        }

        public async Task<PaginatedCollection<User>> GetUsers(string sortOrder, string keyword, int pageIndex = 1, int pageSize = 50)
        {
            List<User> list = new List<User>();
            var userList = dataModel.Users.Where(u => u.Identifier != null);

            if (!string.IsNullOrEmpty(keyword))
            {
                userList = userList.Where(u => u.EmailAddress.Contains(keyword) || u.Username.Contains(keyword));
            }

            if (!string.IsNullOrEmpty(sortOrder))
            {
                if (sortOrder == "datecreated_asc")
                {
                    userList = userList.OrderBy(u => u.DateCreated);
                }
                else if (sortOrder == "datecreated_desc")
                {
                    userList = userList.OrderBy(u => u.DateCreated);
                }
                else if (sortOrder == "datelastlogin_asc")
                {
                    userList = userList.OrderBy(u => u.DateLastLogin);
                }
                else if (sortOrder == "datelastlogin_desc")
                {
                    userList = userList.OrderBy(u => u.DateLastLogin);
                }
            }
            else
            {
                userList = userList.OrderByDescending(u => u.DateCreated);
            }

            var count = await userList.CountAsync();
            var items = await userList.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToListAsync();

            foreach (var user in items)
            {
                list.Add(Model.Extensions.User.FromDataModel(user));
            }

            return new PaginatedCollection<User>(list, count, pageIndex, pageSize);
        }

        public static bool HasUserPermission(User user, StandardPermissionAttributes permissionAttribute, string attributeValue)
        {
            if (user != null && attributeValue != null)
            {
                if (user.Permissions != null)
                {
                    if (user.Permissions.Contains("[" + permissionAttribute.ToString() + "=" + attributeValue + "]"))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// Get the structured permissions metadata for a user, returning an empty container if the user has no permissions or the permissions are in the older non-JSON format
        /// </summary>
        /// <param name="user"></param>
        /// <returns></returns>
        public static UserPermissionsContainer GetUserPermissions(User user)
        {
            if (user == null || String.IsNullOrEmpty(user.Permissions)) return new UserPermissionsContainer();

            try
            {
                return JsonConvert.DeserializeObject<UserPermissionsContainer>(user.Permissions) ?? new UserPermissionsContainer();
            }
            catch (JsonException)
            {
                //permissions are in the older semicolon separated format, no structured permissions available
                return new UserPermissionsContainer { LegacyPermissions = user.Permissions };
            }
        }

        /// <summary>
        /// Returns true if an administrator has blocked this user from contributing edits, comments or media, or if their account has been deleted
        /// </summary>
        /// <param name="user"></param>
        /// <returns></returns>
        public static bool IsUserEditingBlocked(User user)
        {
            if (user == null) return false;

            //a session left open elsewhere can't be used to contribute as a deleted account
            if (user.IdentityProvider == DeletedIdentityProvider) return true;

            return GetUserPermissions(user).IsEditingBlocked == true;
        }

        /// <summary>
        /// Optional administrator note recording why the user was blocked from editing, null if the user is not blocked
        /// </summary>
        /// <param name="user"></param>
        /// <returns></returns>
        public static string GetEditingBlockedReason(User user)
        {
            if (user == null) return null;

            var permissions = GetUserPermissions(user);
            return permissions.IsEditingBlocked == true ? permissions.EditingBlockedReason : null;
        }

        public static bool HasUserPermission(User user, int? CountryID, PermissionLevel requiredLevel, UserPermissionsContainer userPermissions = null)
        {
            if (user != null)
            {
                if (!String.IsNullOrEmpty(user.Permissions))
                {
                    if (userPermissions == null)
                    {
                        userPermissions = GetUserPermissions(user);
                    }

                    if (userPermissions.Permissions != null)
                    {
                        if (userPermissions.Permissions.Any(p => p.Level == PermissionLevel.Admin && (p.CountryID == null || p.CountryID == CountryID)))
                        {
                            //user is admin (for given country or all countries)
                            return true;
                        }

                        if (userPermissions.Permissions.Any(p => p.Level == requiredLevel && (p.CountryID == null || p.CountryID == CountryID)))
                        {
                            //user has required level of access (for given country or all countries)
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        public static bool IsUserAdministrator(User user)
        {
            if (HasUserPermission(user, null, PermissionLevel.Admin))
            {
                return true;
            }
            //fallback legacy check
            return HasUserPermission(user, StandardPermissionAttributes.Administrator, "true");
        }

        /// <summary>
        /// Block or unblock a user from contributing edits, comments and media. The block is stored in the users permission metadata so no schema change is required.
        /// </summary>
        /// <param name="userId">user to block/unblock</param>
        /// <param name="isBlocked">true to block editing, false to reinstate editing</param>
        /// <param name="reason">optional administrator note recording why editing was blocked</param>
        /// <param name="administrator">administrator performing the change</param>
        /// <returns>true if the change was applied</returns>
        public bool SetUserEditingBlocked(int userId, bool isBlocked, string reason, User administrator)
        {
            //only an administrator can block/unblock editing
            if (!IsUserAdministrator(administrator)) return false;

            //the system user performs imports and must never be blocked, administrators also cannot block themselves (which would leave them unable to reinstate)
            if (userId == (int)StandardUsers.System) return false;
            if (isBlocked && administrator.ID == userId) return false;

            var userDetails = dataModel.Users.FirstOrDefault(u => u.Id == userId);
            if (userDetails == null) return false;

            var userPermissions = GetUserPermissions(Model.Extensions.User.FromDataModel(userDetails));

            if (isBlocked)
            {
                userPermissions.IsEditingBlocked = true;
                userPermissions.EditingBlockedReason = String.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
                userPermissions.DateEditingBlocked = DateTime.UtcNow;
            }
            else
            {
                //clear the block entirely so the metadata returns to its previous state
                userPermissions.IsEditingBlocked = null;
                userPermissions.EditingBlockedReason = null;
                userPermissions.DateEditingBlocked = null;
            }

            userDetails.Permissions = JsonConvert.SerializeObject(userPermissions, Formatting.None, new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore });
            dataModel.SaveChanges();

            AuditLogManager.Log(administrator, isBlocked ? AuditEventType.EditingBlocked : AuditEventType.EditingUnblocked, "User: " + userId + (String.IsNullOrWhiteSpace(reason) ? "" : "; Reason: " + reason.Trim()), null);

            return true;
        }

        public bool GrantPermission(User user, StandardPermissionAttributes permissionAttribute, string attributeValue, bool removeOnly, User administrator)
        {
            //to apply permissions we add or remove from the permissions list attached to the user details, we also maintain a string in the legacy semicolon seperated format for apps/code which still requires the older format.
            var userDetails = dataModel.Users.FirstOrDefault(u => u.Id == user.ID);
            if (userDetails != null)
            {
                UserPermissionsContainer userPermissions = GetUserPermissions(user);

                //apply permission to legacypermission tag of user details
                string attributeTag = "[" + permissionAttribute.ToString() + "=" + attributeValue + "];";

                if (userPermissions.LegacyPermissions == null) userPermissions.LegacyPermissions = "";
                if (userPermissions.Permissions == null) userPermissions.Permissions = new List<UserPermission>();

                if (!removeOnly)
                {
                    //add permission

                    //append permission attribute for user

                    //legacy format is [AttributeName1=Value];[AttributeName2=Value]; -legacy  format is maintained as LegacyPermissions  field in JSON format, for older apps (mainly older versions of OCM app)
                    if (!userPermissions.LegacyPermissions.Contains(attributeTag))
                    {
                        if (!userPermissions.LegacyPermissions.EndsWith(";") && userPermissions.LegacyPermissions != "") userPermissions.LegacyPermissions += ";";
                        userPermissions.LegacyPermissions += attributeTag;

                        //add permission to main permission list
                        if (permissionAttribute == StandardPermissionAttributes.CountryLevel_Editor)
                        {
                            var permission = new UserPermission();
                            if (attributeValue != "All")
                            {
                                permission.CountryID = int.Parse(attributeValue);
                            }
                            permission.Level = PermissionLevel.Editor;
                            userPermissions.Permissions.Add(permission);
                        }

                        //TODO: administrator permissions
                        AuditLogManager.Log(administrator, AuditEventType.PermissionGranted, "User: " + user.ID + "; Permission:" + permissionAttribute.ToString(), null);
                    }
                }
                else
                {
                    //remove permission
                    userPermissions.LegacyPermissions = userPermissions.LegacyPermissions.Replace(attributeTag, "");

                    if (permissionAttribute == StandardPermissionAttributes.CountryLevel_Editor)
                    {
                        if (attributeValue != "All")
                        {
                            int countryID = int.Parse(attributeValue);
                            userPermissions.Permissions.RemoveAll(p => p.Level == PermissionLevel.Editor && p.CountryID == countryID);
                        }
                        else
                        {
                            userPermissions.Permissions.RemoveAll(p => p.Level == PermissionLevel.Editor);
                        }
                    }
                    AuditLogManager.Log(administrator, AuditEventType.PermissionRemoved, "User: " + user.ID + "; Permission:" + permissionAttribute.ToString(), null);
                }

                //remove requested permission attribute if it exists
                if (userDetails.PermissionsRequested != null)
                {
                    userDetails.PermissionsRequested = userDetails.PermissionsRequested.Replace(attributeTag, "");
                }

                userDetails.Permissions = JsonConvert.SerializeObject(userPermissions, Formatting.None, new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore });
                dataModel.SaveChanges();
                return true;
            }
            else
            {
                return false;
            }
        }

        /// <summary>
        /// Remove every editor permission (all countries and specific countries) from the permissions, including the legacy format tags. Other permissions such as administrator are kept.
        /// </summary>
        /// <param name="userPermissions"></param>
        /// <returns>true if any editor permission was removed</returns>
        public static bool RemoveEditorPermissions(UserPermissionsContainer userPermissions)
        {
            var removedCount = userPermissions.Permissions?.RemoveAll(p => p.Level == PermissionLevel.Editor) ?? 0;

            if (!String.IsNullOrEmpty(userPermissions.LegacyPermissions))
            {
                var legacyPermissions = Regex.Replace(userPermissions.LegacyPermissions, @"\[" + StandardPermissionAttributes.CountryLevel_Editor + @"=[^\]]*\];?", "");
                if (legacyPermissions != userPermissions.LegacyPermissions)
                {
                    userPermissions.LegacyPermissions = legacyPermissions;
                    removedCount++;
                }
            }

            return removedCount > 0;
        }

        /// <summary>
        /// Remove all editor permissions from a user, for every country they can edit. Existing country subscriptions are not removed.
        /// </summary>
        /// <param name="userId">user to remove editor permissions from</param>
        /// <param name="administrator">administrator performing the change</param>
        /// <returns>true if the user had editor permissions which were removed</returns>
        public bool RemoveAllEditorPermissions(int userId, User administrator)
        {
            if (!IsUserAdministrator(administrator)) return false;

            var userDetails = dataModel.Users.FirstOrDefault(u => u.Id == userId);
            if (userDetails == null) return false;

            var userPermissions = GetUserPermissions(Model.Extensions.User.FromDataModel(userDetails));
            if (!RemoveEditorPermissions(userPermissions)) return false;

            userDetails.Permissions = JsonConvert.SerializeObject(userPermissions, Formatting.None, new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore });
            dataModel.SaveChanges();

            AuditLogManager.Log(administrator, AuditEventType.PermissionRemoved, "User: " + userId + "; Permission:" + StandardPermissionAttributes.CountryLevel_Editor + " (all countries)", null);

            return true;
        }

        public void ConvertUserPermissions()
        {
            //perform batch upgrade of all user permisions to include JSON formatted permissions and legacy format string
            var userList = dataModel.Users.Where(u => u.Permissions != null);
            foreach (var user in userList)
            {
                if (!user.Permissions.Contains("{"))
                {
                    List<UserPermission> permissions = new List<UserPermission>();

                    //parse permissions
                    var pList = user.Permissions.Split(';');
                    foreach (var p in pList)
                    {
                        var legacyPermission = p.Trim();
                        if (!String.IsNullOrEmpty(legacyPermission))
                        {
                            var permission = new UserPermission();
                            //[CountryLevel_Editor=All];[Administrator=true];
                            bool parsedOK = false;
                            if (legacyPermission.StartsWith("[CountryLevel_Editor"))
                            {
                                permission.Level = PermissionLevel.Editor;
                                if (!legacyPermission.Contains("=All"))
                                {
                                    var countryIDString = legacyPermission.Substring(p.IndexOf("=") + 1, legacyPermission.IndexOf("]") - (legacyPermission.IndexOf("=") + 1));
                                    permission.CountryID = int.Parse(countryIDString);
                                }
                                parsedOK = true;
                            }

                            if (legacyPermission.StartsWith("[Administrator=true]"))
                            {
                                permission.Level = PermissionLevel.Admin;
                                parsedOK = true;
                            }

                            if (!parsedOK)
                            {
                                throw new Exception("Failed to parse permission: User" + user.Id + " :" + user.Permissions);
                            }
                            else
                            {
                                permissions.Add(permission);
                            }
                        }
                    }

                    UserPermissionsContainer allPermissions = new UserPermissionsContainer()
                    {
                        LegacyPermissions = user.Permissions, //preserve permissions string for legacy users
                        Permissions = permissions  //express permission as a list of permission objects
                    };

                    user.Permissions = JsonConvert.SerializeObject(allPermissions, Formatting.None, new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore });
                }
            }

            dataModel.SaveChanges();
        }

        public void PromoteUserToCountryEditor(int authorizingUserId, int userId, int countryID, bool autoCreateSubscriptions, bool removePermission)
        {
            List<int> countryIds = new List<int>();
            countryIds.Add(countryID);
            PromoteUserToCountryEditor(authorizingUserId, userId, countryIds, autoCreateSubscriptions, removePermission);
        }

        public void PromoteUserToCountryEditor(int authorizingUserId, int userId, List<int> CountryIDs, bool autoCreateSubscriptions, bool removePermission)
        {
            var authorisingUser = GetUser(authorizingUserId);
            var user = GetUser(userId);

            foreach (var countryId in CountryIDs)
            {
                //grant country editor permissions for each country
                GrantPermission(user, StandardPermissionAttributes.CountryLevel_Editor, countryId.ToString(), removePermission, authorisingUser);
            }

            if (!removePermission && autoCreateSubscriptions)
            {
                var subscriptionManager = new UserSubscriptionManager();
                var refDataManager = new ReferenceDataManager();
                var allSubscriptions = subscriptionManager.GetUserSubscriptions(userId);

                foreach (var countryId in CountryIDs)
                {
                    //if no subscription exists for this country for this user, create one
                    if (!allSubscriptions.Any(s => s.CountryID == countryId))
                    {
                        var country = refDataManager.GetCountry(countryId);
                        subscriptionManager.UpdateUserSubscription(userId, new UserSubscription { Title = "All Updates For " + country.Title, IsEnabled = true, DateCreated = DateTime.UtcNow, CountryID = countryId, NotificationFrequencyMins = 720, NotifyComments = true, NotifyMedia = true, NotifyPOIAdditions = true, NotifyPOIEdits = true, NotifyPOIUpdates = true });
                    }
                }
            }
        }
    }
}