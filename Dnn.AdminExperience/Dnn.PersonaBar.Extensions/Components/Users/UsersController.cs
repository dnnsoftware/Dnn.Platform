// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information
namespace Dnn.PersonaBar.Users.Components
{
    using System;
    using System.Collections.Generic;
    using System.Data;
    using System.Diagnostics.CodeAnalysis;
    using System.Globalization;
    using System.Linq;
    using System.Net;
    using System.Threading;
    using System.Web.Security;

    using Dnn.PersonaBar.Users.Components.Contracts;
    using Dnn.PersonaBar.Users.Components.Dto;
    using Dnn.PersonaBar.Users.Components.Helpers;
    using DotNetNuke.Common;
    using DotNetNuke.Common.Utilities;
    using DotNetNuke.Data;
    using DotNetNuke.Entities.Portals;
    using DotNetNuke.Entities.Users;
    using DotNetNuke.Entities.Users.Membership;
    using DotNetNuke.Framework;
    using DotNetNuke.Instrumentation;
    using DotNetNuke.Security.Membership;
    using DotNetNuke.Security.Roles;
    using DotNetNuke.Services.Exceptions;
    using DotNetNuke.Services.Localization;
    using DotNetNuke.Services.Mail;

    using Microsoft.Extensions.Logging;

    using MembershipProvider = DotNetNuke.Security.Membership.MembershipProvider;

    public class UsersController : ServiceLocator<IUsersController, UsersController>, IUsersController
    {
        private static readonly ILogger Logger = DnnLoggingController.GetLogger<Services.UsersController>();

        private static PortalSettings PortalSettings => PortalSettings.Current;

        public static UserInfo GetUser(int userId, PortalSettings portalSettings, UserInfo userInfo, out KeyValuePair<HttpStatusCode, string> response)
        {
            response = default(KeyValuePair<HttpStatusCode, string>);
            var user = UserController.Instance.GetUserById(portalSettings.PortalId, userId);
            if (user == null)
            {
                response = new KeyValuePair<HttpStatusCode, string>(HttpStatusCode.NotFound, Localization.GetString("UserNotFound", Constants.LocalResourcesFile));
                return null;
            }

            if (!IsAdmin(user, portalSettings))
            {
                return user;
            }

            if ((user.IsSuperUser && !userInfo.IsSuperUser) || !IsAdmin(portalSettings))
            {
                response = new KeyValuePair<HttpStatusCode, string>(HttpStatusCode.Unauthorized, Localization.GetString("InSufficientPermissions", Constants.LocalResourcesFile));
                return null;
            }

            if (user.IsSuperUser)
            {
                user = UserController.Instance.GetUserById(Null.NullInteger, userId);
            }

            return user;
        }

        public static bool IsAdmin(PortalSettings portalSettings)
        {
            var user = UserController.Instance.GetCurrentUserInfo();
            return user.IsSuperUser || user.IsInRole(portalSettings.AdministratorRoleName);
        }

        /// <inheritdoc />
        public IEnumerable<UserBasicDto> GetUsers(GetUsersContract usersContract, bool isSuperUser, out int totalRecords)
        {
            return this.GetUsersFromDb(usersContract, isSuperUser, out totalRecords) ?? new List<UserBasicDto>();
        }

        /// <inheritdoc />
        public IEnumerable<KeyValuePair<string, int>> GetUserFilters(bool isSuperUser = false)
        {
            var userFilters = new List<KeyValuePair<string, int>>();
            foreach (var filter in Enum.GetValues(typeof(UserFilters)).Cast<UserFilters>())
            {
                userFilters.Add(
                    new KeyValuePair<string, int>(
                        Localization.GetString(Convert.ToString(filter, CultureInfo.InvariantCulture), Constants.LocalResourcesFile), (int)filter));
            }

            if (!isSuperUser)
            {
                userFilters.Remove(userFilters.FirstOrDefault(x => x.Value == (int)UserFilters.SuperUsers));
            }

            if (!PortalSettings.DataConsentActive)
            {
                userFilters.Remove(userFilters.FirstOrDefault(x => x.Value == (int)UserFilters.HasAgreedToTerms));
                userFilters.Remove(userFilters.FirstOrDefault(x => x.Value == (int)UserFilters.HasNotAgreedToTerms));
                userFilters.Remove(userFilters.FirstOrDefault(x => x.Value == (int)UserFilters.RequestedRemoval));
            }

            userFilters.Remove(userFilters.FirstOrDefault(x => x.Value == (int)UserFilters.RegisteredUsers)); // Temporarily removed registered users.
            return userFilters;
        }

