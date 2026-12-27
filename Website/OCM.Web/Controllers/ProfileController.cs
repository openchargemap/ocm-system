using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Newtonsoft.Json;
using OCM.API.Common;
using OCM.API.Common.Model;
using OCM.Import.Providers.OCPI;
using OCM.Web.Models;
using OCM.Web.Services;

namespace OCM.MVC.Controllers
{
    public partial class ProfileController : BaseController
    {
        protected static void ClearCookie(HttpResponse response, string cookieName, string cookieValue)
        {
            response.Cookies.Delete(cookieName);
        }

        //
        // GET: /Profile/

        [Authorize(Roles = "StandardUser")]
        public ActionResult Index()
        {
            var userManager = new UserManager();
            var user = userManager.GetUser((int)UserID);

            ViewBag.IsUserEditingBlocked = IsUserEditingBlocked(user);
            ViewBag.EditingBlockedReason = UserManager.GetEditingBlockedReason(user);

            return View(user);
        }

        public ActionResult SignIn(string redirectUrl)
        {
            return RedirectToAction("Index", "LoginProvider",
                                    new { _mode = "silent", _forceLogin = true, _redirectUrl = redirectUrl });
        }

        public ActionResult SignOut()
        {
            if (IsUserSignedIn)
            {
                // FIXME: need a token for app logins vs web logins as signout of web shouldn't be a sign out of app
                // assign fresh session token for next login
                var userManager = new UserManager();
                userManager.AssignNewSessionToken((int)UserID);
            }

            ClearSignIn();

            return RedirectToAction("Index", "Home");
        }

        private void ClearSignIn()
        {
            //clear cookies
            foreach (var cookieKey in Request.Cookies.Keys)
            {
                Response.Cookies.Delete(cookieKey);
            }

            //clear session
            Session.Clear();
        }

        /// <summary>
        /// Ask the user to confirm that they want to delete their account
        /// </summary>
        [Authorize(Roles = "StandardUser")]
        public ActionResult DeleteAccount()
        {
            return DeleteAccountView(new AccountDeletionModel());
        }

        [Authorize(Roles = "StandardUser"), HttpPost, ValidateAntiForgeryToken]
        public ActionResult DeleteAccount(AccountDeletionModel model)
        {
            if (!model.IsConfirmed)
            {
                ModelState.AddModelError(nameof(model.IsConfirmed), "Please confirm that you want to delete your account.");
            }

            if (IsReadOnlyMode)
            {
                ModelState.AddModelError("", "Accounts can't be deleted while the site is read-only. Please try again later.");
            }

            if (!ModelState.IsValid) return DeleteAccountView(model);

            using var userManager = new UserManager();
            var result = userManager.DeleteAccount((int)UserID, model.RemovePhotos, model.RemoveComments);

            if (result == AccountDeletionResult.NotDeleted)
            {
                ModelState.AddModelError("", "This account can't be deleted.");
                return DeleteAccountView(model);
            }

            ClearSignIn();

            return RedirectToAction("AccountDeleted", new { anonymised = result == AccountDeletionResult.Anonymised });
        }

        private ActionResult DeleteAccountView(AccountDeletionModel model)
        {
            using (var userManager = new UserManager())
            {
                model.PhotoCount = userManager.DataModel.MediaItems.Count(m => m.UserId == UserID);
                model.CommentCount = userManager.DataModel.UserComments.Count(c => c.UserId == UserID);
            }

            return View("DeleteAccount", model);
        }

        /// <summary>
        /// Shown once the account has been deleted and the user has been signed out
        /// </summary>
        public ActionResult AccountDeleted(bool anonymised)
        {
            return View(anonymised);
        }

        [Authorize(Roles = "StandardUser")]
        public ActionResult View(int id)
        {
            var userManager = new UserManager();
            var user = userManager.GetUser(id);
            using (var refDataManager = new ReferenceDataManager())
            {
                ViewBag.CountryList = new SelectList(refDataManager.GetCountries(false), "ID", "Title");
            }
            return View(user);
        }

