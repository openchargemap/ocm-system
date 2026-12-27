using OCM.API.Common;
using OCM.API.Common.Model;
using System;
using Xunit;

namespace OCM.API.Tests
{
    /// <summary>
    /// Unit tests for removing the personal details of users who delete their account but have contributions which are kept
    /// </summary>
    public class AccountDeletionTests
    {
        private static Core.Data.User GetTestUser()
        {
            return new Core.Data.User
            {
                Id = 123,
                IdentityProvider = "OCM",
                Identifier = "someone@example.com",
                Username = "Someone",
                PasswordHash = "hash",
                CurrentSessionToken = "token",
                Profile = "About me",
                Location = "Somewhere",
                WebsiteUrl = "https://example.com",
                ReputationPoints = 50,
                Permissions = "{}",
                PermissionsRequested = "requested",
                DateCreated = new DateTime(2020, 1, 1),
                EmailAddress = "someone@example.com",
                IsEmergencyChargingProvider = true,
                IsPublicChargingProvider = true,
                IsProfilePublic = true,
                Apikey = "key",
                Latitude = 1,
                Longitude = 2,
                SyncedSettings = "settings"
            };
        }

        [Fact]
        public void PersonalDetailsAreRemoved()
        {
            var user = GetTestUser();

            UserManager.AnonymiseUser(user);

            Assert.Equal("deleted_123", user.Username);
            Assert.Equal("deleted_123", user.Identifier);
            Assert.Null(user.EmailAddress);
            Assert.Null(user.Profile);
            Assert.Null(user.Location);
            Assert.Null(user.WebsiteUrl);
            Assert.Null(user.Latitude);
            Assert.Null(user.Longitude);
            Assert.Null(user.SyncedSettings);
            Assert.False(user.IsProfilePublic);
            Assert.False(user.IsPublicChargingProvider);
            Assert.False(user.IsEmergencyChargingProvider);
        }

        [Fact]
        public void AccountCanNoLongerBeUsed()
        {
            var user = GetTestUser();

            UserManager.AnonymiseUser(user);

            Assert.Equal(UserManager.DeletedIdentityProvider, user.IdentityProvider);
            Assert.Null(user.PasswordHash);
            Assert.Null(user.Apikey);
            Assert.Null(user.Permissions);
            Assert.Null(user.PermissionsRequested);

            //API requests expect every user to have a session token, so it is replaced rather than cleared
            Assert.False(string.IsNullOrEmpty(user.CurrentSessionToken));
            Assert.NotEqual("token", user.CurrentSessionToken);
        }

        [Fact]
        public void DeletedAccountCannotContribute()
        {
            Assert.True(UserManager.IsUserEditingBlocked(new User { ID = 123, IdentityProvider = UserManager.DeletedIdentityProvider }));
        }

        [Fact]
        public void OnlyAdministratorsCanDeleteOtherUsers()
        {
            using var userManager = new UserManager();

            Assert.Equal(AccountDeletionResult.NotDeleted, userManager.DeleteAccount(123, false, false, new User { ID = 1 }));
        }

        [Fact]
        public void AdministratorsCannotDeleteTheirOwnAccountAsAnotherUser()
        {
            using var userManager = new UserManager();
            var administrator = new User { ID = 123, Permissions = "[Administrator=true];" };

            Assert.True(UserManager.IsUserAdministrator(administrator));
            Assert.Equal(AccountDeletionResult.NotDeleted, userManager.DeleteAccount(123, false, false, administrator));
        }

        [Fact]
        public void SystemUserCannotBeDeleted()
        {
            using var userManager = new UserManager();

            Assert.Equal(AccountDeletionResult.NotDeleted, userManager.DeleteAccount((int)Common.Model.StandardUsers.System, false, false));
        }
    }
}