        /// <inheritdoc />
        public UserDetailDto GetUserDetail(int portalId, int userId)
        {
            var user = UserController.Instance.GetUserById(portalId, userId);
            if (user == null)
            {
                return null;
            }

            user.PortalID = portalId;
            return new UserDetailDto(user);
        }

        /// <inheritdoc />
        public bool ChangePassword(int portalId, int userId, string newPassword)
        {
            if (MembershipProviderConfig.RequiresQuestionAndAnswer)
            {
                throw new InvalidOperationException(Localization.GetString("CannotChangePassword", Constants.LocalResourcesFile));
            }

            var user = UserController.Instance.GetUserById(portalId, userId);
            if (user == null)
            {
                return false;
            }

            var membershipPasswordController = new MembershipPasswordController();
            var settings = new MembershipPasswordSettings(user.PortalID);

            if (settings.EnableBannedList)
            {
                if (membershipPasswordController.FoundBannedPassword(newPassword) || user.Username == newPassword)
                {
                    throw new InvalidPasswordException(Localization.GetString("PasswordResetFailed", Constants.LocalResourcesFile));
                }
            }

            // check new password is not in history
            if (membershipPasswordController.IsPasswordInHistory(user.UserID, user.PortalID, newPassword, false))
            {
                throw new InvalidPasswordException(Localization.GetString("PasswordResetFailed_PasswordInHistory", Constants.LocalResourcesFile));
            }

            try
            {
                var passwordChanged = UserController.ResetAndChangePassword(user, newPassword);
                if (!passwordChanged)
                {
                    throw new InvalidPasswordException(Localization.GetString("PasswordResetFailed", Constants.LocalResourcesFile));
                }

                return true;
            }
            catch (MembershipPasswordException exc)
            {
                // Password Answer missing
                Logger.ComponentsUsersControllerChangePasswordMembershipPasswordException(exc);
                throw new InvalidPasswordException(Localization.GetString("PasswordInvalid", Constants.LocalResourcesFile), exc);
            }
            catch (ThreadAbortException)
            {
                return true;
            }
            catch (InvalidPasswordException exc)
            {
                // Password validation has failed
                Logger.ComponentsUsersControllerChangePasswordInvalidPasswordException(exc);
                throw new InvalidPasswordException(Localization.GetString("PasswordResetFailed", Constants.LocalResourcesFile), exc);
            }
            catch (Exception exc)
            {
                // Fail
                Logger.ComponentsUsersControllerChangePasswordGeneralException(exc);
                throw new InvalidPasswordException(Localization.GetString("PasswordResetFailed", Constants.LocalResourcesFile), exc);
            }
        }

        /// <inheritdoc />
        [SuppressMessage("Microsoft.Naming", "CA1725:ParameterNamesShouldMatchBaseDeclaration", Justification = "Breaking change")]
        public UserBasicDto UpdateUserBasicInfo(UserBasicDto userBasicDto, int requestPortalId = -1)
        {
            int portalId = PortalSettings.PortalId;
            PortalSettings requestPortalSettings = PortalSettings;

            if (requestPortalId != -1)
            {
                portalId = requestPortalId;
                requestPortalSettings = new PortalSettings(portalId);
            }

            var user = UserController.Instance.GetUser(portalId, userBasicDto.UserId);

            if (user == null)
            {
                throw new ArgumentException("UserNotExist");
            }

            if (userBasicDto.UserId == requestPortalSettings.AdministratorId)
            {
                // Clear the Portal Cache
                DataCache.ClearPortalCache(portalId, true);
            }

            if (user.IsSuperUser)
            {
                DataCache.ClearHostCache(true);
            }

            user.DisplayName = userBasicDto.Displayname;
            user.Email = userBasicDto.Email;
            user.FirstName = !string.IsNullOrEmpty(userBasicDto.Firstname) ? userBasicDto.Firstname : user.FirstName;
            user.LastName = !string.IsNullOrEmpty(userBasicDto.Lastname) ? userBasicDto.Lastname : user.LastName;

            // Update DisplayName to conform to Format
            if (!string.IsNullOrEmpty(requestPortalSettings.Registration.DisplayNameFormat))
            {
                user.UpdateDisplayName(requestPortalSettings.Registration.DisplayNameFormat);
            }

            // either update the username or update the user details
            // only call ChangeUsername when the username has actually changed
            if (userBasicDto.Username != user.Username && CanUpdateUsername(user) && !requestPortalSettings.Registration.UseEmailAsUserName)
            {
                UserController.ChangeUsername(user.UserID, userBasicDto.Username);
                user.Username = userBasicDto.Username;
            }

            // DNN-5874 Check if unique display name is required
            if (requestPortalSettings.Registration.RequireUniqueDisplayName)
            {
                var usersWithSameDisplayName = (List<UserInfo>)MembershipProvider.Instance().GetUsersBasicSearch(portalId, 0, 2, "DisplayName", true, "DisplayName", user.DisplayName);
                if (usersWithSameDisplayName.Any(u => u.UserID != user.UserID))
                {
                    throw new ArgumentException("DisplayNameNotUnique");
                }
            }

            UserController.UpdateUser(portalId, user);

            if (requestPortalSettings.Registration.UseEmailAsUserName && (!user.Username.Equals(user.Email, StringComparison.OrdinalIgnoreCase)))
            {
                UserController.ChangeUsername(user.UserID, user.Email);
            }

            return
                UserBasicDto.FromUserInfo(UserController.Instance.GetUser(requestPortalSettings.PortalId, userBasicDto.UserId));
        }