        [Authorize(Roles = "StandardUser")]
        public ActionResult Edit()
        {
            var userManager = new UserManager();
            var user = userManager.GetUser((int)UserID);

            return View(user);
        }

        [Authorize(Roles = "StandardUser")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Edit(User updateProfile)
        {
            if (ModelState.IsValid)
            {
                try
                {

                    var userManager = new UserManager();
                    var user = userManager.GetUser((int)UserID);

                    bool updatedOK = false;
                    if (user.ID == updateProfile.ID)
                    {
                        updatedOK = userManager.UpdateUserProfile(updateProfile, false);
                    }

                    if (updatedOK)
                    {
                        return RedirectToAction("Index");
                    }
                    else
                    {
                        TempData["UpdateFailed"] = true;
                    }

                }
                catch
                {
                    return View();
                }
            }
            return View(updateProfile);
        }

        [Authorize(Roles = "StandardUser")]
        public ActionResult ChangePassword()
        {
            return View(new PasswordChangeModel { IsCurrentPasswordRequired = IsCurrentPasswordRequired(new UserManager()) });
        }

        /// <summary>
        /// Session value holding the ID of a user who has followed a valid password reset link
        /// </summary>
        public const string PasswordResetUserSessionKey = "PasswordResetUserID";

        /// <summary>
        /// A new password can be set without confirming the old one if the user hasn't set a password yet, or has just followed a password reset link
        /// </summary>
        private bool IsCurrentPasswordRequired(UserManager userManager)
        {
            return userManager.HasPassword((int)UserID) && Session.GetInt32(PasswordResetUserSessionKey) != UserID;
        }

        [Authorize(Roles = "StandardUser"), HttpPost, ValidateAntiForgeryToken]
        public ActionResult ChangePassword(API.Common.Model.PasswordChangeModel model)
        {
            var userManager = new UserManager();

            //decided here rather than by the submitted form
            ModelState.Remove(nameof(model.IsCurrentPasswordRequired));
            model.IsCurrentPasswordRequired = IsCurrentPasswordRequired(userManager);

            if (ModelState.IsValid)
            {
                var passwordChanged = userManager.SetNewPassword((int)UserID, model, model.IsCurrentPasswordRequired);

                model.PasswordResetFailed = !passwordChanged;

                if (passwordChanged)
                {
                    model.PasswordResetCompleted = true;
                    Session.Remove(PasswordResetUserSessionKey);

                    //the password change replaced the session token
                    LoginProviderController.UpdateCookie(HttpContext, "OCMSessionToken", userManager.GetUser((int)UserID).CurrentSessionToken);

                    return RedirectToAction("Index", "Profile");
                }
            }

            return View(model);
        }

        [Authorize(Roles = "StandardUser")]
        public ActionResult Comments()
        {
            UserManager userManager = new UserManager();

            var user = userManager.GetUser((int)UserID);
            using (var commentManager = new UserCommentManager())
            {
                var list = commentManager.GetUserComments(user.ID).OrderByDescending(c => c.DateCreated);
                return View(list);
            }
        }

        [Authorize(Roles = "StandardUser")]
        public ActionResult CommentDelete(int id)
        {
            var user = new UserManager().GetUser((int)UserID);

            if (IsUserEditingBlocked(user)) return EditingBlockedView(user);

            using (var commentManager = new UserCommentManager())
            {
                var list = commentManager.GetUserComments(user.ID);

                //delete comment if owned by this user
                if (list.Where(c => c.User.ID == user.ID && c.ID == id).Any())
                {
                    commentManager.DeleteComment(user.ID, id);
                }
            }

            return RedirectToAction("Comments");
        }

        [Authorize(Roles = "StandardUser")]
        public ActionResult Media()
        {
            UserManager userManager = new UserManager();

            var user = userManager.GetUser((int)UserID);
            var list = new MediaItemManager().GetUserMediaItems(user.ID).OrderByDescending(m => m.DateCreated);
            return View(list);
        }

        [Authorize(Roles = "StandardUser")]
        public ActionResult MediaDelete(int id)
        {
            var user = new UserManager().GetUser((int)UserID);

            if (IsUserEditingBlocked(user)) return EditingBlockedView(user);

            var itemManager = new MediaItemManager();
            var list = itemManager.GetUserMediaItems(user.ID);

            //delete item if owned by this user
            if (list.Where(c => c.User.ID == user.ID && c.ID == id).Any())
            {
                itemManager.DeleteMediaItem(user.ID, id);
            }

            return RedirectToAction("Media");
        }

        [Authorize(Roles = "StandardUser")]
        public async Task<ActionResult> Applications()
        {
            UserManager userManager = new UserManager();

            var user = userManager.GetUser((int)UserID);
            ViewBag.UserProfile = user;

            using (var apps = new RegisteredApplicationManager())
            {
                var summary = new ApplicationSummary();
                summary.RegisteredApplications = (await apps.Search(null, null, 1, 500, user.ID)).ToList();
                summary.AuthorizedApplications = apps.GetUserAuthorizedApplications(user.ID);
                return View(summary);
            }

        }

        [Authorize(Roles = "StandardUser")]
        public ActionResult AppEdit(int? id)
        {
            var app = new RegisteredApplication();
            var userId = (int)UserID;

            if (id != null)
            {
                using (var appManager = new RegisteredApplicationManager())
                {
                    app = appManager.GetRegisteredApplication((int)id, userId);
                }

            }
            else
            {
                app.UserID = userId;
                app.IsEnabled = true;
                app.IsWriteEnabled = true;

            }

            return View("AppEdit", app);
        }

        [Authorize(Roles = "StandardUser")]
        public ActionResult AppGenerateNewKey(int? id)
        {
            var userId = (int)UserID;

            if (id != null)
            {
                using (var appManager = new RegisteredApplicationManager())
                {
                    var app = appManager.GetRegisteredApplication((int)id, userId);

                    if (app != null)
                    {
                        app = appManager.GenerateNewAPIKey((int)id, userId);
                    }
                }

            }

            return RedirectToAction("Applications");
        }


        [Authorize(Roles = "StandardUser")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult AppEdit(RegisteredApplication app)
        {
            if (ModelState.IsValid)
            {

                using (var appManager = new RegisteredApplicationManager())
                {
                    app = appManager.UpdateRegisteredApplication(app, (int)UserID);
                }

                if (app == null) return NotFound();

                return RedirectToAction("Applications", "Profile");
            }

            return View(app);
        }

        #region OCPI Feed Submission

        /// <summary>
        /// Step 1: Show the OCPI feed submission form
        /// </summary>
        [Authorize(Roles = "StandardUser")]
        public ActionResult SubmitOCPI()
        {
            var currentUser = GetCurrentUserProfile();
            if (IsUserEditingBlocked(currentUser)) return EditingBlockedView(currentUser);

            PopulateCountryList();

            // Restore form data if returning from a failed validation
            if (TempData["OCPISubmitDetails"] != null)
            {
                var model = JsonConvert.DeserializeObject<OCPISubmitModel>(TempData["OCPISubmitDetails"].ToString());
                return View(model);
            }

            return View(new OCPISubmitModel { CountryID = 2 });
        }

        /// <summary>
        /// Step 2: Validate the submitted OCPI feed and show results with operator mapping
        /// </summary>
        [Authorize(Roles = "StandardUser")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> ValidateOCPI(OCPISubmitModel model)
        {
            var currentUser = GetCurrentUserProfile();
            if (IsUserEditingBlocked(currentUser)) return EditingBlockedView(currentUser);

            if (!ModelState.IsValid)
            {
                PopulateCountryList();
                return View("SubmitOCPI", model);
            }

            var validator = new OCPIFeedValidator();
            var validationResult = await validator.ValidateFeedAsync(
                model.LocationsEndpointUrl,
                model.AuthorizationHeaderKey,
                model.AuthorizationHeaderValue
            );

            // Apply discovered endpoint and auth settings to the model so later steps store the working configuration.
            if (!string.IsNullOrEmpty(validationResult.ResolvedLocationsEndpointUrl))
            {
                model.LocationsEndpointUrl = validationResult.ResolvedLocationsEndpointUrl;
            }

            if (!string.IsNullOrEmpty(validationResult.ResolvedAuthHeaderKey))
            {
                model.AuthorizationHeaderKey = validationResult.ResolvedAuthHeaderKey;
            }

            model.AuthorizationHeaderValuePrefix = validationResult.ResolvedAuthHeaderValuePrefix;

            // Fetch available operators for the mapping dropdown
            var operators = new OperatorInfoManager().GetOperators();

            string countryIsoCode;
            using (var refDataManager = new ReferenceDataManager())
            {
                countryIsoCode = refDataManager.GetCountries(false).FirstOrDefault(c => c.ID == model.CountryID)?.ISOCode;
            }

            // Try to auto-match discovered operators to existing OCM operators
            foreach (var discovered in validationResult.DiscoveredOperators)
            {
                var match = OperatorInfoManager.FindBestMatch(operators, discovered.Name, countryIsoCode);

                if (match != null)
                {
                    discovered.MappedOperatorId = match.ID;
                }
                else
                {
                    discovered.IsNewOperator = true;
                }
            }

            var validateModel = new OCPIValidateModel
            {
                SubmitDetails = model,
                ValidationResult = validationResult,
                AvailableOperators = operators,
                OperatorMappings = validationResult.DiscoveredOperators
                    .ToDictionary(o => o.Name, o => o.MappedOperatorId ?? 0)
            };

            // Store submit details in TempData for the next step
            TempData["OCPISubmitDetails"] = JsonConvert.SerializeObject(model);
            TempData["OCPIValidationResult"] = JsonConvert.SerializeObject(validationResult);

            return View(validateModel);
        }

        /// <summary>
        /// Step 3: Show the confirmation page with data sharing agreement
        /// </summary>
        [Authorize(Roles = "StandardUser")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ConfirmOCPI(OCPIValidateModel model)
        {
            var currentUser = GetCurrentUserProfile();
            if (IsUserEditingBlocked(currentUser)) return EditingBlockedView(currentUser);

            // Recover submit details from TempData
            OCPISubmitModel submitDetails;
            OCPIValidationResult validationResult;

            if (TempData["OCPISubmitDetails"] != null)
            {
                submitDetails = JsonConvert.DeserializeObject<OCPISubmitModel>(TempData["OCPISubmitDetails"].ToString());
                validationResult = JsonConvert.DeserializeObject<OCPIValidationResult>(TempData["OCPIValidationResult"].ToString());
            }
            else
            {
                return RedirectToAction("SubmitOCPI");
            }

            var operatorMappings = model.OperatorMappings ?? new Dictionary<string, int>();

            var confirmModel = new OCPIConfirmModel
            {
                SubmitDetails = submitDetails,
                ValidationResult = validationResult,
                OperatorMappings = operatorMappings,

                // A feed with one operator defaults to it. Zero means a new operator is required, so there is
                // nothing to default to until an admin has added one.
                DefaultOperatorId = operatorMappings.Count == 1 && operatorMappings.Values.Single() > 0
                    ? operatorMappings.Values.Single()
                    : null
            };

            // Persist for the final submit
            TempData["OCPISubmitDetails"] = JsonConvert.SerializeObject(submitDetails);
            TempData["OCPIValidationResult"] = JsonConvert.SerializeObject(validationResult);
            TempData["OCPIOperatorMappings"] = JsonConvert.SerializeObject(confirmModel.OperatorMappings);
            TempData["OCPIDefaultOperatorId"] = confirmModel.DefaultOperatorId;

            return View(confirmModel);
        }

        /// <summary>
        /// Final step: create the DataProvider and OCPI config
        /// </summary>
        [Authorize(Roles = "StandardUser")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult CompleteOCPI(OCPIConfirmModel model)
        {
            var currentUser = GetCurrentUserProfile();
            if (IsUserEditingBlocked(currentUser)) return EditingBlockedView(currentUser);

            if (!model.AcceptedDataSharingAgreement)
            {
                ModelState.AddModelError(nameof(model.AcceptedDataSharingAgreement), "You must accept the data sharing agreement.");
            }

            // Recover state from TempData
            OCPISubmitModel submitDetails;
            OCPIValidationResult validationResult;
            Dictionary<string, int> operatorMappings;
            int? defaultOperatorId;

            try
            {
                submitDetails = JsonConvert.DeserializeObject<OCPISubmitModel>(TempData["OCPISubmitDetails"]?.ToString());
                validationResult = JsonConvert.DeserializeObject<OCPIValidationResult>(TempData["OCPIValidationResult"]?.ToString());
                operatorMappings = JsonConvert.DeserializeObject<Dictionary<string, int>>(TempData["OCPIOperatorMappings"]?.ToString());
                defaultOperatorId = TempData["OCPIDefaultOperatorId"] as int?;
            }
            catch
            {
                return RedirectToAction("SubmitOCPI");
            }

            // the feed can replace the submitted endpoint with one of its own, so the details are checked again here,
            // and a feed which failed validation can't be submitted by skipping ahead to this step
            var submissionErrors = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
            if (submitDetails == null
                || validationResult?.IsValid != true
                || !System.ComponentModel.DataAnnotations.Validator.TryValidateObject(
                    submitDetails,
                    new System.ComponentModel.DataAnnotations.ValidationContext(submitDetails),
                    submissionErrors,
                    validateAllProperties: true))
            {
                return View("OCPISubmissionResult", new OCPISubmissionResultModel
                {
                    IsSuccess = false,
                    ProviderName = submitDetails?.ProviderName,
                    Message = submissionErrors.Any()
                        ? string.Join(" ", submissionErrors.Select(e => e.ErrorMessage))
                        : "The OCPI feed has to be validated successfully before it can be submitted."
                });
            }

            if (!ModelState.IsValid)
            {
                var confirmModel = new OCPIConfirmModel
                {
                    SubmitDetails = submitDetails,
                    ValidationResult = validationResult,
                    OperatorMappings = operatorMappings,
                    DefaultOperatorId = defaultOperatorId
                };
                // Re-persist for retry
                TempData["OCPISubmitDetails"] = JsonConvert.SerializeObject(submitDetails);
                TempData["OCPIValidationResult"] = JsonConvert.SerializeObject(validationResult);
                TempData["OCPIOperatorMappings"] = JsonConvert.SerializeObject(operatorMappings);
                TempData["OCPIDefaultOperatorId"] = defaultOperatorId;
                return View("ConfirmOCPI", confirmModel);
            }

            // Build OCPI provider config JSON
            var providerConfig = new
            {
                ProviderName = submitDetails.ProviderName.ToLower().Replace(" ", "-"),
                OutputNamePrefix = submitDetails.ProviderName.ToLower().Replace(" ", "-"),
                Description = $"User-submitted OCPI feed: {submitDetails.ProviderName}",
                DataProviderId = 0, // replaced below once the DataProvider has been created
                LocationsEndpointUrl = submitDetails.LocationsEndpointUrl,
                AuthHeaderKey = submitDetails.AuthorizationHeaderKey,
                AuthHeaderValuePrefix = submitDetails.AuthorizationHeaderValuePrefix,
                CredentialKey = (string)null, // set below, as it includes the agreement ID
                DefaultOperatorId = defaultOperatorId,
                IsAutoRefreshed = true,
                IsProductionReady = false, // pending admin approval
                // IsApprovedImport on the data provider is the approval gate, so a new submission is left
                // enabled. IsEnabled is the admin switch for parking a config which should not be used.
                IsEnabled = true,
                AllowDuplicatePOIWithDifferentOperator = true,
                OperatorMappings = operatorMappings?.Where(m => m.Value > 0).ToDictionary(m => m.Key, m => m.Value) ?? new Dictionary<string, int>(),
                ExcludedLocationIds = new List<string>(),
                // Track new operators that need to be created
                NewOperatorsRequired = operatorMappings?.Where(m => m.Value == 0).Select(m => m.Key).ToList() ?? new List<string>(),
                SubmittedByUserId = (int)UserID,
                SubmittedDate = DateTime.UtcNow,
                ValidationSummary = new
                {
                    validationResult.LocationCount,
                    validationResult.EvseCount,
                    validationResult.DiscoveredCountries
                }
            };

            var configJson = JsonConvert.SerializeObject(providerConfig, Formatting.Indented);

            // Create the DataProvider
            try
            {
                using var agreementManager = new DataSharingAgreementManager();
                var agreement = agreementManager.CreateAgreement(new DataSharingAgreement
                {
                    CompanyName = submitDetails.CompanyName,
                    CountryID = submitDetails.CountryID,
                    RepresentativeName = submitDetails.RepresentativeName,
                    ContactEmail = submitDetails.ContactEmail,
                    WebsiteURL = submitDetails.WebsiteUrl,
                    DataFeedType = submitDetails.DataFeedType,
                    DataFeedURL = submitDetails.LocationsEndpointUrl,
                    DataLicense = "CC0",
                    Credentials = submitDetails.AuthorizationHeaderValue,
                    Comments = $"OCPI feed submission for provider '{submitDetails.ProviderName}'"
                }, (int)UserID);

                using var dpManager = new DataProviderManager();
                var dataProvider = dpManager.CreateOCPIDataProvider(
                    title: submitDetails.ProviderName,
                    websiteUrl: submitDetails.WebsiteUrl,
                    license: "Licensed under CC0 by data sharing agreement",
                    ocpiConfigJson: configJson,
                    submittedByUserId: (int)UserID,
                    dataSharingAgreementId: agreement.ID
                );

                // the config can only name its provider once the provider exists, and it cannot be imported without it
                var storedConfig = Newtonsoft.Json.Linq.JObject.FromObject(providerConfig);
                storedConfig["DataProviderId"] = dataProvider.ID;

                if (!string.IsNullOrWhiteSpace(submitDetails.AuthorizationHeaderValue))
                {
                    // including the agreement ID means a submission can't name the stored credential of another provider
                    storedConfig["CredentialKey"] = OCPICredentialNaming.BuildCredentialKey($"{submitDetails.ProviderName} {agreement.ID}");
                }

                dpManager.UpdateImportConfig(dataProvider.ID, storedConfig.ToString(Formatting.Indented));

                return View("OCPISubmissionResult", new OCPISubmissionResultModel
                {
                    IsSuccess = true,
                    DataProviderId = dataProvider.ID,
                    ProviderName = submitDetails.ProviderName,
                    Message = "Your OCPI feed has been submitted successfully and is pending admin review."
                });
            }
            catch (Exception ex)
            {
                return View("OCPISubmissionResult", new OCPISubmissionResultModel
                {
                    IsSuccess = false,
                    ProviderName = submitDetails.ProviderName,
                    Message = $"An error occurred while creating your submission: {ex.Message}"
                });
            }
        }

        private void PopulateCountryList()
        {
            using (var refDataManager = new ReferenceDataManager())
            {
                ViewBag.CountryList = new SelectList(refDataManager.GetCountries(false), "ID", "Title");
            }
        }

        #endregion
    }
}