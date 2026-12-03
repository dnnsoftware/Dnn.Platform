// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace Dnn.PersonaBar.Users.Components
{
    using System;
    using System.Collections.Generic;
    using System.Net;

    using Dnn.PersonaBar.Users.Components.Contracts;
    using Dnn.PersonaBar.Users.Components.Dto;
    using DotNetNuke.Entities.Portals;
    using DotNetNuke.Entities.Users;

    public interface IUsersController
    {
        IEnumerable<UserBasicDto> GetUsers(GetUsersContract usersContract, bool isSuperUser, out int totalRecords);

        IEnumerable<KeyValuePair<string, int>> GetUserFilters(bool isSuperUser = false);

        UserDetailDto GetUserDetail(int portalId, int userId);

        bool ChangePassword(int portalId, int userId, string newPassword);

        UserBasicDto UpdateUserBasicInfo(UserBasicDto userBasicDto, int portalId = -1);

        UserRoleDto SaveUserRole(int portalId, UserInfo currentUserInfo, UserRoleDto userRoleDto, bool notifyUser, bool isOwner);

        void AddUserToRoles(UserInfo currentUserInfo, int userId, int portalId, string roleNames, string roleDelimiter = ",", DateTime? effectiveDate = null, DateTime? expiryDate = null);

        IList<UserRoleInfo> GetUserRoles(UserInfo user, string keyword, out int total, int pageIndex = -1, int pageSize = -1);

        IEnumerable<UserInfo> GetUsersInRole(PortalSettings portalSettings, string roleName, out int total, out KeyValuePair<HttpStatusCode, string> message, int pageIndex = -1, int pageSize = -1);

        IList<UserPortalDto> GetUserPortals(int userId, string keyword, out int total, int pageIndex = -1, int pageSize = -1);

        UserPortalDto AddUserToPortal(int userId, int portalId);

        void RemoveUserFromPortal(int userId, int portalId);

        bool ForceChangePassword(UserInfo userInfo, int portalId, bool notify);

        void UpdateAuthorizeStatus(UserInfo userInfo, int portalId, bool authorized);
    }
}