        /// <inheritdoc />
        public UserRoleDto SaveUserRole(int portalId, UserInfo currentUserInfo, UserRoleDto userRoleDto, bool notifyUser, bool isOwner)
        {
            PortalSettings portalSettings = PortalSettings;

            if (PortalSettings.PortalId != portalId)
            {
                portalSettings = GetPortalSettings(portalId);
            }

            if (!UserRoleDto.AllowExpiredRole(portalSettings, userRoleDto.UserId, userRoleDto.RoleId))
            {
                userRoleDto.StartTime = userRoleDto.ExpiresTime = Null.NullDate;
            }

            var user = UserController.Instance.GetUserById(portalId, userRoleDto.UserId);
            var role = RoleController.Instance.GetRoleById(portalId, userRoleDto.RoleId);
            if (role is not { Status: RoleStatus.Approved })
            {
                throw new RoleNotApprovedException(Localization.GetString("RoleIsNotApproved", Constants.LocalResourcesFile));
            }

            if (currentUserInfo.IsSuperUser || currentUserInfo.Roles.Contains(portalSettings.AdministratorRoleName) ||
                (!currentUserInfo.IsSuperUser && !currentUserInfo.Roles.Contains(portalSettings.AdministratorRoleName) &&
                 role.RoleType != RoleType.Administrator))
            {
                if (role.SecurityMode != SecurityMode.SocialGroup && role.SecurityMode != SecurityMode.Both)
                {
                    isOwner = false;
                }

                RoleController.AddUserRole(user, role, portalSettings, RoleStatus.Approved, userRoleDto.StartTime, userRoleDto.ExpiresTime, notifyUser, isOwner);
                var addedRole = RoleController.Instance.GetUserRole(portalId, userRoleDto.UserId, userRoleDto.RoleId);

                return new UserRoleDto
                {
                    UserId = addedRole.UserID,
                    RoleId = addedRole.RoleID,
                    DisplayName = addedRole.FullName,
                    RoleName = addedRole.RoleName,
                    StartTime = addedRole.EffectiveDate,
                    ExpiresTime = addedRole.ExpiryDate,
                    AllowExpired = UserRoleDto.AllowExpiredRole(portalSettings, user.UserID, role.RoleID),
                    AllowDelete = RoleController.CanRemoveUserFromRole(portalSettings, user.UserID, role.RoleID),
                };
            }

            throw new SecurityException(Localization.GetString("InSufficientPermissions", Constants.LocalResourcesFile));
        }

        /// <inheritdoc />
        public bool ForceChangePassword(UserInfo userInfo, int portalId, bool notify)
        {
            if (MembershipProviderConfig.PasswordRetrievalEnabled || MembershipProviderConfig.PasswordResetEnabled)
            {
                var canSend = UserController.ResetPasswordToken(userInfo, notify);
                if (canSend || !notify)
                {
                    userInfo.Membership.UpdatePassword = true;

                    // Update User
                    UserController.UpdateUser(portalId, userInfo);
                    return true;
                }
            }

            return false;
        }

        /// <inheritdoc />
        public void AddUserToRoles(UserInfo currentUserInfo, int userId, int portalId, string roleNames, string roleDelimiter = ",", DateTime? effectiveDate = null, DateTime? expiryDate = null)
        {
            var effDate = effectiveDate.GetValueOrDefault(Null.NullDate);
            var expDate = expiryDate.GetValueOrDefault(Null.NullDate);

            // get the specified RoleName
            var roleController = new RoleController();
            var lstRoles = roleNames.Split(roleDelimiter.ToCharArray(), StringSplitOptions.RemoveEmptyEntries);
            foreach (var curRole in lstRoles)
            {
                var role = roleController.GetRoleByName(portalId, curRole);
                if (role == null)
                {
                    continue;
                }

                var userRoleDto = new UserRoleDto
                {
                    RoleId = role.RoleID,
                    UserId = userId,
                    StartTime = effDate,
                    ExpiresTime = expDate,
                    RoleName = curRole,
                };
                Instance.SaveUserRole(portalId, currentUserInfo, userRoleDto, false, false);
            }
        }

        /// <inheritdoc />
        public IList<UserRoleInfo> GetUserRoles(UserInfo user, string keyword, out int total, int pageIndex = -1, int pageSize = -1)
        {
            var roles = RoleController.Instance.GetUserRoles(user, true);
            if (!string.IsNullOrEmpty(keyword))
            {
                roles = roles.Where(u => u.FullName.StartsWith(keyword, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            total = roles.Count;
            pageSize = pageSize > 0 && pageSize < 500 ? pageSize : 500;
            return pageIndex == -1 ? roles : roles.Skip(pageIndex * pageSize).Take(pageSize).ToList();
        }

        /// <inheritdoc />
        public IList<UserPortalDto> GetUserPortals(int userId, string keyword, out int total, int pageIndex = -1, int pageSize = -1)
        {
            var portals = PortalController.GetPortalsByUser(DataProvider.Instance(), userId)
                .Cast<PortalInfo>()
                .ToList();

            if (!string.IsNullOrEmpty(keyword))
            {
                portals = portals
                    .Where(p => p.PortalName.StartsWith(keyword, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            total = portals.Count;
            pageSize = pageSize > 0 && pageSize < 500 ? pageSize : 500;
            var page = pageIndex == -1 ? portals : portals.Skip(pageIndex * pageSize).Take(pageSize).ToList();
            return page.Select(p => UserPortalDto.FromPortalInfo(userId, p)).ToList();
        }

        /// <inheritdoc />
        public UserPortalDto AddUserToPortal(int userId, int portalId)
        {
            var destinationPortal = PortalController.Instance.GetPortal(portalId);
            if (destinationPortal == null)
            {
                throw new ArgumentException(Localization.GetString("PortalNotFound", Constants.LocalResourcesFile));
            }

            var existingPortals = PortalController.GetPortalsByUser(DataProvider.Instance(), userId)
                .Cast<PortalInfo>()
                .ToList();
            if (existingPortals.Any(p => p.PortalID == portalId))
            {
                throw new InvalidOperationException(Localization.GetString("UserAlreadyInPortal", Constants.LocalResourcesFile));
            }

            var sourcePortalId = existingPortals.FirstOrDefault()?.PortalID ?? PortalSettings.PortalId;
            var user = UserController.Instance.GetUserById(sourcePortalId, userId);
            if (user == null)
            {
                throw new ArgumentException(Localization.GetString("UserNotFound", Constants.LocalResourcesFile));
            }

            UserController.CopyUserToPortal(user, destinationPortal, mergeUser: true);

            return UserPortalDto.FromPortalInfo(userId, destinationPortal);
        }

        /// <inheritdoc />
        public void RemoveUserFromPortal(int userId, int portalId)
        {
            var user = UserController.Instance.GetUserById(portalId, userId);
            if (user == null)
            {
                throw new ArgumentException(Localization.GetString("UserNotFound", Constants.LocalResourcesFile));
            }

            UserController.RemoveUser(user);
        }

        /// <inheritdoc />
        public IEnumerable<UserInfo> GetUsersInRole(PortalSettings portalSettings, string roleName, out int total, out KeyValuePair<HttpStatusCode, string> message, int pageIndex = -1, int pageSize = -1)
        {
            message = default(KeyValuePair<HttpStatusCode, string>);
            total = 0;
            var role = RoleController.Instance.GetRoleByName(portalSettings.PortalId, roleName);
            if (role == null)
            {
                message = new KeyValuePair<HttpStatusCode, string>(HttpStatusCode.NotFound, Localization.GetString("RoleNotFound", Constants.LocalResourcesFile));
                return null;
            }

            if (role.RoleID == PortalSettings.AdministratorRoleId && !IsAdmin(portalSettings))
            {
                message = new KeyValuePair<HttpStatusCode, string>(HttpStatusCode.BadRequest, Localization.GetString("InvalidRequest", Constants.LocalResourcesFile));
                return null;
            }

            var users = RoleController.Instance.GetUsersByRole(portalSettings.PortalId, role.RoleName);
            total = users.Count;
            var startIndex = pageIndex * pageSize;
            return users.Skip(startIndex).Take(pageSize);
        }

        /// <inheritdoc />
        public void UpdateAuthorizeStatus(UserInfo userInfo, int portalId, bool authorized)
        {
            userInfo.Membership.Approved = authorized;

            // Update User
            UserController.UpdateUser(portalId, userInfo);
            if (authorized)
            {
                // Update User Roles if needed
                if (!userInfo.IsSuperUser && userInfo.IsInRole("Unverified Users") &&
                    PortalSettings.UserRegistration == (int)Globals.PortalRegistrationType.VerifiedRegistration)
                {
                    UserController.ApproveUser(userInfo);
                }

                Mail.SendMail(userInfo, MessageType.UserAuthorized, PortalSettings);
            }
            else if (PortalController.GetPortalSettingAsBoolean("AlwaysSendUserUnAuthorizedEmail", portalId, false))
            {
                Mail.SendMail(userInfo, MessageType.UserUnAuthorized, PortalSettings);
            }
        }

        /// <inheritdoc />
        protected override Func<IUsersController> GetFactory()
        {
            return () => new UsersController();
        }

        protected virtual IDataReader CallGetUsersBySearchTerm(GetUsersContract usersContract, bool? includeAuthorized, bool? includeDeleted, bool? includeSuperUsers, bool? hasAgreedToTerms, bool? requestsRemoval)
        {
            var parsedSearchText = string.IsNullOrEmpty(usersContract.SearchText) ? string.Empty : SearchTextFilter.CleanWildcards(usersContract.SearchText.Trim());

            return DataProvider.Instance().ExecuteReader(
                    "Personabar_GetUsersBySearchTerm",
                    usersContract.PortalId,
                    string.IsNullOrEmpty(usersContract.SortColumn) ? "Joined" : usersContract.SortColumn,
                    usersContract.SortAscending,
                    usersContract.PageIndex,
                    usersContract.PageSize,
                    parsedSearchText,
                    includeAuthorized,
                    includeDeleted,
                    includeSuperUsers,
                    hasAgreedToTerms,
                    requestsRemoval);
        }

        private static IEnumerable<UserBasicDto> GetSortedUsers(IEnumerable<UserBasicDto> users, string sortColumn, bool sortAscending = false)
        {
            switch (sortColumn?.ToLowerInvariant())
            {
                case "displayname":
                    return sortAscending
                        ? users.OrderBy(x => x.Displayname)
                        : users.OrderByDescending(x => x.Displayname);
                case "email":
                    return sortAscending
                        ? users.OrderBy(x => x.Email)
                        : users.OrderByDescending(x => x.Email);
                default:
                    return sortAscending
                        ? users.OrderBy(x => x.CreatedOnDate)
                        : users.OrderByDescending(x => x.CreatedOnDate);
            }
        }

        private static IEnumerable<UserInfo> GetPagedUsers(IEnumerable<UserInfo> users, int pageSize, int pageIndex)
        {
            return
                users.Skip(pageIndex * pageSize).Take(pageSize);
        }

        private static bool IsAdmin(UserInfo user, PortalSettings portalSettings)
        {
            return user.IsSuperUser || user.IsInRole(portalSettings.AdministratorRoleName);
        }

        private static bool CanUpdateUsername(UserInfo user)
        {
            // can only update username if a host/admin and account being managed is not a superuser
            if (UserController.Instance.GetCurrentUserInfo().IsSuperUser)
            {
                // only allow updates for non-superuser accounts
                if (!user.IsSuperUser)
                {
                    return true;
                }
            }

            // if an admin, check if the user is only within this portal
            if (UserController.Instance.GetCurrentUserInfo().IsInRole(PortalSettings.AdministratorRoleName))
            {
                // only allow updates for non-superuser accounts
                if (user.IsSuperUser)
                {
                    return false;
                }

                if (PortalController.GetPortalsByUser(user.UserID).Count == 1)
                {
                    return true;
                }
            }

            return false;
        }

        private static PortalSettings GetPortalSettings(int portalId)
        {
            var portalSettings = new PortalSettings(portalId);
            var portalAliases = PortalAliasController.Instance.GetPortalAliasesByPortalId(portalId);
            portalSettings.PrimaryAlias = portalAliases.FirstOrDefault(a => a.IsPrimary);
            portalSettings.PortalAlias = PortalAliasController.Instance.GetPortalAlias(portalSettings.DefaultPortalAlias);
            return portalSettings;
        }

        private IEnumerable<UserBasicDto> GetUsersFromDb(GetUsersContract usersContract, bool isSuperUser, out int totalRecords)
        {
            totalRecords = 0;
            IEnumerable<UserBasicDto> users = null;

            var portalId = usersContract.PortalId;
            var pageIndex = usersContract.PageIndex;
            var pageSize = usersContract.PageSize;

            switch (usersContract.Filter)
            {
                case UserFilters.All:
                    users = this.GetUsers(usersContract, null, null, isSuperUser ? null : (bool?)false, null, null, out totalRecords);
                    break;
                case UserFilters.Authorized:
                    users = this.GetUsers(usersContract, true, false, isSuperUser ? null : (bool?)false, null, null, out totalRecords);
                    break;
                case UserFilters.SuperUsers:
                    if (isSuperUser)
                    {
                        users = this.GetUsers(usersContract, null, null, true, null, null, out totalRecords);
                    }

                    break;
                case UserFilters.UnAuthorized:
                    users = this.GetUsers(usersContract, false, false, isSuperUser ? null : (bool?)false, null, null, out totalRecords);
                    break;
                case UserFilters.Deleted:
                    users = this.GetUsers(usersContract, null, true, isSuperUser ? null : (bool?)false, null, null, out totalRecords);
                    break;
                case UserFilters.HasAgreedToTerms:
                    users = this.GetUsers(usersContract, null, null, false, true, null, out totalRecords);
                    break;
                case UserFilters.HasNotAgreedToTerms:
                    users = this.GetUsers(usersContract, null, null, false, false, null, out totalRecords);
                    break;
                case UserFilters.RequestedRemoval:
                    users = this.GetUsers(usersContract, null, null, false, null, true, out totalRecords);
                    break;
                case UserFilters.RegisteredUsers:
                    {
                        IList<UserInfo> userInfos = RoleController.Instance.GetUsersByRole(
                            portalId,
                            PortalController.Instance.GetCurrentSettings().RegisteredRoleName);
                        if (!isSuperUser)
                        {
                            userInfos = (IList<UserInfo>)userInfos?.Where(x => !x.IsSuperUser);
                        }

                        if (userInfos != null)
                        {
                            totalRecords = userInfos.Count;
                            users = GetSortedUsers(
                                GetPagedUsers(userInfos, pageSize, pageIndex)?.Select(UserBasicDto.FromUserInfo),
                                usersContract.SortColumn,
                                usersContract.SortAscending);
                        }

                        break;
                    }

                default:
                    throw new ArgumentOutOfRangeException(nameof(usersContract), usersContract, $"Filter was an unexpected value, supported values include {nameof(UserFilters.All)}, {nameof(UserFilters.Authorized)}, {nameof(UserFilters.SuperUsers)}, {nameof(UserFilters.UnAuthorized)}, {nameof(UserFilters.Deleted)}, {nameof(UserFilters.HasAgreedToTerms)}, {nameof(UserFilters.HasNotAgreedToTerms)}, {nameof(UserFilters.RequestedRemoval)}, and {nameof(UserFilters.RegisteredUsers)}.");
            }

            return users;
        }

        private List<UserBasicDto2> GetUsers(GetUsersContract usersContract, bool? includeAuthorized, bool? includeDeleted, bool? includeSuperUsers, bool? hasAgreedToTerms, bool? requestsRemoval, out int totalRecords)
        {
            var parsedSearchText = string.IsNullOrEmpty(usersContract.SearchText) ? string.Empty : SearchTextFilter.CleanWildcards(usersContract.SearchText.Trim());

            usersContract.SearchText = $"{parsedSearchText}*";

            var records = CBO.FillCollection<UserBasicDto2>(
                this.CallGetUsersBySearchTerm(
                    usersContract,
                    includeAuthorized,
                    includeDeleted,
                    includeSuperUsers,
                    hasAgreedToTerms,
                    requestsRemoval));

            foreach (var user in records)
            {
                user.PopulateAvatarUrl();
            }

            totalRecords = records.Count == 0 ? 0 : records[0].TotalCount;
            return records;
        }
    }
}
